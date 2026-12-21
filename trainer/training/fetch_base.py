import argparse
import hashlib
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
from collections.abc import Callable
from http import HTTPStatus
from pathlib import Path, PosixPath

LAB = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(LAB / "src"))

from voice_lab.domain.language import CZECH, LANGUAGES, Language  # noqa: E402

CHECKPOINTS = "https://huggingface.co/datasets/rhasspy/piper-checkpoints/resolve"
BASES = LAB / "models" / "piper-training" / "base"

_ATTEMPTS = 10
_SILENCE_SECONDS = 60
_BLOCK_BYTES = 1 << 20


def _receive(url: str, target: Path) -> None:
    have = target.stat().st_size if target.exists() else 0
    request = urllib.request.Request(url, headers={"Range": f"bytes={have}-"})  # noqa: S310
    with urllib.request.urlopen(request, timeout=_SILENCE_SECONDS) as response:  # noqa: S310
        have = have if response.status == HTTPStatus.PARTIAL_CONTENT else 0
        total = have + int(response.headers["Content-Length"])
        with target.open("ab" if have else "wb") as file:
            while block := response.read(_BLOCK_BYTES):
                file.write(block)
                print(f"\r{file.tell() * 100 // total} %", end="", flush=True)
    print()
    if target.stat().st_size < total:
        msg = "the connection was lost"
        raise ConnectionError(msg)


def download(url: str, target: Path, pause_seconds: float = 2) -> None:
    for attempt in range(1, _ATTEMPTS + 1):
        try:
            _receive(url, target)
        except urllib.error.HTTPError as error:
            if error.code == HTTPStatus.REQUESTED_RANGE_NOT_SATISFIABLE:
                return
            raise
        except OSError as error:
            if attempt == _ATTEMPTS:
                raise
            print(f"\n{error}. Continuing")
            time.sleep(pause_seconds)
        else:
            return


def keep_weights(source: Path, target: Path) -> None:
    import torch  # noqa: PLC0415

    torch.serialization.add_safe_globals([PosixPath])
    checkpoint = torch.load(source, map_location="cpu", weights_only=True)
    torch.save({"state_dict": checkpoint["state_dict"]}, target)


def install(
    base: Path, checkpoint: str, sha256: str, reduce: Callable[[Path, Path], None] = keep_weights
) -> None:
    archive, part = base / "download.ckpt", base / "weights.part"
    download(checkpoint, archive)
    with archive.open("rb") as file:
        found = hashlib.file_digest(file, "sha256").hexdigest()
    if found != sha256:
        archive.unlink()
        sys.exit("The download was damaged and is removed. Run this again")
    reduce(archive, part)
    part.replace(base / "weights.ckpt")
    archive.unlink()


def published(language: Language, file: str) -> str:
    voice = f"{language.code}/{language.locale}/{language.base.name}/medium"
    return f"{CHECKPOINTS}/{language.base.revision}/{voice}/{urllib.parse.quote(file)}"


def main() -> None:
    parser = argparse.ArgumentParser(description="Downloads the voice that training starts from")
    parser.add_argument("language", nargs="?", choices=LANGUAGES, default=CZECH.code)
    language = LANGUAGES[parser.parse_args().language]
    folder = BASES / language.base.folder
    if (folder / "weights.ckpt").exists():
        print(f"The {language.name} base voice is already in {folder}")
        return
    print(f"Downloading the {language.name} base voice, 850 MB")
    folder.mkdir(parents=True, exist_ok=True)
    download(published(language, "MODEL_CARD"), folder / "MODEL_CARD")
    install(folder, published(language, language.base.checkpoint), language.base.sha256)
    print(f"The {language.name} base voice is ready in {folder}")


if __name__ == "__main__":
    main()
