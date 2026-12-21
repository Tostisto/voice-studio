import re
from collections.abc import Mapping
from dataclasses import dataclass, field

from voice_lab.domain.errors import LibraryError
from voice_lab.domain.language import CZECH, Language

_NAME = re.compile(r"[a-z0-9_]{1,40}")
_SENTENCE_END = re.compile(r"(?<=[.!?…])\s+|\n+")
_CLIP_SECONDS = (0.5, 30)


def is_name(name: str) -> bool:
    return _NAME.fullmatch(name) is not None


def split_script(text: str) -> list[str]:
    parts = (part.replace("|", " ").strip() for part in _SENTENCE_END.split(text))
    return [part for part in parts if part]


def check_clip_seconds(seconds: float) -> None:
    shortest, longest = _CLIP_SECONDS
    if not shortest <= seconds <= longest:
        msg = f"a clip should be half a second to 30 seconds, this one is {seconds:.1f}"
        raise LibraryError(msg)


def clip_id(index: int) -> str:
    return f"s{index:04d}"


@dataclass(slots=True)
class Script:
    speaker: str
    sentences: list[str]
    language: Language = CZECH
    flagged: dict[str, list[str]] | None = None
    pronunciations: dict[str, str] | None = None
    removed: list[int] | None = None
    version: int | None = None
    extra: Mapping[str, object] = field(default_factory=dict)

    def has(self, index: int) -> bool:
        return 0 <= index < len(self.sentences) and index not in (self.removed or ())

    def current(self) -> list[str]:
        return [text if self.has(index) else "" for index, text in enumerate(self.sentences)]


@dataclass(frozen=True, slots=True)
class Dataset:
    id: str
    script: Script
    lengths: dict[int, float]
    previous: list[int]
    consented: str

    @property
    def recorded(self) -> list[int]:
        return list(self.lengths)

    @property
    def seconds(self) -> int:
        return round(sum(self.lengths.values()))
