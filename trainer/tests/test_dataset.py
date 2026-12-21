import array
import csv
import json
import math
import shutil
import wave
from pathlib import Path

import pytest

from voice_lab import dataset_cli
from voice_lab.adapters.transcripts import DatasetReport, load_clips, write_dataset
from voice_lab.application.prepare_dataset import DatasetTools, prepare_clips
from voice_lab.application.wav import read_wav
from voice_lab.domain.dataset import (
    Limits,
    PreparedClip,
    Reason,
    SourceClip,
    audio_problems,
    measure,
    split_validation,
    text_problems,
)
from voice_lab.domain.errors import NormalizerUnavailableError
from voice_lab.domain.language import ENGLISH

needs_converter = pytest.mark.skipif(
    not (shutil.which("afconvert") or shutil.which("ffmpeg")), reason="needs afconvert or ffmpeg"
)

SENTENCE = "Dobrý den, tohle je zkušební věta."


def tone(seconds: float, rate: int, amplitude: int = 8000) -> list[int]:
    return [int(amplitude * math.sin(2 * math.pi * 220 * i / rate)) for i in range(int(seconds * rate))]


def write_wav(path: Path, samples: list[int], rate: int = 44100, channels: int = 1) -> None:
    interleaved = array.array("h", [value for value in samples for _ in range(channels)])
    with wave.open(str(path), "wb") as writer:
        writer.setnchannels(channels)
        writer.setsampwidth(2)
        writer.setframerate(rate)
        writer.writeframes(interleaved.tobytes())


class FakeNormalizer:
    def __init__(self, _base_url: str) -> None:
        pass

    def normalize(self, text: str) -> str:
        return text.replace("5", "pět")


class UnreachableNormalizer(FakeNormalizer):
    def normalize(self, text: str) -> str:
        msg = f"refused: {text}"
        raise NormalizerUnavailableError(msg)


class FakeTranscriber:
    def transcribe(self, wav: Path, language: str) -> str:  # noqa: ARG002
        return "úplně jiná slova" if wav.stem == "wrong" else SENTENCE


def test_measures_silence_clipping_and_voiced_time() -> None:
    rate = 16000
    samples = [0] * rate + tone(2, rate) + [32767] * 160 + [0] * rate

    stats = measure(samples, rate, 1, -45)

    assert stats.seconds == pytest.approx(4.01)
    assert stats.voiced_seconds == pytest.approx(2.0, abs=0.05)
    assert stats.silent_fraction == pytest.approx(0.5, abs=0.02)
    assert audio_problems(stats, Limits()) == [Reason.LOW_SAMPLE_RATE, Reason.CLIPPING, Reason.SILENCE]


def test_empty_audio_is_too_short() -> None:
    assert Reason.TOO_SHORT in audio_problems(measure([], 22050, 1, -45), Limits())


@pytest.mark.parametrize(
    ("text", "seconds", "expected"),
    [
        (SENTENCE, 2.5, []),
        (SENTENCE, 20.0, [Reason.TEXT_TOO_SLOW]),
        (SENTENCE, 0.5, [Reason.TEXT_TOO_FAST]),
        ("...", 2.0, [Reason.EMPTY_TEXT]),
        ("Pokoj číslo 007 je volný", 2.0, [Reason.UNREAD_DIGITS]),
    ],
)
def test_checks_text_against_duration(text: str, seconds: float, expected: list[Reason]) -> None:
    assert text_problems(text, seconds, Limits()) == expected


def test_split_is_stable_and_never_leaves_train_empty() -> None:
    clips = [PreparedClip(f"c{i}", "a", "a", 1.0) for i in range(40)]

    train, validation = split_validation(clips, 0.1, seed=1)

    assert (len(train), len(validation)) == (36, 4)
    assert split_validation(clips[::-1], 0.1, seed=1)[1] == validation[::-1]
    assert split_validation(clips[:2], 0.9, seed=1)[0]
    assert split_validation(clips, 0, seed=1) == (clips, [])


def test_reads_common_voice_table_with_quotes(tmp_path: Path) -> None:
    (tmp_path / "clips").mkdir()
    (tmp_path / "clips" / "a.mp3").write_bytes(b"x")
    (tmp_path / "validated.tsv").write_text(
        'client_id\tpath\tsentence\nspk\ta.mp3\t"Ahoj, řekl.\n', encoding="utf-8"
    )

    (clip,) = load_clips(tmp_path)

    assert (clip.id, clip.text, clip.speaker) == ("a", '"Ahoj, řekl.', "spk")
    assert clip.audio == tmp_path / "clips" / "a.mp3"


def make_source(folder: Path) -> Path:
    wavs = folder / "wavs"
    wavs.mkdir(parents=True)
    speech = tone(2.5, 44100)
    write_wav(wavs / "good.wav", speech, channels=2)
    write_wav(wavs / "also_good.wav", tone(2.5, 22050), rate=22050)
    write_wav(wavs / "wrong.wav", speech)
    write_wav(wavs / "short.wav", tone(0.3, 44100))
    write_wav(wavs / "loud.wav", [32767] * len(speech))
    (wavs / "broken.wav").write_bytes(b"not audio")
    write_wav(folder.parent / "outside.wav", speech)
    ids = ["good", "also_good", "wrong", "short", "loud", "broken", "absent", "../../outside", "good"]
    lines = "".join(f"{clip_id}|{SENTENCE}\n" for clip_id in ids)
    (folder / "metadata.csv").write_text(lines, encoding="utf-8")
    return folder


@needs_converter
def test_builds_a_dataset_and_reports_every_rejection(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    source = make_source(tmp_path / "source")
    out = tmp_path / "out"
    monkeypatch.setattr(dataset_cli, "StudioApiNormalizer", FakeNormalizer)
    monkeypatch.setattr("voice_lab.adapters.whisper.WhisperTranscriber", FakeTranscriber)

    exit_code = dataset_cli.main(
        [str(source), "--out", str(out), "--transcribe", "--validation-fraction", "0.5"]
    )

    assert exit_code == 0
    assert sorted(path.name for path in (out / "wavs").iterdir()) == ["also_good.wav", "good.wav"]
    for path in (out / "wavs").iterdir():
        samples, rate, channels = read_wav(path)
        assert (rate, channels) == (22050, 1)
        assert len(samples) == pytest.approx(2.5 * 22050, abs=200)
    train = (out / "train.csv").read_text(encoding="utf-8").splitlines()
    validation = (out / "validation.csv").read_text(encoding="utf-8").splitlines()
    assert len(train) == len(validation) == 1
    assert (out / "metadata.csv").read_text(encoding="utf-8").splitlines() == train
    with (out / "metadata.csv").open(encoding="utf-8") as file:
        rows = list(csv.reader(file, delimiter="|"))
    assert len(rows) == 1
    assert rows[0][0] in {"also_good", "good"}
    assert rows[0][1] == SENTENCE
    rejected = (out / "rejected.csv").read_text(encoding="utf-8")
    for expected in (
        "wrong,transcript-mismatch",
        "short,too-short",
        "loud,clipping",
        "broken,unreadable-audio",
        "absent,missing-audio",
        "outside,unsafe-path",
        "good,duplicate-id",
    ):
        assert expected in rejected
    report = json.loads((out / "report.json").read_text(encoding="utf-8"))
    assert (report["accepted"], report["rejected"]) == (2, 7)
    assert (out / ".gitignore").read_text(encoding="utf-8") == "*\n"


@needs_converter
def test_unreachable_api_leaves_no_partial_dataset(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
) -> None:
    source = make_source(tmp_path / "source")
    monkeypatch.setattr(dataset_cli, "StudioApiNormalizer", UnreachableNormalizer)

    exit_code = dataset_cli.main([str(source), "--out", str(tmp_path / "out")])

    assert exit_code == 2
    assert "Start it in another terminal" in capsys.readouterr().err
    assert sorted(path.name for path in tmp_path.iterdir()) == ["outside.wav", "source"]


class Converts:
    def decode(self, source: Path, destination: Path) -> None:
        shutil.copyfile(source, destination)

    def resample(self, source: Path, destination: Path, sample_rate: int) -> None:  # noqa: ARG002
        shutil.copyfile(source, destination)


def test_an_english_dataset_keeps_its_numbers_and_never_asks_the_studio(tmp_path: Path) -> None:
    class Hears:
        def transcribe(self, wav: Path, language: str) -> str:
            assert (wav.name, language) == ("a.wav", "en")
            return "This room costs two hundred and fifty dollars."

    write_wav(tmp_path / "a.wav", tone(2.5, 22050), rate=22050)
    tools = DatasetTools(Converts(), UnreachableNormalizer(""), Hears(), ENGLISH)
    clip = SourceClip("a", tmp_path / "a.wav", "This room costs 250 dollars.")

    result = prepare_clips([clip], tmp_path, tmp_path / "out", tools, Limits())

    assert [item.spoken for item in result.accepted] == ["This room costs 250 dollars."]


def test_a_czech_clip_with_other_words_is_rejected_even_when_a_digit_was_heard(tmp_path: Path) -> None:
    class Hears:
        def transcribe(self, wav: Path, language: str) -> str:  # noqa: ARG002
            return "úplně jiná věta do 21 km"

    write_wav(tmp_path / "a.wav", tone(2.5, 22050), rate=22050)
    tools = DatasetTools(Converts(), FakeNormalizer(""), Hears())
    clip = SourceClip("a", tmp_path / "a.wav", SENTENCE)

    result = prepare_clips([clip], tmp_path, tmp_path / "out", tools, Limits())

    assert [item.reasons for item in result.rejected] == [(Reason.TRANSCRIPT_MISMATCH,)]


def test_a_heard_text_the_normaliser_refuses_rejects_only_that_clip(tmp_path: Path) -> None:
    class Hallucinates:
        def transcribe(self, wav: Path, language: str) -> str:  # noqa: ARG002
            return "bla " * 1000

    class RefusesLongText:
        def normalize(self, text: str) -> str:
            if len(text) > 100:
                msg = "too long"
                raise ValueError(msg)
            return text

    write_wav(tmp_path / "a.wav", tone(2.5, 22050), rate=22050)
    tools = DatasetTools(Converts(), RefusesLongText(), Hallucinates())
    clip = SourceClip("a", tmp_path / "a.wav", SENTENCE)

    result = prepare_clips([clip], tmp_path, tmp_path / "out", tools, Limits())

    assert [(item.clip_id, item.reasons) for item in result.rejected] == [
        ("a", (Reason.NORMALISATION_FAILED,))
    ]
    assert not list((tmp_path / "out" / "wavs").iterdir())


def test_refuses_to_write_into_a_folder_with_files(
    tmp_path: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    (tmp_path / "keep.txt").write_text("mine", encoding="utf-8")

    assert dataset_cli.main([str(tmp_path), "--out", str(tmp_path)]) == 2
    assert "not empty" in capsys.readouterr().err


@pytest.mark.parametrize(
    ("written", "expected"),
    [
        (["book.001", "book.002", "book.003"], ["book.001", "book.002", "book.003"]),
        (["spk1/001", "spk2/001"], ["spk1/001", "spk2/001"]),
        (["a.wav", "b.FLAC", "wavs/c.wav", "./d"], ["a", "b", "c", "d"]),
    ],
)
def test_only_audio_extensions_are_cut_from_clip_ids(
    tmp_path: Path, written: list[str], expected: list[str]
) -> None:
    lines = "".join(f"{clip_id}|{SENTENCE}\n" for clip_id in written)
    (tmp_path / "metadata.csv").write_text(lines, encoding="utf-8")

    assert [clip.id for clip in load_clips(tmp_path)] == expected


def test_validation_clips_are_left_out_of_the_training_metadata(tmp_path: Path) -> None:
    train = [PreparedClip("b", "B", "bé", 1.0), PreparedClip("a", "A", "á", 1.0)]
    validation = [PreparedClip("c", "C", "cé", 1.0)]

    write_dataset(tmp_path, DatasetReport(train, validation, [], Limits(), 0, {}))

    assert (tmp_path / "metadata.csv").read_text(encoding="utf-8") == "a|á\nb|bé\n"
    assert (tmp_path / "validation.csv").read_text(encoding="utf-8") == "c|cé\n"
    assert (tmp_path / "originals.csv").read_text(encoding="utf-8") == "a|A\nb|B\nc|C\n"
    assert json.loads((tmp_path / "report.json").read_text(encoding="utf-8"))["accepted"] == 3
