import re
from collections.abc import Mapping
from dataclasses import dataclass

from voice_lab.domain.errors import LibraryError

_MAXIMUM_VARIETY = 1.2
DEFAULT_VARIETY = 0.667
DEFAULT_RHYTHM = 0.8
_MOST_PRONUNCIATIONS = 200
_LONGEST_PRONUNCIATION = 200


@dataclass(frozen=True, slots=True)
class Tuning:
    variety: float
    rhythm: float
    pronunciations: Mapping[str, str]

    def check(self) -> None:
        if not all(0 <= value <= _MAXIMUM_VARIETY for value in (self.variety, self.rhythm)):
            msg = f"variety and rhythm go from 0 to {_MAXIMUM_VARIETY}"
            raise LibraryError(msg)
        check_pronunciations(self.pronunciations)


def check_pronunciations(entries: Mapping[str, str]) -> None:
    too_long = any(len(word) + len(said) > _LONGEST_PRONUNCIATION for word, said in entries.items())
    if too_long or len(entries) > _MOST_PRONUNCIATIONS:
        msg = f"at most {_MOST_PRONUNCIATIONS} words, each with a short respelling"
        raise LibraryError(msg)


def cleaned(entries: Mapping[str, str]) -> dict[str, str]:
    return {word.strip(): said.strip() for word, said in entries.items() if word.strip() and said.strip()}


def respell(text: str, entries: Mapping[str, str]) -> str:
    lookup = {word.lower(): said for word, said in cleaned(entries).items()}
    if not lookup:
        return text
    words = "|".join(re.escape(word) for word in sorted(lookup, key=len, reverse=True))
    found = rf"(?<![^\W_])(?:{words})(?![^\W_])"
    return re.sub(found, lambda m: lookup.get(m[0].lower(), m[0]), text, flags=re.IGNORECASE)


@dataclass(frozen=True, slots=True)
class PiperVoice:
    id: str
    bytes: int
    license: str
    credit: str
    trained: bool
    tuning: Tuning
