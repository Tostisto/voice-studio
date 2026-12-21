import hashlib
import math
import re
from collections.abc import Sequence
from dataclasses import dataclass
from enum import StrEnum
from pathlib import Path

from voice_lab.domain.scoring import canonical

SAMPLE_RATE = 22050
CLIPS_FOLDER = "wavs"
CLIPS_TABLE = "metadata.csv"
SILENCE_DBFS = -45.0
FULL_SCALE = 32768
_CLIPPED_LEVEL = 32700
_QUIET_PEAK = 3300
_WINDOW_SECONDS = 0.02
_UNSAFE_ID = re.compile(r"[^\w-]+")


class Reason(StrEnum):
    UNSAFE_PATH = "unsafe-path"
    MISSING_AUDIO = "missing-audio"
    UNREADABLE_AUDIO = "unreadable-audio"
    DUPLICATE_ID = "duplicate-id"
    EMPTY_TEXT = "empty-text"
    TOO_SHORT = "too-short"
    TOO_LONG = "too-long"
    LOW_SAMPLE_RATE = "low-sample-rate"
    CLIPPING = "clipping"
    SILENCE = "too-much-silence"
    NORMALISATION_FAILED = "normalisation-failed"
    UNREAD_DIGITS = "digits-left-after-normalisation"
    TEXT_TOO_SLOW = "too-few-characters-per-second"
    TEXT_TOO_FAST = "too-many-characters-per-second"
    TRANSCRIPT_MISMATCH = "transcript-mismatch"


@dataclass(frozen=True, slots=True)
class SourceClip:
    id: str
    audio: Path
    text: str
    speaker: str | None = None


@dataclass(frozen=True, slots=True)
class AudioStats:
    seconds: float
    sample_rate: int
    clipped_fraction: float
    silent_fraction: float
    voiced_seconds: float


@dataclass(frozen=True, slots=True)
class Limits:
    min_seconds: float = 1.0
    max_seconds: float = 15.0
    min_sample_rate: int = SAMPLE_RATE
    max_clipped_fraction: float = 0.001
    max_silent_fraction: float = 0.4
    silence_dbfs: float = SILENCE_DBFS
    min_characters_per_second: float = 5.0
    max_characters_per_second: float = 25.0
    max_mismatch: float = 0.2


@dataclass(frozen=True, slots=True)
class Rejection:
    clip_id: str
    reasons: tuple[Reason, ...]
    detail: str = ""


@dataclass(frozen=True, slots=True)
class PreparedClip:
    id: str
    text: str
    spoken: str
    seconds: float


def linear(dbfs: float) -> float:
    return FULL_SCALE * 10 ** (dbfs / 20)


def window_size(sample_rate: int) -> int:
    return max(1, round(sample_rate * _WINDOW_SECONDS))


def rms(samples: Sequence[int]) -> float:
    return math.sqrt(sum(value * value for value in samples) / len(samples))


def voiced_windows(samples: Sequence[int], window: int, silence_dbfs: float) -> list[bool]:
    threshold = linear(silence_dbfs)
    return [rms(samples[start : start + window]) > threshold for start in range(0, len(samples), window)]


def measure(samples: Sequence[int], sample_rate: int, channels: int, silence_dbfs: float) -> AudioStats:
    if not samples:
        return AudioStats(0.0, sample_rate, 0.0, 1.0, 0.0)
    window = window_size(sample_rate) * channels
    voiced = voiced_windows(samples, window, silence_dbfs)

    seconds = len(samples) / channels / sample_rate
    clipped = sum(1 for value in samples if abs(value) >= _CLIPPED_LEVEL) / len(samples)
    silent = voiced.count(False) / len(voiced)
    if not any(voiced):
        return AudioStats(seconds, sample_rate, clipped, silent, 0.0)
    first = voiced.index(True)
    last = len(voiced) - 1 - voiced[::-1].index(True)
    voiced_seconds = min(seconds, (last - first + 1) * window / channels / sample_rate)
    return AudioStats(seconds, sample_rate, clipped, silent, voiced_seconds)


def audio_problems(stats: AudioStats, limits: Limits) -> list[Reason]:
    checks = (
        (stats.seconds < limits.min_seconds, Reason.TOO_SHORT),
        (stats.seconds > limits.max_seconds, Reason.TOO_LONG),
        (stats.sample_rate < limits.min_sample_rate, Reason.LOW_SAMPLE_RATE),
        (stats.clipped_fraction > limits.max_clipped_fraction, Reason.CLIPPING),
        (stats.silent_fraction > limits.max_silent_fraction, Reason.SILENCE),
    )
    return [reason for failed, reason in checks if failed]


def text_problems(spoken: str, voiced_seconds: float, limits: Limits) -> list[Reason]:
    letters = canonical(spoken)
    if not letters:
        return [Reason.EMPTY_TEXT]
    problems: list[Reason] = []
    if any(character.isdigit() for character in letters):
        problems.append(Reason.UNREAD_DIGITS)
    if voiced_seconds > 0:
        rate = len(letters) / voiced_seconds
        if rate < limits.min_characters_per_second:
            problems.append(Reason.TEXT_TOO_SLOW)
        elif rate > limits.max_characters_per_second:
            problems.append(Reason.TEXT_TOO_FAST)
    return problems


_TAKE_LIMITS = Limits()
_ADVICE = {
    Reason.TOO_SHORT: "very short",
    Reason.TOO_LONG: f"longer than {_TAKE_LIMITS.max_seconds:.0f} seconds, split the sentence",
    Reason.LOW_SAMPLE_RATE: "sample rate too low",
    Reason.CLIPPING: "too loud and distorted, move back from the microphone",
    Reason.SILENCE: "mostly silence, stop sooner after speaking",
}


def take_advice(samples: Sequence[int], sample_rate: int, channels: int) -> list[str]:
    stats = measure(samples, sample_rate, channels, _TAKE_LIMITS.silence_dbfs)
    if max((abs(value) for value in samples), default=0) < _QUIET_PEAK:
        return ["very quiet, move closer to the microphone"]
    return [_ADVICE[reason] for reason in audio_problems(stats, _TAKE_LIMITS)]


def clean_text(text: str) -> str:
    return " ".join(text.replace("|", " ").split())


def safe_id(raw: str) -> str:
    return _UNSAFE_ID.sub("_", raw).strip("_")


def split_validation(
    clips: Sequence[PreparedClip], fraction: float, seed: int
) -> tuple[list[PreparedClip], list[PreparedClip]]:
    if not 0 <= fraction < 1:
        msg = f"validation fraction must be at least 0 and below 1, not {fraction}"
        raise ValueError(msg)
    count = 0
    if fraction > 0 and len(clips) > 1:
        count = min(len(clips) - 1, max(1, round(len(clips) * fraction)))
    ranked = sorted(clips, key=lambda clip: hashlib.sha256(f"{seed}:{clip.id}".encode()).digest())
    held_out = {clip.id for clip in ranked[:count]}
    train = [clip for clip in clips if clip.id not in held_out]
    validation = [clip for clip in clips if clip.id in held_out]
    return train, validation
