import json
import sys
from pathlib import Path

import pytest

from voice_lab.adapters.audio import CONVERTER_SETTING, AfconvertConverter, FfmpegConverter, audio_converter
from voice_lab.domain.errors import AudioError

RECORDS_ITS_ARGUMENTS = """
import json, pathlib, sys
pathlib.Path(sys.argv[-1]).write_text(json.dumps(sys.argv[1:]))
"""
REFUSES = """
import sys
sys.exit("Invalid data found when processing input")
"""


@pytest.fixture
def programs(tmp_path: Path, monkeypatch: pytest.MonkeyPatch) -> Path:
    folder = tmp_path / "bin"
    folder.mkdir()
    monkeypatch.setenv("PATH", str(folder))
    monkeypatch.delenv(CONVERTER_SETTING, raising=False)
    return folder


def install(folder: Path, name: str, script: str = "") -> None:
    program = folder / name
    program.write_text(f"#!{sys.executable}\n{script}", encoding="utf-8")
    program.chmod(0o755)


def test_afconvert_is_preferred_and_ffmpeg_is_the_fallback(programs: Path) -> None:
    install(programs, "ffmpeg")
    assert isinstance(audio_converter(), FfmpegConverter)

    install(programs, "afconvert")
    assert isinstance(audio_converter(), AfconvertConverter)


def test_the_setting_chooses_the_converter(programs: Path, monkeypatch: pytest.MonkeyPatch) -> None:
    install(programs, "afconvert")
    install(programs, "ffmpeg")
    monkeypatch.setenv(CONVERTER_SETTING, "ffmpeg")

    assert isinstance(audio_converter(), FfmpegConverter)


@pytest.mark.parametrize(
    ("setting", "message"),
    [
        ("", "afconvert or ffmpeg was not found. Install ffmpeg"),
        ("ffmpeg", "ffmpeg was not found"),
        ("sox", "VOICE_AUDIO_CONVERTER is sox. It can be afconvert or ffmpeg"),
    ],
)
@pytest.mark.usefixtures("programs")
def test_a_missing_converter_says_what_to_do(
    monkeypatch: pytest.MonkeyPatch, setting: str, message: str
) -> None:
    monkeypatch.setenv(CONVERTER_SETTING, setting)

    with pytest.raises(AudioError, match=message):
        audio_converter()


def test_ffmpeg_decodes_to_16_bits_and_resamples_to_mono(programs: Path, tmp_path: Path) -> None:
    install(programs, "ffmpeg", RECORDS_ITS_ARGUMENTS)
    source, decoded, resampled = (tmp_path / name for name in ("a b.m4a", "decoded.wav", "resampled.wav"))
    converter = audio_converter()

    converter.decode(source, decoded)
    converter.resample(source, resampled, 22050)

    decoding, resampling = (json.loads(path.read_text()) for path in (decoded, resampled))
    assert decoding[decoding.index("-i") + 1] == str(source.resolve())
    assert decoding[decoding.index("-c:a") + 1] == "pcm_s16le"
    assert not {"-ac", "-af"} & set(decoding)
    assert resampling[resampling.index("-af") + 1].startswith("aresample=22050")
    assert resampling[resampling.index("-ac") + 1] == "1"


def test_ffmpeg_failing_names_the_recording(programs: Path, tmp_path: Path) -> None:
    install(programs, "ffmpeg", REFUSES)

    with pytest.raises(AudioError, match=r"ffmpeg could not read broken\.wav: Invalid data"):
        audio_converter().decode(tmp_path / "broken.wav", tmp_path / "out.wav")
