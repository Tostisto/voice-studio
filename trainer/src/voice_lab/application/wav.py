import array
import io
import sys
import wave
from pathlib import Path
from typing import BinaryIO

from voice_lab.domain.errors import AudioError

_SAMPLE_BYTES = 2


def wav_seconds(source: bytes | Path) -> float:
    with wave.open(io.BytesIO(source) if isinstance(source, bytes) else str(source), "rb") as reader:
        frames: int = reader.getnframes()
        rate: int = reader.getframerate()
    return frames / rate


def read_wav(source: Path | BinaryIO) -> tuple[array.array[int], int, int]:
    with wave.open(str(source) if isinstance(source, Path) else source, "rb") as reader:
        if reader.getsampwidth() != _SAMPLE_BYTES:
            msg = f"not a 16-bit WAV file: {source}"
            raise AudioError(msg)
        rate = reader.getframerate()
        channels = reader.getnchannels()
        data = reader.readframes(reader.getnframes())
    samples = array.array("h", data)
    if sys.byteorder == "big":
        samples.byteswap()
    return samples, rate, channels


def write_wav(target: Path | BinaryIO, samples: array.array[int], rate: int) -> None:
    with wave.open(str(target) if isinstance(target, Path) else target, "wb") as writer:
        writer.setparams((1, _SAMPLE_BYTES, rate, 0, "NONE", "NONE"))
        writer.writeframes(samples.tobytes())


def to_mono(samples: array.array[int], channels: int) -> array.array[int]:
    return array.array(
        "h", (sum(samples[i : i + channels]) // channels for i in range(0, len(samples), channels))
    )
