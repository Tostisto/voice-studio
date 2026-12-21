from collections.abc import Sequence
from dataclasses import dataclass, field
from typing import Literal

from voice_lab.domain.dataset import Limits, Reason

_LIMITS = Limits()
_PAUSE = 0.6
_SMALL_PAUSE = 0.2
_BEFORE, _AFTER = 0.1, 0.2
_SENTENCE_ENDS = (".", "?", "!", "…")
_CLAUSE_ENDS = (",", ";", ":", *_SENTENCE_ENDS)

PieceState = Literal["todo", "kept", "discarded", "rejected", "joined"]
TrackStatus = Literal["cutting", "done", "failed"]


@dataclass(frozen=True, slots=True)
class Word:
    start: float
    end: float
    text: str


@dataclass(slots=True)
class Piece:
    start: float
    end: float
    text: str
    state: PieceState = "todo"
    reason: str = ""
    track: str = ""
    sentence: int | None = None
    edited: str = ""
    joined: list[int] = field(default_factory=list)

    @property
    def is_open(self) -> bool:
        return self.state in ("todo", "rejected")


@dataclass(slots=True)
class Track:
    id: str
    file: str
    status: TrackStatus
    message: str


@dataclass(slots=True)
class Import:
    tracks: list[Track]
    pieces: list[Piece]

    def track(self, track_id: str) -> Track | None:
        return next((track for track in self.tracks if track.id == track_id), None)

    def parts(self, index: int) -> list[int]:
        return [index, *self.pieces[index].joined]

    def text(self, index: int) -> str:
        return (
            self.pieces[index].edited
            or " ".join(self.pieces[part].text for part in self.parts(index)).strip()
        )

    def seconds(self, index: int) -> float:
        return sum(self.pieces[part].end - self.pieces[part].start for part in self.parts(index))

    def following(self, index: int) -> int | None:
        later = range(self.parts(index)[-1] + 1, len(self.pieces))
        return next((i for i in later if self.pieces[i].is_open), None)

    def join(self, index: int, following: int) -> None:
        first, second = self.pieces[index], self.pieces[following]
        if first.edited or second.edited:
            first.edited = f"{self.text(index)} {self.text(following)}"
        first.joined = [*first.joined, following, *second.joined]
        first.state = "todo"
        second.joined, second.state = [], "joined"

    def separate(self, index: int) -> None:
        for part in self.parts(index):
            self.pieces[part].state = "rejected" if self.pieces[part].reason else "todo"
        self.pieces[index].joined, self.pieces[index].edited = [], ""

    @property
    def finished(self) -> bool:
        return all(track.status == "done" for track in self.tracks) and all(
            piece.state in ("kept", "joined") for piece in self.pieces
        )


def whole(words: Sequence[Word], seconds: float) -> Piece:
    return Piece(0.0, round(seconds, 3), " ".join(word.text.strip() for word in words))


def cut(words: Sequence[Word], seconds: float) -> list[Piece]:
    groups = [group for sentence in _sentences(words) for group in _fitted(sentence)]
    pieces = []
    for index, group in enumerate(groups):
        earlier = (groups[index - 1][-1].end + group[0].start) / 2 if index else 0.0
        later = (group[-1].end + groups[index + 1][0].start) / 2 if index + 1 < len(groups) else seconds
        start = max(group[0].start - _BEFORE, earlier, 0.0)
        end = min(group[-1].end + _AFTER, later, seconds)
        text = " ".join(word.text.strip() for word in group)
        if end - start >= _LIMITS.min_seconds:
            pieces.append(Piece(round(start, 3), round(end, 3), text))
    return pieces


def _sentences(words: Sequence[Word]) -> list[list[Word]]:
    found: list[list[Word]] = []
    group: list[Word] = []
    for index, word in enumerate(words):
        group.append(word)
        gap = words[index + 1].start - word.end if index + 1 < len(words) else _PAUSE
        ended = word.text.strip().endswith(_SENTENCE_ENDS) and gap >= _SMALL_PAUSE
        long_enough = word.end - group[0].start >= _LIMITS.min_seconds
        if gap >= _PAUSE or (ended and long_enough):
            found.append(group)
            group = []
    if group:
        found.append(group)
    return found


def _fitted(group: list[Word]) -> list[list[Word]]:
    length = group[-1].end - group[0].start
    if length <= _LIMITS.max_seconds - _BEFORE - _AFTER:
        return [group]
    middle = group[0].start + length / 2
    places = []
    for index in range(1, len(group)):
        before, after = group[index - 1], group[index]
        gap = after.start - before.end
        if gap >= _SMALL_PAUSE or before.text.strip().endswith(_CLAUSE_ENDS):
            places.append((-gap, abs(before.end - middle), index))
    if not places:
        return []
    index = min(places)[2]
    return [*_fitted(group[:index]), *_fitted(group[index:])]


_WHY = {
    Reason.TOO_SHORT: "very short",
    Reason.TOO_LONG: "too long",
    Reason.LOW_SAMPLE_RATE: "sample rate too low",
    Reason.CLIPPING: "distorted, the recording is too loud here",
    Reason.SILENCE: "mostly silence or too quiet",
    Reason.EMPTY_TEXT: "no words heard",
    Reason.TEXT_TOO_SLOW: "too few words for its length",
    Reason.TEXT_TOO_FAST: "more words than could be said in this time",
}


def explain(reasons: Sequence[Reason]) -> str:
    return ", ".join(_WHY.get(reason, reason.value) for reason in reasons)
