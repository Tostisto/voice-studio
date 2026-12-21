import csv
import json
from dataclasses import replace
from pathlib import Path

import pytest

from voice_lab.application.lab import Lab
from voice_lab.composition import build_lab
from voice_lab.domain.errors import LibraryError, NormalizerRefusedError
from voice_lab.domain.language import CZECH, ENGLISH
from voice_lab.domain.script import split_script
from voice_lab.domain.tidy import tidy

from .conftest import plain_setup
from .wavs import tone, wav


def test_recorded_clips_become_training_metadata(lab: Lab) -> None:
    lab.recording.add_script("mine", "Test Speaker", "První věta. Druhá věta.")

    lab.datasets.add_clip("mine", 1, wav(2))

    folder = lab.datasets.folder("mine")
    assert (folder / "metadata.csv").read_text(encoding="utf-8") == "s0001|Druhá věta.\n"
    assert split_script("A | b.\nC") == ["A   b.", "C"]


def test_names_cannot_leave_the_library(lab: Lab) -> None:
    with pytest.raises(LibraryError):
        lab.datasets.folder("../outside")


def test_a_bad_take_is_kept_flagged_and_cleared_by_a_good_one(lab: Lab) -> None:
    lab.recording.add_script("mine", "Test Speaker", "První věta.")

    assert lab.datasets.add_clip("mine", 0, tone(2, 32767)) == [
        "too loud and distorted, move back from the microphone"
    ]
    assert lab.datasets.add_clip("mine", 0, tone(2, 100)) == ["very quiet, move closer to the microphone"]
    assert list(lab.datasets.listed()[0].script.flagged or {}) == ["0"]
    assert lab.datasets.add_clip("mine", 0, tone(2, 8000)) == []
    assert lab.datasets.listed()[0].script.flagged == {}


def test_a_script_grows_and_a_deleted_clip_leaves_the_training_data(lab: Lab) -> None:
    lab.recording.add_script("mine", "Test Speaker", "První věta.")
    lab.datasets.add_clip("mine", 0, tone(2, 8000))

    lab.recording.extend_script("mine", "Druhá věta.")
    lab.datasets.remove_clip("mine", 0)

    found = lab.datasets.listed()[0]
    assert (found.script.sentences, found.recorded) == (["První věta.", "Druhá věta."], [])
    assert not (lab.datasets.folder("mine") / "metadata.csv").read_text(encoding="utf-8")


def test_a_replaced_or_deleted_take_can_be_brought_back(lab: Lab) -> None:
    lab.recording.add_script("mine", "Test Speaker", "První věta.")
    first, second = tone(2, 8000), tone(2, 12000)
    take = lab.datasets.folder("mine") / "wavs" / "s0000.wav"
    lab.datasets.add_clip("mine", 0, first)
    lab.datasets.add_clip("mine", 0, second)

    lab.datasets.restore_clip("mine", 0)
    assert take.read_bytes() == first
    lab.datasets.restore_clip("mine", 0)
    assert take.read_bytes() == second
    lab.datasets.remove_clip("mine", 0)
    lab.datasets.erase_previous("mine", 0)
    assert lab.datasets.listed()[0].previous == []
    lab.datasets.add_clip("mine", 0, second)
    lab.datasets.remove_clip("mine", 0)
    assert lab.datasets.listed()[0].previous == [0]
    lab.datasets.restore_clip("mine", 0)
    assert take.read_bytes() == second


def test_takes_are_trimmed_and_brought_to_one_loudness() -> None:
    quiet = [0] * 22050 + [1000, -1000] * 11025 + [0] * 22050

    result = tidy(quiet, 22050)

    assert len(result) < 22050 + 2 * 2300
    assert max(result) == pytest.approx(3277, abs=40)
    assert list(tidy([0] * 100, 22050)) == [0] * 100


def test_restoring_swaps_the_two_takes_and_keeps_both(bare_lab: Lab) -> None:
    datasets = bare_lab.datasets
    datasets.add("jana", "Jana", ["Ahoj."])
    first, second = wav(1.0), wav(2.0)
    datasets.add_clip("jana", 0, first)
    datasets.add_clip("jana", 0, second)
    folder = datasets.folder("jana")
    assert datasets.get("jana").lengths == {0: 2.0}

    datasets.restore_clip("jana", 0)

    assert datasets.get("jana").lengths == {0: 1.0}
    assert (folder / "wavs/s0000.wav").read_bytes() == first
    assert (folder / "previous/s0000.wav").read_bytes() == second


def test_a_misread_take_is_flagged_unless_it_was_replaced_meanwhile(bare_lab: Lab) -> None:
    bare_lab.datasets.add("jana", "Jana", ["Dobrý den, vítejte."])
    bare_lab.datasets.add_clip("jana", 0, wav(1.0))

    def flags() -> list[str]:
        return (bare_lab.datasets.get("jana").script.flagged or {}).get("0", [])

    before = flags()
    bare_lab.recording.recognizer = lambda *_: ["dobrý den vítejte"]
    bare_lab.recording._check_words("jana", 0)  # noqa: SLF001
    assert flags() == before

    bare_lab.recording.recognizer = lambda *_: ["něco úplně jiného"]
    bare_lab.recording._check_words("jana", 0)  # noqa: SLF001
    assert "něco úplně jiného" in flags()[-1]

    def replaced_while_listening(*_: object) -> list[str]:
        bare_lab.datasets.add_clip("jana", 0, wav(2.0))
        return ["něco úplně jiného"]

    bare_lab.recording.recognizer = replaced_while_listening
    bare_lab.recording._check_words("jana", 0)  # noqa: SLF001
    assert not any("jiného" in problem for problem in flags())


def test_a_misread_czech_take_is_flagged_even_when_a_digit_was_heard(lab: Lab) -> None:
    lab.datasets.add("jana", "Jana", ["Dobrý den, vítejte."])
    lab.datasets.add_clip("jana", 0, tone(1, 8000))
    lab.recording.recognizer = lambda *_: ["úplně jiná věta do 21 km"]

    lab.recording._check_words("jana", 0)  # noqa: SLF001

    assert "21 km" in (lab.datasets.get("jana").script.flagged or {})["0"][-1]


def test_an_english_take_is_checked_in_english_and_a_number_heard_as_digits_is_no_mistake(
    bare_lab: Lab,
) -> None:
    bare_lab.recording.add_script("jane", "Jane", "Page 7. Chapter seven starts here.", ENGLISH)
    heard = {"text": "Chapter 7 starts here."}

    def hears(_: object, language: str) -> list[str]:
        assert language == "en"
        return [heard["text"]]

    assert bare_lab.datasets.get("jane").script.sentences == ["Page 7.", "Chapter seven starts here."]
    bare_lab.datasets.add_clip("jane", 1, tone(1, 8000))
    bare_lab.recording.recognizer = hears
    bare_lab.recording._check_words("jane", 1)  # noqa: SLF001
    assert bare_lab.datasets.get("jane").script.flagged == {}

    heard["text"] = "Something else was said."
    bare_lab.recording._check_words("jane", 1)  # noqa: SLF001
    assert "Something else" in (bare_lab.datasets.get("jane").script.flagged or {})["1"][0]


def test_a_script_saved_before_languages_is_czech(lab: Lab) -> None:
    lab.datasets.add("jana", "Jana", ["Ahoj."], ENGLISH)
    path = lab.datasets.folder("jana") / "script.json"
    assert json.loads(path.read_text(encoding="utf-8"))["language"] == "en"
    assert lab.datasets.get("jana").script.language == ENGLISH

    path.write_text('{"speaker": "Jana", "sentences": ["Ahoj."]}', encoding="utf-8")

    assert lab.datasets.get("jana").script.language == CZECH


class Refusing:
    def normalize(self, text: str) -> str:
        raise NormalizerRefusedError(400, f"too long: {len(text)} characters")


def test_a_text_the_api_refuses_is_reported_not_read_as_it_stands(tmp_path: Path) -> None:
    lab = build_lab(replace(plain_setup(tmp_path), normalizer=Refusing()))

    with pytest.raises(LibraryError, match="400 too long"):
        lab.recording.add_script("mine", "Test Speaker", "Bez čísel.")


def test_damaged_files_are_skipped_and_block_a_delete_that_might_miss_them(lab: Lab) -> None:
    lab.recording.add_script("mine", "Test Speaker", "Věta.")
    lab.datasets.add_clip("mine", 0, wav(1))
    (lab.datasets.folder("mine") / "wavs" / "s0000.wav").write_bytes(b"")
    broken = lab.rounds.folder("abc") / "round.json"
    broken.parent.mkdir(parents=True)
    broken.write_text("{")

    assert lab.rounds.listed() == []
    assert lab.datasets.listed()[0].seconds == 0
    with pytest.raises(LibraryError, match="cannot read"):
        lab.training.delete_dataset("mine")

    runs = lab.trainer.data_folder("mine").parent
    runs.mkdir(parents=True)
    (runs / "epochs.txt").write_text("")
    assert lab.trainer.fixed_epochs("mine") == 1000


def test_files_keep_their_fields_when_they_are_rewritten(lab: Lab) -> None:
    written: dict[str, dict[str, object]] = {
        "rounds/abc/round.json": {
            "kind": "clone",
            "voice": "me",
            "engine": "fake",
            "text": "Ahoj.",
            "spoken": "Ahoj.",
            "parent": None,
            "status": "done",
            "message": "",
            "samples": [
                {
                    "file": "0.wav",
                    "settings": {"seed": 1, "temperature": 1.5, "top_p": 0.8},
                    "rating": None,
                    "ready": True,
                }
            ],
            "created": "2026-01-01T00:00:00+00:00",
            "unknown": 1,
        },
        "datasets/mine/script.json": {"speaker": "Test Speaker", "sentences": ["A."], "unknown": {}},
    }
    home = lab.datasets.folder("mine").parent.parent
    for file, content in written.items():
        (home / file).parent.mkdir(parents=True)
        (home / file).write_text(json.dumps(content))

    lab.rounds.change("abc", lambda _: None)
    lab.datasets.set_version("mine", 1)

    def read(file: str) -> object:
        return json.loads((home / file).read_text(encoding="utf-8"))

    assert read("rounds/abc/round.json") == written["rounds/abc/round.json"]
    assert read("datasets/mine/script.json") == written["datasets/mine/script.json"] | {
        "version": 1,
        "language": "cs",
    }


def test_an_unreadable_consent_counts_as_none(lab: Lab) -> None:
    lab.recording.add_script("mine", "Test Speaker", "Věta.")
    (lab.datasets.folder("mine") / "consent.json").write_text("{")

    assert lab.datasets.get("mine").consented == ""


def test_consent_dates_from_creating_the_script(lab: Lab) -> None:
    lab.recording.add_script("mine", "Test Speaker", "Věta.")
    day = lab.datasets.get("mine").consented
    assert day

    (lab.datasets.folder("mine") / "consent.json").unlink()

    assert lab.datasets.get("mine").consented == day


def test_the_text_of_a_take_can_be_corrected(lab: Lab) -> None:
    lab.recording.add_script("mine", "Test Speaker", "Prvni veta. Druhá věta.")
    lab.datasets.add_clip("mine", 0, tone(2, 8000))
    take = lab.datasets.take("mine", 0)
    lab.datasets.note_take("mine", 0, take.read_bytes(), "check the words, the recogniser heard: x")

    lab.recording.edit_sentence("mine", 0, " První |  věta. ")

    script = lab.datasets.get("mine").script
    assert script.sentences == ["První věta.", "Druhá věta."]
    assert not any("check the words" in problem for problem in (script.flagged or {}).get("0", []))
    metadata = lab.datasets.folder("mine") / "metadata.csv"
    assert metadata.read_text(encoding="utf-8") == "s0000|První věta.\n"
    for index, text in ((0, " "), (2, "Věta.")):
        with pytest.raises(LibraryError):
            lab.recording.edit_sentence("mine", index, text)


def test_a_removed_sentence_is_not_trained_on_and_can_come_back_or_go_for_good(
    lab: Lab, tmp_path: Path
) -> None:
    lab.recording.add_script("mine", "Test Speaker", "První věta. Druhá věta.")
    for index in range(2):
        lab.datasets.add_clip("mine", index, tone(2, 8000))

    lab.datasets.remove_sentence("mine", 0)

    assert lab.datasets.get("mine").recorded == [1]
    lab.datasets.write_training_data("mine", tmp_path / "data")
    assert [path.name for path in (tmp_path / "data" / "wavs").iterdir()] == ["s0001.wav"]
    assert (tmp_path / "data" / "metadata.csv").read_text(encoding="utf-8") == "s0001|Druhá věta.\n"
    with pytest.raises(LibraryError, match="no such sentence"):
        lab.datasets.add_clip("mine", 0, tone(2, 8000))

    lab.datasets.return_sentence("mine", 0)
    assert lab.datasets.get("mine").recorded == [0, 1]

    lab.datasets.remove_sentence("mine", 0)
    lab.datasets.erase_sentence("mine", 0)
    assert not lab.datasets.take("mine", 0).exists()
    with pytest.raises(LibraryError, match="not among the removed"):
        lab.datasets.return_sentence("mine", 0)


def test_a_script_can_start_empty(lab: Lab) -> None:
    lab.recording.add_script("mine", "Test Speaker", "")
    lab.recording.extend_script("mine", "Věta.")

    assert lab.datasets.get("mine").script.sentences == ["Věta."]


def test_a_quote_left_open_in_a_sentence_does_not_swallow_the_next_ones(lab: Lab) -> None:
    lab.datasets.add("mine", "Test Speaker", ['"Dobrý den.', "Jak se máte?"])
    for index in range(2):
        lab.datasets.add_clip("mine", index, tone(2, 8000))

    with (lab.datasets.folder("mine") / "metadata.csv").open(encoding="utf-8", newline="") as file:
        rows = list(csv.reader(file, delimiter="|"))

    assert rows == [["s0000", '"Dobrý den.'], ["s0001", "Jak se máte?"]]


def test_a_take_whose_words_are_refused_leaves_the_earlier_one_alone(bare_lab: Lab) -> None:
    bare_lab.datasets.add("mine", "Test Speaker", ["Věta."])
    first, second = tone(1, 8000), tone(2, 8000)
    bare_lab.datasets.add_clip("mine", 0, first)

    for _ in range(2):
        with pytest.raises(LibraryError):
            bare_lab.recording.replace_take("mine", 0, "Stojí 250 korun.", second)

    assert bare_lab.datasets.take("mine", 0).read_bytes() == first
    assert bare_lab.datasets.get("mine").previous == []
