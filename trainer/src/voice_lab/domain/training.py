from dataclasses import dataclass

from voice_lab.domain.errors import LibraryError
from voice_lab.domain.language import CZECH

DEFAULT_EPOCHS = 1000
EPOCH_RANGE = (10, 4000)
MINIMUM_CLIPS = 10

_BATCH_SIZES = (8, 16, 24, 32)
_PRECISIONS = ("fp16", "full")
_SAVE_EVERY = (0, 1, 2, 5, 10)
_LEARNING_RATE_RANGE = (1e-6, 1e-3)
_FINAL_RATIO_RANGE = (0.01, 1.0)
_MEL_WEIGHT_RANGE = (10, 100)

_STEPS_BETWEEN_SAVES = 20
_LARGE_SCRIPT_CLIPS = 50


@dataclass(frozen=True, slots=True)
class TrainingOptions:
    base: str = ""
    learning_rate: float = 2e-4
    final_ratio: float = 0.05
    mel_weight: int = 45
    batch_size: int = 16
    precision: str = "fp16"
    save_every: int = 0
    language: str = CZECH.code

    def schedule(self) -> tuple[float, float, int]:
        return self.learning_rate, self.final_ratio, self.mel_weight

    def check(self) -> None:
        for value, (low, high), what in (
            (self.learning_rate, _LEARNING_RATE_RANGE, "the learning rate"),
            (self.final_ratio, _FINAL_RATIO_RANGE, "the final share of the learning rate"),
            (self.mel_weight, _MEL_WEIGHT_RANGE, "the weight of the recordings' sound"),
        ):
            if not low <= value <= high:
                msg = f"{what} must be between {low:g} and {high:g}"
                raise LibraryError(msg)
        if (
            self.batch_size not in _BATCH_SIZES
            or self.precision not in _PRECISIONS
            or self.save_every not in _SAVE_EVERY
        ):
            msg = "choose one of the offered training settings"
            raise LibraryError(msg)


def save_every(options: TrainingOptions, clips: int, epochs: int) -> int:
    steps = max(1, clips // options.batch_size)
    wanted = options.save_every or -(-_STEPS_BETWEEN_SAVES // steps)
    return max(every for every in _SAVE_EVERY if every and every <= max(1, wanted) and epochs % every == 0)


def held_back(clips: int) -> int:
    return 5 if clips >= _LARGE_SCRIPT_CLIPS else 2


@dataclass(frozen=True, slots=True)
class Point:
    stage: int
    epoch: int
    distance: float
