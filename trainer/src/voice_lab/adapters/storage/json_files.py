import json
import logging
import os
import shutil
from collections.abc import Callable, Mapping
from pathlib import Path

from voice_lab.domain.errors import LibraryError
from voice_lab.domain.script import is_name

_DELETE_ATTEMPTS = 3


def named(home: Path, name: str) -> Path:
    if not is_name(name):
        msg = "use lower-case letters, digits and _ (at most 40)"
        raise LibraryError(msg)
    return home / name


def remove_whole(folder: Path) -> None:
    for _ in range(_DELETE_ATTEMPTS):
        shutil.rmtree(folder, ignore_errors=True)
        if not folder.exists():
            return
    msg = "some of the uploaded audio could not be deleted. Try again"
    raise LibraryError(msg)


def read_json(path: Path) -> object:
    content: object = json.loads(path.read_text(encoding="utf-8"))
    return content


def as_object(value: object) -> dict[str, object]:
    return value if isinstance(value, dict) else {}


def read_object(path: Path) -> dict[str, object]:
    try:
        return as_object(read_json(path))
    except (OSError, ValueError):
        return {}


def write_json(path: Path, content: Mapping[str, object]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    write_whole(path, json.dumps(content, ensure_ascii=False, indent=1))


def write_whole(path: Path, text: str) -> None:
    draft = path.with_name(f"{path.name}.tmp")
    with draft.open("w", encoding="utf-8") as file:
        file.write(text)
        file.flush()
        os.fsync(file.fileno())
    draft.replace(path)


def read_each[T](home: Path, file: str, parse: Callable[[str, object], T]) -> list[T]:
    found = []
    for path in sorted(home.glob(f"*/{file}")):
        try:
            found.append(parse(path.parent.name, read_json(path)))
        except (OSError, ValueError):
            logging.getLogger(__name__).warning("skipping unreadable %s", path, exc_info=True)
    return found
