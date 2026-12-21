import json
import shutil
import threading
import time
import urllib.error
import urllib.request
import wave
from collections.abc import Callable, Iterator
from dataclasses import replace
from pathlib import Path

import pytest

from voice_lab.adapters.storage.imports import ImportFiles
from voice_lab.adapters.web import Server
from voice_lab.application.lab import Lab
from voice_lab.application.wav import wav_seconds
from voice_lab.composition import build_lab
from voice_lab.domain.errors import LibraryError
from voice_lab.domain.matching import closest
from voice_lab.domain.segmenting import Import, Word, cut

from .conftest import plain_setup, wait_until
from .wavs import tone


def words(*spans: tuple[float, float, str]) -> list[Word]:
    return [Word(*span) for span in spans]


def test_sentences_are_cut_at_their_end_and_at_pauses() -> None:
    heard = words(
        (0.5, 1.0, " Dobrý"), (1.1, 2.0, " den."), (2.3, 3.0, " Jak"), (3.0, 3.8, " se"), (5.0, 6.4, " máte?")
    )

    pieces = cut(heard, 10)

    assert [p.text for p in pieces] == ["Dobrý den.", "Jak se", "máte?"]
    assert pieces[0].start == 0.4
    assert pieces[0].end <= pieces[1].start


def test_a_long_stretch_is_split_at_its_widest_pause() -> None:
    heard = words(*[(i, i + 0.7 if i == 9 else i + 0.99, f"w{i}") for i in range(20)])

    pieces = cut(heard, 30)

    assert [p.text.split()[-1] for p in pieces] == ["w9", "w19"]
    assert all(p.end - p.start <= 15 for p in pieces)


def test_a_long_stretch_without_any_pause_is_left_out() -> None:
    assert cut(words(*[(i, i + 1, "a") for i in range(20)]), 30) == []


class Copy:
    def decode(self, source: Path, destination: Path) -> None:
        shutil.copyfile(source, destination)

    def resample(self, source: Path, destination: Path, sample_rate: int) -> None:
        assert sample_rate == 22050
        shutil.copyfile(source, destination)


class Hears:
    def words(self, wav: Path, language: str, progress: Callable[[float], None]) -> list[Word]:
        assert language == "cs"
        progress(1.0)
        with wave.open(str(wav)) as reader:
            seconds = round(reader.getnframes() / reader.getframerate())
        return {
            2: words((0.2, 1.8, "Dobrý den všem,")),
            3: words((0.2, 1.2, "kteří dnes"), (2.0, 2.8, "přišli.")),
            4: [],
            6: words(
                (0.2, 1.8, " První věta."),
                (2.5, 4.0, " Druhá věta."),
                (4.5, 5.6, " Tohle je příliš mnoho slov na jedinou vteřinu."),
            ),
        }[seconds]


@pytest.fixture
def listening(tmp_path: Path) -> Iterator[Lab]:
    lab = build_lab(replace(plain_setup(tmp_path), listener=Hears(), converter=Copy))
    lab.datasets.add("mine", "Test Speaker", ["Začátek."])
    yield lab
    lab.close()


def upload(lab: Lab, name: str = "mine", seconds: int = 6, file: str = "talk.wav") -> Import:
    source = lab.transcribing.begin(name, file)
    source.write_bytes(tone(seconds, 8000))
    lab.transcribing.cut_up(name, source)

    def cut_up() -> bool:
        found = lab.transcribing.found(name)
        assert found is not None
        return all(track.status != "cutting" for track in found.tracks) and not source.exists()

    wait_until(cut_up, "the recording was cut")
    return seen(lab, name)


def seen(lab: Lab, name: str = "mine") -> Import:
    found = lab.transcribing.found(name)
    assert found is not None
    return found


def test_kept_sentences_become_takes(listening: Lab) -> None:
    found = upload(listening)
    assert [p.state for p in found.pieces] == ["todo", "todo", "rejected"]
    assert found.pieces[2].reason

    listening.transcribing.keep("mine", 0, "První opravená věta.")
    listening.transcribing.discard("mine", 1)

    script = listening.datasets.get("mine")
    assert script.script.sentences == ["Začátek.", "První opravená věta."]
    assert script.recorded == [1]
    kept = seen(listening)
    assert kept.pieces[0].sentence == 1
    with pytest.raises(LibraryError, match="cannot be changed"):
        listening.transcribing.keep("mine", 0, "Znovu.")


def test_several_recordings_are_reviewed_together(listening: Lab) -> None:
    upload(listening, file="one.wav")
    listening.transcribing.keep("mine", 0, "První věta.")

    found = upload(listening, seconds=2, file="two.wav")

    assert [track.file for track in found.tracks] == ["one.wav", "two.wav"]
    assert [p.state for p in found.pieces] == ["kept", "todo", "rejected", "todo"]
    assert found.pieces[3].track == found.tracks[1].id
    assert listening.transcribing.audio("mine", "p0003.wav").is_file()

    listening.transcribing.remove("mine")

    assert listening.transcribing.found("mine") is None


def test_a_kept_piece_leaves_no_copy_behind(listening: Lab) -> None:
    upload(listening)

    listening.transcribing.keep("mine", 0, "První věta.")

    found = seen(listening)
    assert (found.pieces[0].state, found.pieces[0].text) == ("kept", "")
    assert not listening.transcribing.audio("mine", "p0000.wav").is_file()
    assert listening.transcribing.audio("mine", "p0001.wav").is_file()


def test_a_recording_becomes_the_take_of_the_sentence_it_matches(listening: Lab) -> None:
    listening.datasets.add_sentences("mine", ["Druhá věta."])

    found = upload(listening)
    assert [p.sentence for p in found.pieces[:2]] == [None, 1]
    listening.transcribing.keep("mine", 1, "Druhá, opravená věta.", 1)
    listening.transcribing.keep("mine", 2, "Začátek.", 0)

    script = listening.datasets.get("mine")
    assert script.script.sentences == ["Začátek.", "Druhá, opravená věta."]
    assert script.recorded == [0, 1]
    with pytest.raises(LibraryError, match="no such sentence"):
        listening.transcribing.keep("mine", 0, "Věta.", 7)


def test_a_passage_in_several_recordings_is_joined_and_separated(listening: Lab) -> None:
    listening.datasets.add_sentences("mine", ["Dobrý den všem, kteří dnes přišli."])
    upload(listening, seconds=2)
    before = upload(listening, seconds=3)
    assert len(before.pieces) > 2

    listening.transcribing.join("mine", 0)
    listening.transcribing.join("mine", 0)

    found = seen(listening)
    assert found.text(0) == "Dobrý den všem, kteří dnes přišli."
    assert found.pieces[0].sentence == 1
    sound = listening.transcribing.sound("mine", found, 0)
    assert wav_seconds(sound) == pytest.approx(found.seconds(0), abs=0.01)
    with pytest.raises(LibraryError, match="no later piece"):
        listening.transcribing.join("mine", 0)

    listening.transcribing.separate("mine", 0)
    assert listening.transcribing.found("mine") == before

    listening.transcribing.join("mine", 0)
    listening.transcribing.join("mine", 0)
    listening.transcribing.keep("mine", 0, "Dobrý den všem, kteří dnes přišli.", 1)
    assert listening.datasets.get("mine").recorded == [1]


def test_a_short_recording_of_one_sentence_stays_whole(listening: Lab) -> None:
    listening.datasets.add_sentences("mine", ["Kteří dnes přišli."])

    found = upload(listening, seconds=3)

    assert [(p.start, p.end, p.sentence) for p in found.pieces] == [(0, 3, 1)]


def test_a_short_recording_nobody_understood_can_still_be_placed(listening: Lab) -> None:
    found = upload(listening, seconds=4)
    assert [(p.state, p.reason) for p in found.pieces] == [("rejected", "no words heard")]

    listening.transcribing.keep("mine", 0, "Začátek.", 0)

    assert listening.datasets.get("mine").recorded == [0]


def test_an_upload_that_breaks_off_leaves_the_others(listening: Lab) -> None:
    upload(listening)
    source = listening.transcribing.begin("mine", "half.mp3")

    listening.transcribing.drop("mine", source)

    found = seen(listening)
    assert [track.file for track in found.tracks] == ["talk.wav"]


def test_a_review_begun_before_several_recordings_were_possible_goes_on(listening: Lab) -> None:
    upload(listening)
    path = listening.transcribing.audio("mine", "import.json")
    pieces = [{"start": 0.0, "end": 2.0, "text": "Věta.", "state": "todo", "reason": ""}]
    old = {"file": "talk.wav", "status": "review", "message": "1 sentences to check", "pieces": pieces}
    path.write_text(json.dumps(old), encoding="utf-8")

    found = seen(listening)
    assert (found.tracks[0].status, found.text(0)) == ("done", "Věta.")

    listening.transcribing.keep("mine", 0, "Začátek.", 0)

    assert listening.transcribing.found("mine") is None


def test_everything_ready_is_kept_at_once_with_the_corrected_text(listening: Lab) -> None:
    listening.datasets.add_sentences("mine", ["Druhá věta."])
    upload(listening)
    listening.transcribing.edit("mine", 0, "První, opravená věta.", None)

    assert listening.transcribing.keep_all("mine") == (2, 1)

    script = listening.datasets.get("mine")
    assert script.script.sentences == ["Začátek.", "Druhá věta.", "První, opravená věta."]
    assert script.recorded == [1, 2]

    upload(listening)
    assert listening.transcribing.keep_all("mine") == (1, 3)


def test_a_correction_made_while_everything_is_being_kept_is_used(
    listening: Lab, monkeypatch: pytest.MonkeyPatch
) -> None:
    upload(listening)
    transcribing = listening.transcribing
    keep = transcribing.keep

    def keep_and_correct(name: str, index: int, text: str, sentence: int | None = None) -> list[str]:
        problems = keep(name, index, text, sentence)
        if index == 0:
            transcribing.edit(name, 1, "Opraveno mezitím.", None)
        return problems

    monkeypatch.setattr(transcribing, "keep", keep_and_correct)

    transcribing.keep_all("mine")

    assert "Opraveno mezitím." in listening.datasets.get("mine").script.sentences


def test_a_correction_survives_joining(listening: Lab) -> None:
    upload(listening)
    listening.transcribing.edit("mine", 0, "Opravená věta,", None)

    listening.transcribing.join("mine", 0)

    found = seen(listening)
    assert found.text(0) == "Opravená věta, Druhá věta."


def test_the_closest_sentence_is_found_and_an_unrecorded_one_preferred() -> None:
    sentences = ["Dobrý den.", "Jak se dnes máte?", "Jak se dnes máte?", "Něco jiného."]

    assert closest("jak se dneska máte", sentences, ()) == 1
    assert closest("Jak se dnes máte?", sentences, {1}) == 2
    assert closest("Úplně jiná slova.", sentences, ()) is None
    assert closest("", sentences, ()) is None


def test_deleting_a_script_removes_its_uploaded_recording(listening: Lab) -> None:
    upload(listening)
    folder = listening.transcribing.audio("mine", "p0000.wav").parent

    listening.training.delete_dataset("mine")

    assert not folder.exists()


def test_what_is_saved_after_a_deletion_does_not_bring_the_recording_back(tmp_path: Path) -> None:
    files = ImportFiles(tmp_path, threading.RLock())
    files.create("mine", Import([], []))
    found = files.get("mine")
    assert found is not None
    files.delete("mine")

    assert not files.save("mine", found)
    assert files.names() == []


def test_an_interrupted_recording_leaves_no_files(listening: Lab) -> None:
    source = listening.transcribing.begin("mine", "talk.WAV")
    unpacked = source.with_name("decoded.wav")
    for file in (source, unpacked):
        file.write_bytes(b"sound")

    listening.transcribing.fail_interrupted()

    found = seen(listening)
    assert found.tracks[0].status == "failed"
    assert not source.exists()
    assert not unpacked.exists()


@pytest.mark.parametrize(
    ("name", "file"), [("mine", "talk.exe"), ("nobody", "talk.wav"), ("../x", "talk.wav")]
)
def test_only_audio_for_an_existing_script_is_taken(listening: Lab, name: str, file: str) -> None:
    with pytest.raises(LibraryError):
        listening.transcribing.begin(name, file)


def test_an_upload_over_the_page_is_cut_and_reviewed(listening: Lab) -> None:
    server = Server(0, listening)
    threading.Thread(target=server.serve_forever, daemon=True).start()
    base = f"http://127.0.0.1:{server.server_port}"

    def post(path: str, body: bytes) -> int:
        request = urllib.request.Request(base + path, data=body, headers={"X-Voice-Lab": "1"})  # noqa: S310
        try:
            with urllib.request.urlopen(request, timeout=5) as response:  # noqa: S310
                return int(response.status)
        except urllib.error.HTTPError as error:
            return error.code

    try:
        assert post("/api/imports/upload?dataset=nobody&file=a.wav", b"x") == 400
        assert post("/api/imports/upload?dataset=nobody&file=a.wav", bytes(20_000_000)) == 400
        assert post("/api/imports/upload?dataset=mine&file=a.wav", tone(6, 8000)) == 200
        for _ in range(200):
            with urllib.request.urlopen(f"{base}/api/imports?dataset=mine", timeout=5) as response:  # noqa: S310
                found = json.load(response)["import"]
            if found["pieces"]:
                break
            time.sleep(0.02)
        first = found["pieces"][0]
        assert (first["file"], first["audio"], first["following"]) == ("a.wav", "p0000.wav", True)
        assert (
            post("/api/imports/keep", json.dumps({"dataset": "mine", "piece": 0, "text": "Věta."}).encode())
            == 200
        )
        assert post("/api/imports/join", b'{"dataset": "mine", "piece": 1}') == 200
        assert post("/api/imports/separate", b'{"dataset": "mine", "piece": 1}') == 200
        assert post("/api/imports/keep", b'{"dataset": "mine", "piece": 1, "sentence": 0}') == 400
        text = b'{"dataset": "mine", "piece": 1, "text": "x", "sentence": 0}'
        assert post("/api/imports/edit", text) == 200
        assert post("/api/imports/keep", text) == 200
        assert post("/api/imports/keep-all", b'{"dataset": "mine"}') == 200
    finally:
        server.shutdown()
        server.server_close()
