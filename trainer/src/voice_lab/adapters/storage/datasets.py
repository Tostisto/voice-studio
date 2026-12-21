import io
import logging
import shutil
import threading
import wave
from collections.abc import Iterator
from contextlib import contextmanager
from datetime import UTC, datetime
from functools import lru_cache
from pathlib import Path

from voice_lab.adapters.storage.imports import ImportFiles
from voice_lab.adapters.storage.json_files import (
    named,
    read_each,
    read_json,
    write_json,
)
from voice_lab.adapters.storage.records import consent_date, script_from_json, script_to_json
from voice_lab.adapters.storage.rounds import RoundFiles
from voice_lab.adapters.transcripts import write_table
from voice_lab.application.wav import read_wav, wav_seconds, write_wav
from voice_lab.domain.dataset import CLIPS_FOLDER, CLIPS_TABLE, take_advice
from voice_lab.domain.errors import AudioError, LibraryError
from voice_lab.domain.language import CZECH, Language
from voice_lab.domain.script import (
    Dataset,
    Script,
    check_clip_seconds,
    clip_id,
    is_name,
)
from voice_lab.domain.tidy import tidy

_SCRIPT = "script.json"
_CONSENT = "consent.json"
_MODEL_CARD = "MODEL_CARD"
_PREVIOUS = "previous"
_REMEMBERED_LENGTHS = 50_000

_log = logging.getLogger(__name__)


def _recording_seconds(recording: bytes) -> float:
    try:
        return wav_seconds(recording)
    except (wave.Error, EOFError) as error:
        msg = "that is not a readable WAV file"
        raise LibraryError(msg) from error


def _advice(recording: bytes) -> list[str]:
    try:
        return take_advice(*read_wav(io.BytesIO(recording)))
    except (AudioError, ValueError) as error:
        msg = "send 16-bit audio"
        raise LibraryError(msg) from error


@lru_cache(maxsize=_REMEMBERED_LENGTHS)
def _length(path: Path, _file: int, _changed: int) -> float:
    try:
        return wav_seconds(path)
    except (OSError, wave.Error, EOFError):
        _log.warning("cannot read %s", path, exc_info=True)
        return 0.0


def _file_seconds(path: Path) -> float:
    try:
        found = path.stat()
    except FileNotFoundError:
        return 0.0
    return _length(path, found.st_ino, found.st_mtime_ns)


def _day(moment: datetime) -> str:
    return moment.date().isoformat()


def _consented(folder: Path) -> str:
    path = folder / _CONSENT
    if not path.is_file():
        card = folder / _MODEL_CARD
        return _day(datetime.fromtimestamp(card.stat().st_mtime, UTC)) if card.is_file() else ""
    try:
        return consent_date(read_json(path))
    except (OSError, ValueError):
        _log.warning("skipping unreadable %s", path, exc_info=True)
        return ""


def _clips(folder: Path) -> list[int]:
    return sorted(int(path.stem[1:]) for path in folder.glob("s*.wav"))


def _take(folder: Path, index: int) -> Path:
    return folder / CLIPS_FOLDER / f"{clip_id(index)}.wav"


def _previous(folder: Path, index: int) -> Path:
    return folder / _PREVIOUS / f"{clip_id(index)}.wav"


def _keep(folder: Path, index: int) -> None:
    take, kept = _take(folder, index), _previous(folder, index)
    if take.is_file():
        kept.parent.mkdir(exist_ok=True)
        take.replace(kept)


def _write_metadata(folder: Path, script: Script) -> None:
    rows = [
        (clip_id(i), text) for i, text in enumerate(script.current()) if text and _take(folder, i).is_file()
    ]
    write_table(folder / CLIPS_TABLE, rows)


def _script(folder: Path) -> Script:
    if not (folder / _SCRIPT).is_file():
        msg = "that script does not exist"
        raise LibraryError(msg)
    return script_from_json(read_json(folder / _SCRIPT))


def _check(script: Script, index: int) -> None:
    if not script.has(index):
        msg = "there is no such sentence"
        raise LibraryError(msg)


def _save(folder: Path, script: Script) -> None:
    write_json(folder / _SCRIPT, script_to_json(script))


def _check_removed(script: Script, index: int) -> None:
    if index not in (script.removed or []) or not script.sentences[index]:
        msg = "that sentence is not among the removed ones"
        raise LibraryError(msg)


def _save_with_metadata(folder: Path, script: Script) -> None:
    _save(folder, script)
    _write_metadata(folder, script)


def _flag(folder: Path, script: Script, index: int, problems: list[str]) -> None:
    flagged = {key: value for key, value in (script.flagged or {}).items() if key != str(index)}
    if problems:
        flagged[str(index)] = problems
    script.flagged = flagged
    _save_with_metadata(folder, script)


class DatasetFiles:
    def __init__(self, root: Path, lock: threading.RLock, rounds: RoundFiles, imports: ImportFiles) -> None:
        self._home = root / "datasets"
        self._lock = lock
        self._rounds = rounds
        self._imports = imports

    def folder(self, name: str) -> Path:
        return named(self._home, name)

    def take(self, name: str, index: int) -> Path:
        return _take(self.folder(name), index)

    def audio(self, name: str, file: str) -> Path:
        return self._home / name / CLIPS_FOLDER / file

    def listed(self) -> list[Dataset]:
        scripts = read_each(self._home, _SCRIPT, lambda name, data: (name, script_from_json(data)))
        return [self._load(name, script) for name, script in scripts]

    def get(self, name: str) -> Dataset:
        path = self._home / name / _SCRIPT
        if is_name(name) and path.is_file():
            try:
                script = script_from_json(read_json(path))
            except (OSError, ValueError):
                _log.warning("skipping unreadable %s", path, exc_info=True)
            else:
                return self._load(name, script)
        msg = "that script does not exist"
        raise LibraryError(msg)

    def _load(self, name: str, script: Script) -> Dataset:
        folder = self._home / name
        lengths = {i: _file_seconds(_take(folder, i)) for i in _clips(folder / CLIPS_FOLDER) if script.has(i)}
        return Dataset(name, script, lengths, _clips(folder / _PREVIOUS), _consented(folder))

    @contextmanager
    def _editing(self, name: str) -> Iterator[tuple[Path, Script]]:
        folder = self.folder(name)
        with self._lock:
            yield folder, _script(folder)

    def add(self, name: str, speaker: str, sentences: list[str], language: Language = CZECH) -> None:
        speaker = speaker.strip()
        if not speaker:
            msg = "a script needs the speaker's name"
            raise LibraryError(msg)
        folder = self.folder(name)
        with self._lock:
            if folder.exists():
                msg = f"a dataset called {name} already exists"
                raise LibraryError(msg)
            (folder / CLIPS_FOLDER).mkdir(parents=True)
            _save(folder, Script(speaker, sentences, language))
            write_json(folder / _CONSENT, {"date": _day(datetime.now(UTC)), "speaker": speaker})
            (folder / _MODEL_CARD).write_text(
                f"* Speaker: {speaker}\n"
                "* License: private recording, consent confirmed in Voice Trainer\n"
                f"* Credit: voice of {speaker}\n",
                encoding="utf-8",
            )

    def add_sentences(self, name: str, sentences: list[str]) -> None:
        if not sentences:
            msg = "there is no text to add"
            raise LibraryError(msg)
        with self._editing(name) as (folder, script):
            script.sentences += sentences
            _save(folder, script)

    def import_clip(self, name: str, sentence: str, recording: bytes) -> tuple[int, list[str]]:
        check_clip_seconds(_recording_seconds(recording))
        with self._lock:
            self.add_sentences(name, [sentence])
            index = len(_script(self.folder(name)).sentences) - 1
            return index, self.add_clip(name, index, recording)

    def add_clip(self, name: str, index: int, recording: bytes) -> list[str]:
        seconds = _recording_seconds(recording)
        with self._editing(name) as (folder, script):
            _check(script, index)
            check_clip_seconds(seconds)
            problems = _advice(recording)
            take = _take(folder, index)
            draft = take.with_suffix(".tmp")
            draft.write_bytes(recording)
            _keep(folder, index)
            draft.replace(take)
            _flag(folder, script, index, problems)
        return problems

    def note_take(self, name: str, index: int, recording: bytes, problem: str) -> None:
        take = self.take(name, index)
        with self._lock:
            if not take.is_file() or take.read_bytes() != recording:
                return
            with self._editing(name) as (folder, script):
                problems = (script.flagged or {}).get(str(index), [])
                _flag(folder, script, index, [*problems, problem])

    def set_sentence(self, name: str, index: int, sentence: str) -> None:
        with self._editing(name) as (folder, script):
            _check(script, index)
            script.sentences[index] = sentence
            take = _take(folder, index)
            _flag(folder, script, index, _advice(take.read_bytes()) if take.is_file() else [])

    def remove_sentence(self, name: str, index: int) -> None:
        with self._editing(name) as (folder, script):
            _check(script, index)
            script.removed = sorted([*(script.removed or []), index])
            _save_with_metadata(folder, script)

    def return_sentence(self, name: str, index: int) -> None:
        with self._editing(name) as (folder, script):
            _check_removed(script, index)
            script.removed = [other for other in script.removed or [] if other != index]
            _save_with_metadata(folder, script)

    def erase_sentence(self, name: str, index: int) -> None:
        with self._editing(name) as (folder, script):
            _check_removed(script, index)
            script.sentences[index] = ""
            _take(folder, index).unlink(missing_ok=True)
            _previous(folder, index).unlink(missing_ok=True)
            _flag(folder, script, index, [])

    def remove_clip(self, name: str, index: int) -> None:
        with self._editing(name) as (folder, script):
            _keep(folder, index)
            _flag(folder, script, index, [])

    def erase_previous(self, name: str, index: int) -> None:
        folder = self.folder(name)
        with self._lock:
            _previous(folder, index).unlink(missing_ok=True)

    def restore_clip(self, name: str, index: int) -> None:
        with self._editing(name) as (folder, script):
            take, kept = _take(folder, index), _previous(folder, index)
            if not kept.is_file():
                msg = "there is no earlier take of this sentence"
                raise LibraryError(msg)
            problems = _advice(kept.read_bytes())
            if take.is_file():
                spare = kept.with_suffix(".swap")
                take.replace(spare)
                kept.replace(take)
                spare.replace(kept)
            else:
                kept.replace(take)
            _flag(folder, script, index, problems)

    def set_pronunciations(self, name: str, entries: dict[str, str]) -> None:
        with self._editing(name) as (folder, script):
            script.pronunciations = entries
            _save(folder, script)

    def set_version(self, name: str, version: int) -> None:
        with self._editing(name) as (folder, script):
            script.version = version
            _save(folder, script)

    def write_training_data(self, name: str, target: Path) -> None:
        source = self.folder(name)
        shutil.rmtree(target, ignore_errors=True)
        (target / CLIPS_FOLDER).mkdir(parents=True)
        with self._lock:
            for index in self.get(name).recorded:
                shutil.copyfile(_take(source, index), _take(target, index))
            _write_metadata(target, _script(source))
            shutil.copyfile(source / _MODEL_CARD, target / _MODEL_CARD)
        for clip in (target / CLIPS_FOLDER).glob("*.wav"):
            samples, rate, channels = read_wav(clip)
            write_wav(clip, tidy(samples[::channels], rate), rate)

    def delete(self, name: str) -> None:
        folder = self.folder(name)
        if not folder.is_dir():
            msg = "there is nothing by that name"
            raise LibraryError(msg)
        with self._lock:
            self._rounds.delete_of(name)
            self._imports.delete(name)
            shutil.rmtree(folder)
