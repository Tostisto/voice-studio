import contextlib
import json
import os
import re
import shutil
import signal
import subprocess
import threading
import time
from collections.abc import Callable, Mapping, Sequence
from dataclasses import asdict, replace
from pathlib import Path

from voice_lab.adapters.storage.json_files import write_whole
from voice_lab.adapters.training_runs import (
    CACHE,
    DATA,
    EPOCHS_FILE,
    FAILED,
    OPTIONS_FILE,
    STOPPED,
    RunFiles,
)
from voice_lab.adapters.voice_export import WEIGHTS
from voice_lab.domain.dataset import CLIPS_FOLDER
from voice_lab.domain.errors import TrainerError
from voice_lab.domain.language import Language, language_of
from voice_lab.domain.release import voice_folder
from voice_lab.domain.script import is_name
from voice_lab.domain.training import DEFAULT_EPOCHS, TrainingOptions, held_back, save_every
from voice_lab.domain.tuning import Tuning

_EPOCH = re.compile(r"Epoch (\d+)")
_PROCESS = re.compile(r"\s*(?P<id>\d+)\s+(?P<parent>\d+)\s+(?P<group>\d+)\s+(?P<state>\S+)\s+(?P<command>.+)")

_TRAIN_SCRIPT = "training/train.sh"
_SETUP_SCRIPT = "./scripts/setup-piper-training.sh"
_TRAINING_COMMANDS = (_TRAIN_SCRIPT, "piper_tts.train")
_INIT_PROCESS = "1"
_FREE_BYTES_NEEDED = 8_000_000_000
_LOG_TAIL_BYTES = 3000
_EPOCH_SEARCH_BYTES = 20_000
_STOP_PATIENCE_SECONDS = 120
_COMMAND_TIMEOUT_SECONDS = 900
_ERROR_TAIL_CHARACTERS = 600


def _end(group: int, going: Callable[[], bool], patience_seconds: float) -> None:
    with contextlib.suppress(ProcessLookupError):
        os.killpg(group, signal.SIGTERM)
        deadline = time.monotonic() + patience_seconds
        while going():
            if time.monotonic() > deadline:
                os.killpg(group, signal.SIGKILL)
                deadline = float("inf")
            time.sleep(0.2)


def _living_members(group: int) -> list[re.Match[str]]:
    listed = subprocess.run(
        ["/bin/ps", "-axo", "pid=,ppid=,pgid=,stat=,command="], capture_output=True, text=True, check=True
    )
    found = map(_PROCESS.match, listed.stdout.splitlines())
    return [row for row in found if row and row["group"] == str(group) and row["state"][0] != "Z"]


def _abandoned(group: int, owner: str) -> bool:
    members = _living_members(group)
    ours = any(command in row["command"] for row in members for command in _TRAINING_COMMANDS)
    outside = {row["parent"] for row in members} - {row["id"] for row in members}
    return ours and (owner not in outside if owner else outside <= {_INIT_PROCESS})


def _training_arguments(options: TrainingOptions, clips: int, epochs: int) -> list[str]:
    settings = {
        "--model.learning_rate": options.learning_rate,
        "--model.learning_rate_d": options.learning_rate / 2,
        "--model.lr_final_ratio": options.final_ratio,
        "--model.c_mel": options.mel_weight,
        "--trainer.check_val_every_n_epoch": save_every(options, clips, epochs),
        "--data.num_test_examples": held_back(clips),
    }
    return [part for name, value in settings.items() for part in (name, str(value))]


def _execute(command: list[str], settings: Mapping[str, str] | None = None) -> None:
    done = subprocess.run(  # noqa: S603
        command,
        capture_output=True,
        text=True,
        timeout=_COMMAND_TIMEOUT_SECONDS,
        check=False,
        env={**os.environ, **(settings or {})},
    )
    if done.returncode != 0:
        msg = f"{Path(command[0]).name} failed: {done.stderr.strip()[-_ERROR_TAIL_CHARACTERS:]}"
        raise TrainerError(msg)


class PiperTrainer(RunFiles):
    def __init__(self, root: Path) -> None:
        super().__init__(root / "models" / "piper-training")
        self._root = root
        self._python = self._home / "venv/bin/python"
        self._process: subprocess.Popen[bytes] | None = None
        self._ended: subprocess.Popen[bytes] | None = None
        self.name: str | None = None
        self._stopped: subprocess.Popen[bytes] | None = None
        self._started = 0.0
        self._first: tuple[float, int] | None = None

    def missing(self, language: Language) -> str:
        if self._python.exists() and (self._home / "base" / language.base.folder / "weights.ckpt").exists():
            return ""
        return f"run {_SETUP_SCRIPT} {language.code} in the trainer folder first"

    @property
    def running(self) -> bool:
        process = self._process
        if process is None or process is self._ended:
            return False
        process.poll()
        try:
            os.killpg(process.pid, 0)
        except (ProcessLookupError, PermissionError):
            self._ended = process
            return False
        return True

    @property
    def failed(self) -> bool:
        if self._process is None or self._process is self._stopped or self.running:
            return False
        return self._process.returncode != 0

    def seconds(self) -> int | None:
        return int(time.monotonic() - self._started) if self.running else None

    def epoch(self) -> int | None:
        found = _EPOCH.findall(self.log_tail(_EPOCH_SEARCH_BYTES))
        return int(found[-1]) if found else None

    def remaining_seconds(self) -> int | None:
        epoch = self.epoch()
        if not self.running or epoch is None or self.name is None:
            return None
        if self._first is None:
            self._first = (time.monotonic(), epoch)
        since, start = self._first
        if epoch <= start:
            return None
        return int((time.monotonic() - since) / (epoch - start) * max(0, self.epochs(self.name) - epoch))

    def forget(self, name: str) -> None:
        self._check_free(name, "stop training before deleting it")
        if self._run_folder(name).is_dir():
            shutil.rmtree(self._run_folder(name))
        self._log_file(name).unlink(missing_ok=True)
        if name == self.name:
            self.name = None
            self._process = None

    def forget_data(self, name: str) -> None:
        self._check_free(name, "stop training first: it is using this recording")
        for copy in (DATA, CACHE):
            if (self._run_folder(name) / copy).is_dir():
                shutil.rmtree(self._run_folder(name) / copy)

    def _check_free(self, name: str, busy: str) -> None:
        if not is_name(name):
            msg = "that is not a voice"
            raise TrainerError(msg)
        if name == self.name and self.running:
            raise TrainerError(busy)

    def check_ready(self, language: Language) -> None:
        if self.running:
            msg = f"{self.name} is still training. Stop it first"
            raise TrainerError(msg)
        if missing := self.missing(language):
            raise TrainerError(missing)
        free = shutil.disk_usage(self._home).free
        if free < _FREE_BYTES_NEEDED:
            needed = f"{_FREE_BYTES_NEEDED / 1e9:.0f} GB"
            msg = f"training needs about {needed} of free disk, there is {free / 1e9:.0f} GB"
            raise TrainerError(msg)

    def log_tail(self, limit: int = _LOG_TAIL_BYTES) -> str:
        if self.name is None:
            return ""
        log = self._log_file(self.name)
        if not log.is_file():
            return ""
        with log.open("rb") as handle:
            handle.seek(max(log.stat().st_size - limit, 0))
            return handle.read().decode("utf-8", errors="replace")

    def start(
        self,
        name: str,
        dataset: Path,
        epochs: int = DEFAULT_EPOCHS,
        options: TrainingOptions | None = None,
        finished: Callable[[], None] | None = None,
    ) -> None:
        run = self._run_folder(name)
        shutil.rmtree(run / CACHE, ignore_errors=True)
        run.mkdir(parents=True, exist_ok=True)
        chosen = options or TrainingOptions()
        own = self.checkpoint(name)
        if own is not None:
            chosen = self._continued(name, own, chosen, epochs)
        environment = self._environment(run, own, chosen, epochs)
        write_whole(run / EPOCHS_FILE, str(epochs))
        write_whole(run / OPTIONS_FILE, json.dumps(asdict(chosen)))
        self._keep_history(run)
        self._prune(name)
        self._launch(name, self._command(name, dataset, chosen, epochs), environment, finished)

    def _continued(self, name: str, own: Path, wanted: TrainingOptions, epochs: int) -> TrainingOptions:
        before = self.options(name)
        chosen = replace(wanted, base=before.base) if before else wanted
        changed = (before or TrainingOptions()).schedule() != chosen.schedule() or self.epochs(name) != epochs
        if changed or self.complete(name):
            self._open_stage(self._run_folder(name), own)
        return chosen

    def _environment(
        self, run: Path, own: Path | None, options: TrainingOptions, epochs: int
    ) -> dict[str, str]:
        base = self.checkpoint(options.base) if options.base else None
        if options.base and base is None and own is None:
            msg = f"{options.base} has no checkpoint to start from"
            raise TrainerError(msg)
        fresh = own is not None and self._at_stage_start(run, own)
        start_from = own if fresh else base
        return {
            "EPOCHS": str(epochs),
            "FRESH": "1" if fresh else "",
            "BATCH": str(options.batch_size),
            "VOICE_LANGUAGE": options.language,
            **({"BASE": str(start_from)} if start_from else {}),
        }

    def _command(self, name: str, dataset: Path, options: TrainingOptions, epochs: int) -> list[str]:
        clips = len(list((dataset / CLIPS_FOLDER).glob("*.wav")))
        awake = shutil.which("caffeinate")
        return [
            *([awake, "-i"] if awake else []),
            str(self._root / _TRAIN_SCRIPT),
            str(dataset),
            name,
            *_training_arguments(options, clips, epochs),
        ]

    def _launch(
        self,
        name: str,
        command: list[str],
        environment: dict[str, str],
        finished: Callable[[], None] | None,
    ) -> None:
        run = self._run_folder(name)
        self.name = name
        with self._log_file(name).open("wb") as log:
            self._process = subprocess.Popen(  # noqa: S603
                command,
                stdout=log,
                stderr=subprocess.STDOUT,
                start_new_session=True,
                env={**os.environ, **environment},
            )
        write_whole(self._mark, f"{self._process.pid} {os.getpid()}")
        for mark in (FAILED, STOPPED):
            (run / mark).unlink(missing_ok=True)
        threading.Thread(target=self._watch, args=(self._process, run, finished), daemon=True).start()
        self._started = time.monotonic()
        self._first = None

    def _watch(
        self, process: subprocess.Popen[bytes], run: Path, finished: Callable[[], None] | None
    ) -> None:
        code = process.wait()
        if process is self._stopped:
            return
        if code != 0:
            with contextlib.suppress(FileNotFoundError):
                (run / FAILED).touch()
        elif finished is not None:
            finished()

    def stop(self, patience_seconds: float = _STOP_PATIENCE_SECONDS) -> None:
        if self._process is None or not self.running:
            return
        self._stopped = self._process
        if self.name is not None:
            with contextlib.suppress(FileNotFoundError):
                (self._run_folder(self.name) / STOPPED).touch()
        _end(self._process.pid, lambda: self.running, patience_seconds)

    @property
    def _mark(self) -> Path:
        return self._runs / "trainer.pid"

    def stop_left_over(self, patience_seconds: float = _STOP_PATIENCE_SECONDS) -> None:
        with contextlib.suppress(OSError, ValueError):
            started, _, owner = self._mark.read_text().partition(" ")
            group = int(started)
            if _abandoned(group, owner):
                _end(group, lambda: _abandoned(group, owner), patience_seconds)
            elif _living_members(group):
                return
        self._mark.unlink(missing_ok=True)

    def snapshot(self, name: str, folder: Path, sentences: Sequence[str]) -> Path:
        checkpoint = self.checkpoint(name)
        if checkpoint is None:
            msg = "no checkpoint yet: the first one appears after the first few epochs"
            raise TrainerError(msg)
        folder.mkdir(parents=True, exist_ok=True)
        chosen = self.options(name) or TrainingOptions()
        _execute(
            [str(self._root / "training/export.sh"), name, str(folder), str(checkpoint)],
            {"PRECISION": chosen.precision, "BASE_VOICE": chosen.base, "VOICE_LANGUAGE": chosen.language},
        )
        voice = folder / voice_folder(name, language_of(chosen.language))
        self.speak(voice, folder, sentences)
        return voice

    def preview(self, voice: Path, folder: Path, text: str, tuning: Tuning) -> None:
        if not self._python.exists():
            msg = f"hearing a voice here needs {_SETUP_SCRIPT}. Voice Studio can play it too"
            raise TrainerError(msg)
        self._say(
            voice,
            folder,
            [text],
            ["--noise-scale", str(tuning.variety), "--noise-w-scale", str(tuning.rhythm)],
        )

    def speak(self, voice: Path, folder: Path, sentences: Sequence[str]) -> None:
        self._say(voice, folder, sentences, [])

    def _say(self, voice: Path, folder: Path, sentences: Sequence[str], settings: Sequence[str]) -> None:
        folder.mkdir(parents=True, exist_ok=True)
        model = next(voice.glob(WEIGHTS))
        piper = [str(self._python), "-I", "-m", "piper", "-m", str(model), "-c", f"{model}.json"]
        for index, sentence in enumerate(sentences):
            text = folder / f"{index}.txt"
            text.write_text(sentence, encoding="utf-8")
            _execute([*piper, "-i", str(text), "-f", str(folder / f"{index}.wav"), *settings])
