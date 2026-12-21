from dataclasses import dataclass


@dataclass(frozen=True, slots=True)
class TestSentence:
    __test__ = False

    id: str
    category: str
    text: str
    spoken: str


@dataclass(frozen=True, slots=True)
class SentenceResult:
    sentence_id: str
    category: str
    seconds_to_generate: float
    audio_seconds: float
    character_error_rate: float | None

    @property
    def real_time_factor(self) -> float:
        return self.seconds_to_generate / self.audio_seconds
