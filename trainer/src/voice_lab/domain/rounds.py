from collections.abc import Mapping
from dataclasses import dataclass, field
from typing import Literal, get_args

Kind = Literal["clone", "training"]
Status = Literal["queued", "running", "done", "failed"]
Rating = Literal["good", "bad"]

KINDS: tuple[Kind, ...] = get_args(Kind)
STATUSES: tuple[Status, ...] = get_args(Status)
RATINGS: tuple[Rating, ...] = get_args(Rating)


@dataclass(slots=True)
class Sample:
    file: str
    rating: Rating | None = None
    ready: bool = False
    text: str | None = None
    extra: Mapping[str, object] = field(default_factory=dict)


@dataclass(slots=True)
class Round:
    kind: Kind
    status: Status
    id: str = ""
    created: str = ""
    voice: str = ""
    text: str = ""
    message: str = ""
    samples: list[Sample] = field(default_factory=list)
    number: int | None = None
    baseline: bool | None = None
    installed: str | None = None
    wins: int | None = None
    comparisons: int | None = None
    score: float | None = None
    version: int | None = None
    extra: Mapping[str, object] = field(default_factory=dict)

    @property
    def unfinished(self) -> bool:
        return self.status in ("queued", "running")
