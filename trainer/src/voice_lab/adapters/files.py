import csv
import json
from collections.abc import Sequence
from dataclasses import asdict, fields
from pathlib import Path

from voice_lab.domain.bakeoff import SentenceResult, TestSentence


def load_sentences(path: Path) -> list[TestSentence]:
    lines = path.read_text(encoding="utf-8").splitlines()
    try:
        sentences = [TestSentence(**json.loads(line)) for line in lines if line.strip()]
    except TypeError as error:
        msg = f"bad sentence in {path}: {error}"
        raise ValueError(msg) from error
    if not sentences:
        msg = f"no sentences in {path}"
        raise ValueError(msg)
    if len({sentence.id for sentence in sentences}) != len(sentences):
        msg = f"duplicate sentence id in {path}"
        raise ValueError(msg)
    return sentences


def write_results(path: Path, results: Sequence[SentenceResult]) -> None:
    names = [field.name for field in fields(SentenceResult)]
    with path.open("w", encoding="utf-8", newline="") as file:
        writer = csv.DictWriter(file, fieldnames=names)
        writer.writeheader()
        writer.writerows(asdict(result) for result in results)
