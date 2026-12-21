import array
import logging
import threading
from dataclasses import asdict
from pathlib import Path
from typing import Any

from voice_lab.adapters.storage.json_files import named, read_json, remove_whole, write_json
from voice_lab.application.wav import write_wav
from voice_lab.domain.segmenting import Import, Piece, Track, TrackStatus

_FILE = "import.json"


def _parse(data: Any) -> Import:  # noqa: ANN401
    pieces = [Piece(**piece) for piece in data["pieces"]]
    if "tracks" in data:
        return Import([Track(**track) for track in data["tracks"]], pieces)
    status: TrackStatus = "done" if data["status"] == "review" else "failed"
    return Import([Track("", data["file"], status, data["message"])], pieces)


class ImportFiles:
    def __init__(self, root: Path, lock: threading.RLock) -> None:
        self._home = root / "imports"
        self._lock = lock

    def _folder(self, name: str) -> Path:
        return named(self._home, name)

    def names(self) -> list[str]:
        return sorted(path.parent.name for path in self._home.glob(f"*/{_FILE}"))

    def get(self, name: str) -> Import | None:
        path = self._folder(name) / _FILE
        if not path.is_file():
            return None
        try:
            return _parse(read_json(path))
        except (OSError, ValueError, KeyError, TypeError):
            logging.getLogger(__name__).warning("skipping unreadable %s", path, exc_info=True)
            return Import([Track("", "", "failed", "its file is damaged. Remove it and upload again")], [])

    def create(self, name: str, content: Import) -> None:
        with self._lock:
            write_json(self._folder(name) / _FILE, asdict(content))

    def save(self, name: str, content: Import) -> bool:
        with self._lock:
            if not (self._folder(name) / _FILE).is_file():
                return False
            self.create(name, content)
            return True

    def source(self, name: str, file: str) -> Path:
        return self._folder(name) / file

    def piece(self, name: str, index: int) -> Path:
        return self._folder(name) / f"p{index:04d}.wav"

    def add_piece(self, name: str, index: int, samples: array.array[int], rate: int) -> bool:
        with self._lock:
            if not (self._folder(name) / _FILE).is_file():
                return False
            write_wav(self.piece(name, index), samples, rate)
            return True

    def joined(self, name: str, index: int) -> Path:
        return self._folder(name) / f"j{index:04d}.wav"

    def delete(self, name: str) -> None:
        with self._lock:
            remove_whole(self._folder(name))
