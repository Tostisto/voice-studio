from collections.abc import Mapping
from dataclasses import fields
from typing import TYPE_CHECKING

from voice_lab.domain.language import CZECH, LANGUAGES
from voice_lab.domain.rounds import KINDS, RATINGS, STATUSES, Round, Sample
from voice_lab.domain.script import Dataset, Script

if TYPE_CHECKING:
    from _typeshed import DataclassInstance


def _keys(kind: type["DataclassInstance"]) -> tuple[str, ...]:
    return tuple(field.name for field in fields(kind) if field.name not in ("id", "extra"))


_SAMPLE_KEYS = _keys(Sample)
_SCRIPT_KEYS = _keys(Script)
_ROUND_KEYS = _keys(Round)


class _OddFileError(ValueError): ...


def _object(value: object) -> dict[str, object]:
    if not isinstance(value, dict):
        msg = "expected a JSON object"
        raise _OddFileError(msg)
    return value


def _optional[T](data: Mapping[str, object], key: str, kind: type[T]) -> T | None:
    value = data.get(key)
    if value is None:
        return None
    if not isinstance(value, kind) or (isinstance(value, bool) and kind is not bool):
        msg = f"{key!r} should be of type {kind.__name__}"
        raise _OddFileError(msg)
    return value


def _required[T](data: Mapping[str, object], key: str, kind: type[T]) -> T:
    value = _optional(data, key, kind)
    if value is None:
        msg = f"{key!r} is missing"
        raise _OddFileError(msg)
    return value


def _number(data: Mapping[str, object], key: str) -> float | None:
    value = data.get(key)
    if value is not None and (isinstance(value, bool) or not isinstance(value, int | float)):
        msg = f"{key!r} should be a number"
        raise _OddFileError(msg)
    return value


def _strings(value: object) -> list[str]:
    if not isinstance(value, list) or not all(isinstance(item, str) for item in value):
        msg = "expected a list of texts"
        raise _OddFileError(msg)
    return value


def _one_of[T](value: object, choices: tuple[T, ...]) -> T:
    for choice in choices:
        if choice == value:
            return choice
    msg = f"unexpected value {value!r}"
    raise _OddFileError(msg)


def _unknown(data: Mapping[str, object], known: tuple[str, ...]) -> dict[str, object]:
    return {key: value for key, value in data.items() if key not in known}


def _without_none(content: dict[str, object]) -> dict[str, object]:
    return {key: value for key, value in content.items() if value is not None}


def _sample_from_json(content: object) -> Sample:
    data = _object(content)
    rating = data.get("rating")
    return Sample(
        file=_required(data, "file", str),
        rating=None if rating is None else _one_of(rating, RATINGS),
        ready=_optional(data, "ready", bool) or False,
        text=_optional(data, "text", str),
        extra=_unknown(data, _SAMPLE_KEYS),
    )


def _sample_to_json(sample: Sample) -> dict[str, object]:
    return {
        **sample.extra,
        "file": sample.file,
        **_without_none({"text": sample.text}),
        "rating": sample.rating,
        "ready": sample.ready,
    }


def _number_in_title(title: str) -> int | None:
    word, _, rest = title.partition(" ")
    number = rest.partition(",")[0]
    return int(number) if word == "Snapshot" and number.isdecimal() else None


def round_from_json(round_id: str, content: object) -> Round:
    data = _object(content)
    samples = _optional(data, "samples", list) or []
    kind = _one_of(data.get("kind"), KINDS)
    text = _optional(data, "text", str) or ""
    return Round(
        id=round_id,
        kind=kind,
        status=_one_of(data.get("status"), STATUSES),
        created=_required(data, "created", str),
        voice=_optional(data, "voice", str) or "",
        text=text,
        message=_optional(data, "message", str) or "",
        samples=[_sample_from_json(sample) for sample in samples],
        number=_optional(data, "number", int) or (_number_in_title(text) if kind == "training" else None),
        baseline=_optional(data, "baseline", bool),
        installed=_optional(data, "installed", str),
        wins=_optional(data, "wins", int),
        comparisons=_optional(data, "comparisons", int),
        score=_number(data, "score"),
        version=_optional(data, "version", int),
        extra=_unknown(data, _ROUND_KEYS),
    )


def round_to_json(item: Round) -> dict[str, object]:
    return {
        **item.extra,
        "kind": item.kind,
        "voice": item.voice,
        "text": item.text,
        "status": item.status,
        "message": item.message,
        "samples": [_sample_to_json(sample) for sample in item.samples],
        "created": item.created,
        **_without_none(
            {
                "number": item.number,
                "baseline": item.baseline,
                "installed": item.installed,
                "wins": item.wins,
                "comparisons": item.comparisons,
                "score": item.score,
                "version": item.version,
            }
        ),
    }


def _numbers(data: Mapping[str, object], key: str) -> list[int] | None:
    found = _optional(data, key, list)
    if found is not None and not all(type(item) is int for item in found):
        msg = f"{key!r} should be a list of numbers"
        raise _OddFileError(msg)
    return found


def script_from_json(content: object) -> Script:
    data = _object(content)
    flagged = _optional(data, "flagged", dict)
    pronunciations = _optional(data, "pronunciations", dict)
    if pronunciations is not None:
        _strings(list(pronunciations.values()))
    return Script(
        speaker=_required(data, "speaker", str),
        sentences=_strings(data.get("sentences")),
        language=LANGUAGES[_one_of(data.get("language", CZECH.code), tuple(LANGUAGES))],
        flagged=None if flagged is None else {key: _strings(value) for key, value in flagged.items()},
        pronunciations=pronunciations,
        removed=_numbers(data, "removed"),
        version=_optional(data, "version", int),
        extra=_unknown(data, _SCRIPT_KEYS),
    )


def script_to_json(script: Script) -> dict[str, object]:
    return {
        **script.extra,
        **_without_none(
            {
                "speaker": script.speaker,
                "sentences": script.sentences,
                "language": script.language.code,
                "flagged": script.flagged,
                "pronunciations": script.pronunciations,
                "removed": script.removed,
                "version": script.version,
            }
        ),
    }


def dataset_to_json(dataset: Dataset) -> dict[str, object]:
    return {
        "id": dataset.id,
        **script_to_json(dataset.script),
        "recorded": dataset.recorded,
        "lengths": {index: round(seconds, 1) for index, seconds in dataset.lengths.items()},
        "previous": dataset.previous,
        "seconds": dataset.seconds,
    }


def consent_date(content: object) -> str:
    return _required(_object(content), "date", str)
