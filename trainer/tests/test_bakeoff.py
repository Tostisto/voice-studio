from itertools import count
from pathlib import Path

from voice_lab.adapters.files import load_sentences, write_results
from voice_lab.application.bakeoff import Scorer, run_bakeoff
from voice_lab.domain.bakeoff import TestSentence

from .wavs import wav


class FakeSynthesizer:
    def synthesize(self, text: str) -> bytes:  # noqa: ARG002
        return wav(1)


class FakeTranscriber:
    def transcribe(self, wav: Path, language: str) -> str:  # noqa: ARG002
        return "pět korun"


def test_bakeoff_saves_audio_and_scores_against_the_spoken_form(tmp_path: Path) -> None:
    ticks = count()
    sentence = TestSentence("a", "numbers", "5 Kč", "pět korun")

    results = list(
        run_bakeoff([sentence], FakeSynthesizer(), tmp_path, Scorer(FakeTranscriber()), lambda: next(ticks))
    )

    assert (tmp_path / "a.wav").exists()
    assert results[0].real_time_factor == 1.0
    assert results[0].character_error_rate == 0
    write_results(tmp_path / "results.csv", results)
    assert "numbers" in (tmp_path / "results.csv").read_text(encoding="utf-8")


def test_shipped_sentences_load() -> None:
    assert load_sentences(Path(__file__).parent.parent / "data" / "sentences.cs.jsonl")


class DigitTranscriber:
    def transcribe(self, wav: Path, language: str) -> str:  # noqa: ARG002
        return "5 Kč"


class CrownNormalizer:
    def normalize(self, text: str) -> str:
        return text.replace("5 Kč", "pět korun")


def test_transcript_digits_are_spelled_out_before_scoring(tmp_path: Path) -> None:
    sentence = TestSentence("a", "numbers", "5 Kč", "pět korun")

    scorer = Scorer(DigitTranscriber(), CrownNormalizer())

    results = list(run_bakeoff([sentence], FakeSynthesizer(), tmp_path, scorer))

    assert results[0].character_error_rate == 0
