import io
import zipfile
from collections.abc import Mapping
from pathlib import Path

from voice_lab.adapters.storage.json_files import read_object, write_json

MANIFEST = "voice.json"
MODEL_CARD = "MODEL_CARD"
TOKENS = "tokens.txt"
WEIGHTS = "*.onnx"
SPEECH_DATA = "espeak-ng-data"

DEFAULTS = "defaults"
PRONUNCIATIONS = "pronunciations"

_PACKAGED = (WEIGHTS, f"{WEIGHTS}.json", TOKENS, MODEL_CARD, MANIFEST)


class PiperVoiceExport:
    def read_manifest(self, folder: Path) -> dict[str, object] | None:
        return read_object(folder / MANIFEST) or None

    def write_manifest(self, folder: Path, manifest: Mapping[str, object]) -> None:
        write_json(folder / MANIFEST, manifest)

    def archive(self, folder: Path) -> bytes:
        content = io.BytesIO()
        with zipfile.ZipFile(content, "w", zipfile.ZIP_DEFLATED) as archive:
            for pattern in _PACKAGED:
                for path in sorted(folder.glob(pattern)):
                    archive.write(path, path.name)
        return content.getvalue()
