import logging
import shutil
from dataclasses import asdict
from pathlib import Path
from typing import Any

from voice_lab.adapters.storage.json_files import read_json, write_json
from voice_lab.domain.language import CZECH
from voice_lab.domain.listening import Choice, Contestant, ListeningTest


def _parse(data: Any) -> ListeningTest:  # noqa: ANN401
    return ListeningTest(
        data["status"],
        data["message"],
        data["sentences"],
        [Contestant(**c) for c in data["contestants"]],
        [Choice(**c) for c in data["choices"]],
        data.get("run", ""),
        data.get("language", CZECH.code),
    )


class ListeningFiles:
    def __init__(self, root: Path) -> None:
        self._home = root / "listening"
        self._file = self._home / "test.json"

    def get(self) -> ListeningTest | None:
        if not self._file.is_file():
            return None
        try:
            return _parse(read_json(self._file))
        except (OSError, ValueError, KeyError, TypeError):
            logging.getLogger(__name__).warning("skipping unreadable %s", self._file, exc_info=True)
            return None

    def save(self, test: ListeningTest) -> None:
        write_json(self._file, asdict(test))

    def audio(self, file: str) -> Path:
        return self._home / file

    def delete(self) -> None:
        shutil.rmtree(self._home, ignore_errors=True)
