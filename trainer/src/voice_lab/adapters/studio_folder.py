import shutil
from pathlib import Path

from voice_lab.adapters.storage.json_files import as_object, read_object, write_json
from voice_lab.adapters.voice_export import DEFAULTS, MANIFEST, PRONUNCIATIONS
from voice_lab.domain.errors import LibraryError
from voice_lab.domain.language import LANGUAGES
from voice_lab.domain.release import FOLDER_PREFIX, voice_folder
from voice_lab.domain.script import is_name

INSTALLED_MARK = ".voice-lab"


class StudioModels:
    def __init__(self, models: Path) -> None:
        self._models = models

    def voice(self, folder: str) -> Path | None:
        path = self._models / folder
        return path if path.is_dir() else None

    def install(self, source: Path) -> str:
        target = self._models / source.name
        if target.exists() and not (target / INSTALLED_MARK).is_file():
            msg = f"{target.name} already exists in the studio and was not installed by Voice Trainer"
            raise LibraryError(msg)
        self._remove_leftovers(source.name)
        staging, replaced = self._staging(source.name), self._replaced(source.name)
        shutil.copytree(source, staging)
        _keep_settings(target / MANIFEST, staging / MANIFEST)
        (staging / INSTALLED_MARK).touch()
        if target.exists():
            target.rename(replaced)
        staging.rename(target)
        shutil.rmtree(replaced, ignore_errors=True)
        return source.name.removeprefix(FOLDER_PREFIX)

    def uninstall(self, name: str) -> None:
        if not is_name(name):
            return
        for language in LANGUAGES.values():
            self._remove(self._models / voice_folder(name, language))

    def _remove(self, folder: Path) -> None:
        if (folder / INSTALLED_MARK).is_file():
            for path in folder.iterdir():
                if path.name != INSTALLED_MARK:
                    shutil.rmtree(path) if path.is_dir() else path.unlink()
            shutil.rmtree(folder)
        self._remove_leftovers(folder.name)

    def _staging(self, folder: str) -> Path:
        return self._models / f".partial-{folder}"

    def _replaced(self, folder: str) -> Path:
        return self._models / f".replaced-{folder}"

    def _remove_leftovers(self, folder: str) -> None:
        for leftover in (self._staging(folder), self._replaced(folder)):
            shutil.rmtree(leftover, ignore_errors=True)


def _keep_settings(installed: Path, newer: Path) -> None:
    before, after = read_object(installed), read_object(newer)
    if not before.get("tuned") or not after:
        return
    after[DEFAULTS] = as_object(before.get(DEFAULTS))
    after[PRONUNCIATIONS] = {
        **as_object(after.get(PRONUNCIATIONS)),
        **as_object(before.get(PRONUNCIATIONS)),
    }
    after["tuned"] = True
    write_json(newer, after)
