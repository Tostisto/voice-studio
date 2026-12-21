import hashlib
import io
import math
import re
import zipfile
from pathlib import Path

from voice_lab.adapters.storage.json_files import as_object, read_object, write_json
from voice_lab.adapters.studio_folder import INSTALLED_MARK
from voice_lab.adapters.voice_export import (
    DEFAULTS,
    MANIFEST,
    MODEL_CARD,
    PRONUNCIATIONS,
    SPEECH_DATA,
    TOKENS,
    WEIGHTS,
    PiperVoiceExport,
)
from voice_lab.domain.dataset import SAMPLE_RATE
from voice_lab.domain.errors import LibraryError
from voice_lab.domain.release import FOLDER_PREFIX
from voice_lab.domain.tuning import DEFAULT_RHYTHM, DEFAULT_VARIETY, PiperVoice, Tuning

_ID = re.compile(r"[a-z]{2,3}_[A-Z]{2}-[\w-]{1,60}", re.ASCII)
_EXTRAS = Path(__file__).resolve().parent / "package"
_LONGEST_VALUE = 300


class StudioVoices:
    def __init__(self, models: Path) -> None:
        self._models = models

    def listed(self) -> list[PiperVoice]:
        found = sorted(self._models.glob(f"{FOLDER_PREFIX}*"))
        return [
            self._read(folder) for folder in found if _ID.fullmatch(_voice_id(folder)) and _complete(folder)
        ]

    def folder(self, voice: str) -> Path:
        folder = self._models / f"{FOLDER_PREFIX}{voice}"
        if not _ID.fullmatch(voice) or not _complete(folder):
            msg = "the studio has no such voice"
            raise LibraryError(msg)
        return folder

    def configure(self, voice: str, tuning: Tuning) -> None:
        folder = self.folder(voice)
        manifest = self._manifest(folder)
        manifest[DEFAULTS] = {"noiseScale": tuning.variety, "noiseW": tuning.rhythm}
        manifest[PRONUNCIATIONS] = dict(tuning.pronunciations)
        manifest["tuned"] = True
        write_json(folder / MANIFEST, manifest)

    def package(self, voice: str, *, complete: bool) -> tuple[str, bytes]:
        folder = self.folder(voice)
        if not (folder / MANIFEST).is_file():
            write_json(folder / MANIFEST, self._manifest(folder))
        if not complete:
            return f"{voice}.voice", PiperVoiceExport().archive(folder)
        content = io.BytesIO()
        with zipfile.ZipFile(content, "w", zipfile.ZIP_DEFLATED) as archive:
            for path in sorted(folder.rglob("*")):
                if path.is_file() and not path.name.startswith("."):
                    archive.write(path, f"{voice}/{path.relative_to(folder)}")
            for extra in sorted(_EXTRAS.iterdir()):
                if extra.is_file():
                    archive.write(extra, f"{voice}/{extra.name}")
        return f"{voice}.zip", content.getvalue()

    def _read(self, folder: Path) -> PiperVoice:
        manifest = read_object(folder / MANIFEST)
        defaults = as_object(manifest.get(DEFAULTS))
        pronunciations = as_object(manifest.get(PRONUNCIATIONS))
        card = folder / MODEL_CARD
        text = card.read_text(encoding="utf-8", errors="replace") if card.is_file() else ""
        return PiperVoice(
            id=_voice_id(folder),
            bytes=sum(model.stat().st_size for model in folder.glob(WEIGHTS)),
            license=_card_value(text, "Licen[cs]e"),
            credit=_card_value(text, "Credit|Attribution"),
            trained=(folder / INSTALLED_MARK).is_file(),
            tuning=Tuning(
                _number(defaults.get("noiseScale"), DEFAULT_VARIETY),
                _number(defaults.get("noiseW"), DEFAULT_RHYTHM),
                {word: said for word, said in pronunciations.items() if isinstance(said, str)},
            ),
        )

    def _manifest(self, folder: Path) -> dict[str, object]:
        manifest = read_object(folder / MANIFEST)
        if manifest:
            return manifest
        voice = _voice_id(folder)
        model = next(folder.glob(WEIGHTS))
        with model.open("rb") as handle:
            checksum = hashlib.file_digest(handle, "sha256").hexdigest()
        config = read_object(Path(f"{model}.json"))
        return {
            "format": 1,
            "id": voice,
            "language": voice.partition("-")[0].replace("_", "-"),
            "model": {
                "file": model.name,
                "sha256": checksum,
                "sampleRate": as_object(config.get("audio")).get("sample_rate", SAMPLE_RATE),
            },
        }


def _voice_id(folder: Path) -> str:
    return folder.name.removeprefix(FOLDER_PREFIX)


def _complete(folder: Path) -> bool:
    return (
        folder.is_dir()
        and any(folder.glob(WEIGHTS))
        and (folder / TOKENS).is_file()
        and (folder / SPEECH_DATA).is_dir()
    )


def _number(value: object, otherwise: float) -> float:
    if isinstance(value, int | float) and not isinstance(value, bool) and abs(value) < math.inf:
        return value
    return otherwise


def _card_value(card: str, label: str) -> str:
    lines = rf"^[ \t]*(?:[-*+][ \t]+)?\**(?:{label})\**[ \t]*:([^\n]*)"
    found = (value.strip(" \t\r*") for value in re.findall(lines, card, re.IGNORECASE | re.MULTILINE))
    return "; ".join(dict.fromkeys(value for value in found if 0 < len(value) <= _LONGEST_VALUE))
