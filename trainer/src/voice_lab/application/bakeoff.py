import time
from collections.abc import Callable, Iterable, Iterator
from dataclasses import dataclass
from pathlib import Path

from voice_lab.application.ports import Synthesizer, TextNormalizer, Transcriber
from voice_lab.application.wav import wav_seconds
from voice_lab.domain.bakeoff import SentenceResult, TestSentence
from voice_lab.domain.language import CZECH
from voice_lab.domain.scoring import character_error_rate


@dataclass(frozen=True, slots=True)
class Scorer:
    transcriber: Transcriber
    normalizer: TextNormalizer | None = None

    def error_rate(self, sentence: TestSentence, wav: Path) -> float:
        heard = self.transcriber.transcribe(wav, CZECH.code)
        if self.normalizer is not None:
            heard = self.normalizer.normalize(heard)
        return character_error_rate(sentence.spoken, heard)


def run_bakeoff(
    sentences: Iterable[TestSentence],
    synthesizer: Synthesizer,
    output: Path,
    scorer: Scorer | None = None,
    clock: Callable[[], float] = time.perf_counter,
) -> Iterator[SentenceResult]:
    output.mkdir(parents=True, exist_ok=True)
    for sentence in sentences:
        started = clock()
        audio = synthesizer.synthesize(sentence.text)
        elapsed = clock() - started

        path = output / f"{sentence.id}.wav"
        path.write_bytes(audio)
        error = None if scorer is None else scorer.error_rate(sentence, path)

        yield SentenceResult(sentence.id, sentence.category, elapsed, wav_seconds(audio), error)
