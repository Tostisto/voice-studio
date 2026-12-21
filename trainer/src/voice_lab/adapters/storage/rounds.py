import shutil
import threading
import uuid
from collections.abc import Callable
from datetime import UTC, datetime
from pathlib import Path

from voice_lab.adapters.storage.json_files import named, read_each, read_json, write_json
from voice_lab.adapters.storage.records import round_from_json, round_to_json
from voice_lab.domain.errors import LibraryError
from voice_lab.domain.rounds import Round

_FILE = "round.json"


class RoundFiles:
    def __init__(self, root: Path, lock: threading.RLock) -> None:
        self._home = root / "rounds"
        self._lock = lock

    def listed(self) -> list[Round]:
        found = read_each(self._home, _FILE, round_from_json)
        return sorted(found, key=lambda item: item.created, reverse=True)

    def folder(self, round_id: str) -> Path:
        return named(self._home, round_id)

    def get(self, round_id: str) -> Round:
        path = self.folder(round_id) / _FILE
        if not path.is_file():
            msg = "that round does not exist"
            raise LibraryError(msg)
        return round_from_json(round_id, read_json(path))

    def add(self, new: Round) -> str:
        new.id = uuid.uuid4().hex[:12]
        new.created = datetime.now(UTC).isoformat(timespec="microseconds")
        with self._lock:
            self._save(new)
        return new.id

    def change(self, round_id: str, change: Callable[[Round], None]) -> None:
        with self._lock:
            item = self.get(round_id)
            change(item)
            self._save(item)

    def delete(self, round_id: str) -> None:
        with self._lock:
            self.get(round_id)
            shutil.rmtree(self.folder(round_id))

    def delete_of(self, voice: str) -> None:
        rounds = self.listed()
        readable = {item.id for item in rounds}
        for path in self._home.glob(f"*/{_FILE}"):
            if path.parent.name not in readable:
                msg = f"cannot read {path}. Remove that folder, then delete again"
                raise LibraryError(msg)
        for item in rounds:
            if item.voice == voice and item.kind == "training":
                shutil.rmtree(self.folder(item.id))

    def audio(self, round_id: str, file: str) -> Path:
        return self._home / round_id / file

    def _save(self, item: Round) -> None:
        write_json(self.folder(item.id) / _FILE, round_to_json(item))
