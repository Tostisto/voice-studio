import hashlib
from collections.abc import Sequence
from dataclasses import dataclass
from typing import Literal

from voice_lab.domain.language import CZECH

CHOICES_PER_VOICE = 5
_ITERATIONS = 30

TestStatus = Literal["making", "ready", "failed"]


@dataclass(frozen=True, slots=True)
class SpokenVoice:
    id: str
    name: str
    language: str


@dataclass(slots=True)
class Contestant:
    id: str
    name: str
    files: list[str]


@dataclass(frozen=True, slots=True)
class Choice:
    first: int
    second: int
    score: float


@dataclass(slots=True)
class ListeningTest:
    status: TestStatus
    message: str
    sentences: list[str]
    contestants: list[Contestant]
    choices: list[Choice]
    run: str = ""
    language: str = CZECH.code


@dataclass(frozen=True, slots=True)
class Pair:
    first: int
    second: int
    sentence: int


def strengths(count: int, choices: Sequence[Choice]) -> list[float]:
    wins = [0.5] * count
    for choice in choices:
        wins[choice.first] += choice.score
        wins[choice.second] += 1 - choice.score
    values = [1.0] * count
    for _ in range(_ITERATIONS):
        expected = [1 / (value + 1) for value in values]
        for choice in choices:
            share = 1 / (values[choice.first] + values[choice.second])
            expected[choice.first] += share
            expected[choice.second] += share
        values = [won / due for won, due in zip(wins, expected, strict=True)]
    return values


def times_heard(count: int, choices: Sequence[Choice]) -> list[int]:
    return [sum(i in (choice.first, choice.second) for choice in choices) for i in range(count)]


def next_pair(count: int, sentences: int, choices: Sequence[Choice]) -> Pair:
    turn = len(choices)
    heard = times_heard(count, choices)
    values = strengths(count, choices)
    one = min(range(count), key=lambda i: (heard[i], _shuffled(turn, i)))
    other = min(
        (i for i in range(count) if i != one),
        key=lambda i: (
            _times_met(one, i, choices),
            abs(values[i] - values[one]),
            heard[i],
            _shuffled(turn, i),
        ),
    )
    if _shuffled(turn, count) % 2:
        one, other = other, one
    return Pair(one, other, (_times_met(one, other, choices) + one + other) % sentences)


def _times_met(one: int, other: int, choices: Sequence[Choice]) -> int:
    return sum({one, other} == {choice.first, choice.second} for choice in choices)


def _shuffled(turn: int, item: int) -> int:
    return int.from_bytes(hashlib.sha256(f"{turn}:{item}".encode()).digest()[:4])
