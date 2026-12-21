import contextlib
import csv
import json
import shutil
from pathlib import Path

from voice_lab.adapters.storage.json_files import read_object, write_whole
from voice_lab.domain.training import DEFAULT_EPOCHS, Point, TrainingOptions

DATA = "data"
CACHE = "cache"
EPOCHS_FILE = "epochs.txt"
OPTIONS_FILE = "options.json"
FAILED = "failed"
STOPPED = "stopped"

_HISTORY_FILE = "history.json"
_STAGE_FILE = "stage.json"
_VERSIONS = "lightning_logs/version_*"
_METRICS = f"{_VERSIONS}/metrics.csv"


class RunFiles:
    def __init__(self, home: Path) -> None:
        self._home = home
        self._runs = home / "runs"

    def _run_folder(self, name: str) -> Path:
        return self._runs / name

    def _log_file(self, name: str) -> Path:
        return self._runs / f"{name}.log"

    def data_folder(self, name: str) -> Path:
        return self._run_folder(name) / DATA

    def epochs(self, name: str) -> int:
        try:
            return int((self._run_folder(name) / EPOCHS_FILE).read_text())
        except (OSError, ValueError):
            return DEFAULT_EPOCHS

    def fixed_epochs(self, name: str) -> int | None:
        return self.epochs(name) if (self._run_folder(name) / EPOCHS_FILE).is_file() else None

    def options(self, name: str) -> TrainingOptions | None:
        try:
            saved = json.loads((self._run_folder(name) / OPTIONS_FILE).read_text(encoding="utf-8"))
            return TrainingOptions(**saved)
        except (OSError, ValueError, TypeError):
            return None

    def checkpoint(self, name: str) -> Path | None:
        found = self._run_folder(name).glob(f"{_VERSIONS}/checkpoints/last*.ckpt")
        return max(found, key=_changed, default=None)

    def history(self, name: str) -> list[Point]:
        return self._points(self._run_folder(name))

    def complete(self, name: str) -> bool:
        run = self._run_folder(name)
        cut_short = any((run / mark).exists() for mark in (FAILED, STOPPED))
        if cut_short or self.checkpoint(name) is None:
            return False
        last = _last_of_stage(self._points(run), self._stage_number(run))
        return last is not None and last.epoch + 1 >= self.epochs(name)

    def saved(self, name: str) -> Point | None:
        run, own = self._run_folder(name), self.checkpoint(name)
        if own is None:
            return None
        number = self._stage_number(run)
        if self._at_stage_start(run, own):
            number -= 1
        return _last_of_stage(self._points(run), number)

    def crashed(self, name: str) -> bool:
        return (self._run_folder(name) / FAILED).is_file()

    def _open_stage(self, run: Path, own: Path) -> None:
        self._keep_history(run)
        stage = {"number": self._stage_number(run) + 1, "from": _identity(own)}
        write_whole(run / _STAGE_FILE, json.dumps(stage))

    def _stage(self, run: Path) -> dict[str, object]:
        return read_object(run / _STAGE_FILE)

    def _stage_number(self, run: Path) -> int:
        number = self._stage(run).get("number")
        return number if isinstance(number, int) else 1

    def _at_stage_start(self, run: Path, own: Path) -> bool:
        return bool(self._stage(run).get("from") == _identity(own))

    def _keep_history(self, run: Path) -> None:
        points = self._points(run)
        if points:
            rows = [[point.stage, point.epoch, point.distance] for point in points]
            write_whole(run / _HISTORY_FILE, json.dumps(rows))
        for log in run.glob(_METRICS):
            log.unlink()

    def _points(self, run: Path) -> list[Point]:
        points: dict[tuple[int, int], float] = {}
        with contextlib.suppress(OSError, ValueError):
            for stage, epoch, value in json.loads((run / _HISTORY_FILE).read_text(encoding="utf-8")):
                points[stage, epoch] = value
        number = self._stage_number(run)
        for log in sorted(run.glob(_METRICS), key=_changed):
            with contextlib.suppress(OSError), log.open(encoding="utf-8", newline="") as handle:
                for row in csv.DictReader(handle):
                    with contextlib.suppress(ValueError, TypeError, KeyError):
                        points[number, int(row["epoch"])] = round(float(row["val_mel"]), 4)
        return [Point(stage, epoch, value) for (stage, epoch), value in sorted(points.items())]

    def _prune(self, name: str) -> None:
        newest = self.checkpoint(name)
        if newest is None:
            return
        for folder in self._run_folder(name).glob(_VERSIONS):
            if folder != newest.parent.parent:
                shutil.rmtree(folder)


def _last_of_stage(points: list[Point], stage: int) -> Point | None:
    return max((p for p in points if p.stage == stage), key=lambda p: p.epoch, default=None)


def _changed(path: Path) -> float:
    try:
        return path.stat().st_mtime
    except FileNotFoundError:
        return 0.0


def _identity(checkpoint: Path) -> str:
    return f"{checkpoint} {checkpoint.stat().st_mtime_ns}"
