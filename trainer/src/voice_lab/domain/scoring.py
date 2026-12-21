import re
import unicodedata

_NOT_WORD = re.compile(r"[^\w\s]")


def canonical(text: str) -> str:
    lowered = unicodedata.normalize("NFC", text).lower()
    return " ".join(_NOT_WORD.sub(" ", lowered).split())


def has_digits(text: str) -> bool:
    return any(character.isdigit() for character in text)


def character_error_rate(reference: str, hypothesis: str) -> float:
    expected = canonical(reference)
    actual = canonical(hypothesis)
    if not expected:
        msg = "reference text is empty"
        raise ValueError(msg)

    previous = list(range(len(actual) + 1))
    for row, expected_char in enumerate(expected, start=1):
        current = [row]
        for column, actual_char in enumerate(actual, start=1):
            substitution = previous[column - 1] + (expected_char != actual_char)
            current.append(min(previous[column] + 1, current[column - 1] + 1, substitution))
        previous = current
    return previous[-1] / len(expected)
