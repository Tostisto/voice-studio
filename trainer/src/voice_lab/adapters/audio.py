import os
import shutil
import subprocess
import wave
from collections.abc import Callable
from pathlib import Path

from voice_lab.application.ports import AudioConverter
from voice_lab.domain.errors import AudioError

CONVERTER_SETTING = "VOICE_AUDIO_CONVERTER"

_TIMEOUT_SECONDS = 120


class AfconvertConverter:
    def __init__(self, executable: str) -> None:
        self._command = [executable, "-f", "WAVE"]

    def decode(self, source: Path, destination: Path) -> None:
        self._convert(["-d", "LEI16"], source, destination)

    def resample(self, source: Path, destination: Path, sample_rate: int) -> None:
        with wave.open(str(source), "rb") as reader:
            rate = reader.getframerate()
            channels = reader.getnchannels()
        options = ["-d", f"LEI16@{sample_rate}", "-c", "1"]
        if channels > 1:
            options.append("--mix")
        if rate != sample_rate:
            options += ["-r", "127", "--src-complexity", "bats"]
        self._convert(options, source, destination)

    def _convert(self, options: list[str], source: Path, destination: Path) -> None:
        _run([*self._command, *options, str(source.resolve()), str(destination.resolve())], source)


class FfmpegConverter:
    def __init__(self, executable: str) -> None:
        self._command = [executable, "-nostdin", "-v", "error", "-y", "-protocol_whitelist", "file", "-i"]

    def decode(self, source: Path, destination: Path) -> None:
        self._convert([], source, destination)

    def resample(self, source: Path, destination: Path, sample_rate: int) -> None:
        self._convert(["-af", f"aresample={sample_rate}:filter_size=64", "-ac", "1"], source, destination)

    def _convert(self, options: list[str], source: Path, destination: Path) -> None:
        output = ["-map", "0:a:0", *options, "-c:a", "pcm_s16le", "-f", "wav", str(destination.resolve())]
        _run([*self._command, str(source.resolve()), *output], source)


_CONVERTERS: dict[str, Callable[[str], AudioConverter]] = {
    "afconvert": AfconvertConverter,
    "ffmpeg": FfmpegConverter,
}


def audio_converter() -> AudioConverter:
    wanted = os.environ.get(CONVERTER_SETTING)
    if wanted and wanted not in _CONVERTERS:
        msg = f"{CONVERTER_SETTING} is {wanted}. It can be {' or '.join(_CONVERTERS)}"
        raise AudioError(msg)
    for name in [wanted] if wanted else _CONVERTERS:
        executable = shutil.which(name)
        if executable is not None:
            return _CONVERTERS[name](executable)
    msg = f"{wanted or ' or '.join(_CONVERTERS)} was not found. Install ffmpeg to read recordings"
    raise AudioError(msg)


def _run(command: list[str], source: Path) -> None:
    program = Path(command[0]).name
    try:
        done = subprocess.run(  # noqa: S603
            command, capture_output=True, text=True, timeout=_TIMEOUT_SECONDS, check=False
        )
    except subprocess.TimeoutExpired as error:
        msg = f"{program} timed out on {source.name}"
        raise AudioError(msg) from error
    if done.returncode != 0:
        msg = f"{program} could not read {source.name}: {done.stderr.strip()}"
        raise AudioError(msg)
