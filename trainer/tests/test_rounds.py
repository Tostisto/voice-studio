from pathlib import Path

import pytest

from voice_lab.adapters.storage.records import round_from_json, round_to_json
from voice_lab.application.lab import Lab
from voice_lab.composition import build_lab
from voice_lab.domain.errors import LibraryError

from .conftest import new_round, plain_setup


def test_a_start_gives_up_interrupted_snapshots_and_leaves_clone_rounds_alone(
    lab: Lab, tmp_path: Path
) -> None:
    snapshot, clone = new_round(lab, "training", "running"), new_round(lab, "clone", "running")

    again = build_lab(plain_setup(tmp_path))
    assert again.rounds.get(snapshot).status == "running"
    again.fail_interrupted()

    assert again.rounds.get(snapshot).status == "failed"
    assert again.rounds.get(clone).status == "running"


def test_only_the_samples_of_a_snapshot_are_rated(lab: Lab) -> None:
    snapshot, clone = (new_round(lab, kind, samples=1) for kind in ("training", "clone"))

    lab.training.rate(snapshot, 0, "good")

    assert lab.rounds.get(snapshot).samples[0].rating == "good"
    for round_id, index, rating in ((snapshot, 1, "good"), (snapshot, 0, "great"), (clone, 0, "good")):
        with pytest.raises(LibraryError):
            lab.training.rate(round_id, index, rating)


@pytest.mark.parametrize(
    "content",
    [
        "[]",
        '{"status": "done", "created": "x"}',
        '{"kind": "training", "status": "lost", "created": "x"}',
        '{"kind": "training", "status": "done"}',
        '{"kind": "training", "status": "done", "created": "x", "samples": [{"rating": null}]}',
        '{"kind": "training", "status": "done", "created": "x", "samples": {}}',
    ],
)
def test_an_odd_round_file_is_skipped_and_blocks_a_delete(lab: Lab, content: str) -> None:
    lab.recording.add_script("me", "Test Speaker", "Věta.")
    odd = lab.rounds.folder("abc") / "round.json"
    odd.parent.mkdir(parents=True)
    odd.write_text(content)

    assert lab.rounds.listed() == []
    with pytest.raises(LibraryError, match="cannot read"):
        lab.training.delete_dataset("me")


@pytest.mark.parametrize(
    ("kind", "text", "number"),
    [
        ("training", "Snapshot 3", 3),
        ("training", "Snapshot 12, stage 2, epoch 9", 12),
        ("training", "Stock voice, for comparison", None),
        ("training", "Snapshot", None),
        ("clone", "Snapshot 3", None),
    ],
)
def test_a_snapshot_saved_without_its_number_gets_it_from_the_title(
    kind: str, text: str, number: int | None
) -> None:
    saved = {"kind": kind, "status": "done", "created": "x", "text": text}

    item = round_from_json("one", saved)

    assert item.number == number
    assert round_from_json("one", round_to_json(item) | {"text": ""}).number == number
