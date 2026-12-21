import io
import json
import threading
import time
import zipfile
from collections.abc import Sequence
from dataclasses import replace
from pathlib import Path

import pytest

from voice_lab.adapters.trainer import PiperTrainer
from voice_lab.application.lab import Lab
from voice_lab.composition import build_lab
from voice_lab.domain.errors import LibraryError, TrainerError
from voice_lab.domain.language import CZECH, ENGLISH, Language
from voice_lab.domain.release import voice_folder
from voice_lab.domain.rounds import Round
from voice_lab.domain.training import Point, TrainingOptions

from .conftest import Offline, ScriptedTrainer, finished, new_round, plain_setup
from .wavs import tone, wav


def write_voice(folder: Path, language: Language = CZECH) -> Path:
    voice = folder / voice_folder("mine", language)
    voice.mkdir()
    (voice / "model.onnx").write_text("weights")
    (voice / "voice.json").write_text('{"format": 1}')
    return voice


def test_deleting_a_voice_leaves_nothing(lab: Lab, tmp_path: Path) -> None:
    lab.recording.add_script("mine", "Test Speaker", "Věta. " * 10)
    for index in range(10):
        lab.datasets.add_clip("mine", index, tone(1, 8000))
    installed = tmp_path / "studio" / "vits-piper-cs_CZ-mine-medium"
    installed.mkdir(parents=True)
    (installed / ".voice-lab").touch()

    lab.training.delete_dataset("mine")

    assert not lab.datasets.listed()
    assert not installed.exists()
    assert not lab.datasets.folder("mine").exists()


def test_a_snapshot_is_released_with_its_rights_version_and_package(lab: Lab) -> None:
    lab.recording.add_script("mine", "Test Speaker", "Věta.")
    lab.recording.set_pronunciations("mine", {" ChatGPT ": "čet džípítí", "": "x"})
    rounds = []
    for _ in range(2):
        round_id = new_round(lab, "training", voice="mine")
        write_voice(lab.rounds.folder(round_id))
        rounds.append(round_id)

    name, content = lab.releases.package(rounds[0])
    assert name == "mine-1.voice"
    with zipfile.ZipFile(io.BytesIO(content)) as archive:
        manifest = json.loads(archive.read("voice.json"))
        assert sorted(archive.namelist()) == ["model.onnx", "voice.json"]
    assert manifest["rights"]["speaker"] == "Test Speaker"
    assert manifest["pronunciations"] == {"ChatGPT": "čet džípítí"}
    assert lab.releases.package(rounds[1])[0] == "mine-2.voice"
    assert lab.releases.package(rounds[0])[0] == "mine-1.voice"

    lab.training.compare(rounds[1], rounds[0])
    assert (lab.rounds.get(rounds[1]).wins, lab.rounds.get(rounds[0]).comparisons) == (1, 1)
    with pytest.raises(LibraryError):
        lab.training.compare(rounds[0], rounds[0])


def test_old_snapshots_are_deleted_and_the_rest_stay(lab: Lab) -> None:
    lab.recording.add_script("mine", "Test Speaker", "Věta.")
    old, kept = (new_round(lab, "training", voice="mine") for _ in range(2))
    busy = new_round(lab, "training", "running", voice="mine")
    clone = new_round(lab, "clone", voice="mine")

    for refused in (busy, clone, "abc"):
        with pytest.raises(LibraryError):
            lab.training.delete_snapshots([old, refused])
    assert lab.rounds.folder(old).exists()

    lab.training.delete_snapshots([old, old])

    assert {item.id for item in lab.rounds.listed()} == {kept, busy, clone}
    assert not lab.rounds.folder(old).exists()


def test_a_new_snapshot_never_repeats_the_number_of_one_that_is_left(
    lab: Lab, monkeypatch: pytest.MonkeyPatch, tmp_path: Path
) -> None:
    lab.recording.add_script("mine", "Test Speaker", "Věta.")
    monkeypatch.setattr(lab.trainer, "checkpoint", lambda _: tmp_path)
    monkeypatch.setattr(lab.trainer, "saved", lambda _: None)
    for number in (1, 2):
        lab.rounds.add(Round(kind="training", status="done", voice="mine", number=number))
    first = next(item for item in lab.rounds.listed() if item.number == 1)
    lab.training.delete_snapshots([first.id])

    made = lab.training.snapshot("mine")

    assert lab.rounds.get(made).text.startswith("Snapshot 3")


def test_only_the_snapshot_installed_last_is_in_use(lab: Lab) -> None:
    lab.recording.add_script("mine", "Test Speaker", "Věta.")
    rounds = [new_round(lab, "training", voice="mine") for _ in range(2)]
    for round_id in rounds:
        write_voice(lab.rounds.folder(round_id))
        lab.training.use_in_studio(round_id)

    assert [lab.rounds.get(item).installed for item in rounds] == ["", "cs_CZ-mine-medium"]


def test_a_score_that_cannot_be_worked_out_never_fails_the_snapshot(bare_lab: Lab) -> None:
    bare_lab.training.recognizer = lambda audio, _: ["333" for _ in audio]
    round_id = new_round(bare_lab, "training", "queued")

    bare_lab.training._score(round_id, ["Tři."], CZECH, lambda *_: None)  # noqa: SLF001

    assert bare_lab.rounds.get(round_id).score is None


@pytest.mark.parametrize("name", ["", "..", "/elsewhere", "a/../.."])
def test_deleting_an_odd_name_removes_nothing(bare_lab: Lab, tmp_path: Path, name: str) -> None:
    runs = tmp_path / "models/piper-training/runs/someone"
    runs.mkdir(parents=True)

    with pytest.raises(LibraryError):
        bare_lab.training.delete_dataset(name)
    with pytest.raises(TrainerError):
        bare_lab.trainer.forget(name)
    with pytest.raises(TrainerError):
        bare_lab.trainer.forget_data(name)

    assert runs.is_dir()


def test_a_voice_is_not_deleted_while_a_job_is_making_files_for_it(bare_lab: Lab) -> None:
    bare_lab.datasets.add("jana", "Jana", ["Ahoj."])
    round_id = new_round(bare_lab, "training", "running", voice="jana")

    with pytest.raises(LibraryError, match="wait until"):
        bare_lab.training.delete_dataset("jana")
    bare_lab.rounds.change(round_id, lambda item: setattr(item, "status", "done"))
    bare_lab.training.delete_dataset("jana")

    assert bare_lab.datasets.listed() == []
    assert bare_lab.rounds.listed() == []
    bare_lab.training.jobs.mark(round_id, "failed", "late")


def ready_to_train(lab: Lab, clips: int) -> None:
    lab.datasets.add("mine", "Test Speaker", ["Věta."] * 10)
    for index in range(clips):
        lab.datasets.add_clip("mine", index, tone(1, 8000))


class FakeTrainer(PiperTrainer):
    ready = False
    language = CZECH

    def checkpoint(self, name: str) -> Path | None:
        return Path(f"{name}.ckpt") if self.ready else None

    def saved(self, name: str) -> Point | None:
        return Point(1, 3, 0.5) if self.ready and name else None

    def speak(self, voice: Path, folder: Path, sentences: Sequence[str]) -> None:
        assert voice.is_dir()
        for index in range(len(sentences)):
            (folder / f"{index}.wav").write_bytes(wav(1))

    def snapshot(self, name: str, folder: Path, sentences: Sequence[str]) -> Path:
        assert name == "mine"
        voice = write_voice(folder, self.language)
        self.speak(voice, folder, sentences)
        return voice


def test_snapshots_are_queued_numbered_and_put_into_the_studio(tmp_path: Path) -> None:
    trainer, studio = FakeTrainer(tmp_path), tmp_path / "studio"
    (studio / "vits-piper-cs_CZ-jirka-medium").mkdir(parents=True)
    lab = build_lab(replace(plain_setup(tmp_path), trainer=trainer))
    lab.recording.add_script("mine", "Test Speaker", "Věta.")
    trainer.name = "mine"
    with pytest.raises(TrainerError, match="no checkpoint yet"):
        lab.training.snapshot()

    trainer.ready = True
    first, second = lab.training.snapshot(), lab.training.snapshot()

    assert finished(lab, first).status == finished(lab, second).status == "done"
    titles = [item.text for item in reversed(lab.rounds.listed())]
    assert titles == ["Stock voice, for comparison", "Snapshot 1, epoch 3", "Snapshot 2, epoch 3"]

    assert lab.training.use_in_studio(second) == "cs_CZ-mine-medium"
    assert (studio / "vits-piper-cs_CZ-mine-medium" / ".voice-lab").is_file()

    trainer.name = None
    third = lab.training.snapshot("mine")
    assert finished(lab, third).text == "Snapshot 3, epoch 3"
    assert lab.rounds.get(second).installed == "cs_CZ-mine-medium"
    lab.close()


def test_an_english_voice_is_read_named_and_installed_as_english(tmp_path: Path) -> None:
    trainer, studio = FakeTrainer(tmp_path), tmp_path / "studio"
    trainer.ready, trainer.language = True, ENGLISH
    for stock in ("cs_CZ-jirka", "en_US-ljspeech"):
        (studio / f"vits-piper-{stock}-medium").mkdir(parents=True)
    lab = build_lab(replace(plain_setup(tmp_path), trainer=trainer, normalizer=Offline()))
    heard_in: list[str] = []

    def hears(audio: Sequence[Path], language: str) -> list[str]:
        heard_in.append(language)
        return ["words"] * len(audio)

    lab.training.recognizer = hears
    lab.recording.add_script("mine", "Test Speaker", "I have 3 cats.", ENGLISH)

    made = finished(lab, lab.training.snapshot("mine"))

    assert made.status == "done"
    assert tuple(sample.text for sample in made.samples) == ENGLISH.test_sentences
    assert [item.baseline for item in lab.rounds.listed()] == [False, True]
    assert heard_in == ["en", "en"]
    assert lab.training.use_in_studio(made.id) == "en_US-mine-medium"
    manifest = json.loads((studio / "vits-piper-en_US-mine-medium" / "voice.json").read_text())
    assert "ljspeech" in manifest["provenance"]["base"]

    lab.training.delete_dataset("mine")

    assert sorted(voice.name for voice in studio.iterdir()) == [
        "vits-piper-cs_CZ-jirka-medium",
        "vits-piper-en_US-ljspeech-medium",
    ]
    lab.close()


def test_a_voice_never_starts_from_one_of_another_language(tmp_path: Path) -> None:
    trainer = FakeTrainer(tmp_path)
    trainer.ready = True
    lab = build_lab(replace(plain_setup(tmp_path), trainer=trainer))
    ready_to_train(lab, 10)
    lab.datasets.add("other", "Test Speaker", ["Hello."], ENGLISH)
    trainer.checkpoint = lambda name: tmp_path if name == "other" else None  # type: ignore[method-assign]

    with pytest.raises(LibraryError, match="speaks the same language"):
        lab.training.train("mine", 100, TrainingOptions(base="other"))
    lab.close()


def test_training_says_what_to_run_when_the_base_of_a_language_is_missing(
    scripted_trainer: ScriptedTrainer,
) -> None:
    trainer = scripted_trainer("#!/bin/bash\n")

    assert trainer.missing(CZECH) == ""
    with pytest.raises(TrainerError, match=r"setup-piper-training\.sh en"):
        trainer.check_ready(ENGLISH)


def test_the_script_that_trains_is_told_the_language(
    scripted_trainer: ScriptedTrainer, tmp_path: Path
) -> None:
    trainer = scripted_trainer('#!/bin/bash\necho "$VOICE_LANGUAGE"\n')
    done = threading.Event()

    trainer.start("mine", tmp_path, 10, TrainingOptions(language="en"), done.set)

    assert done.wait(10)
    assert trainer.log_tail() == "en\n"


def test_the_stock_voice_is_queued_again_after_it_failed(tmp_path: Path) -> None:
    trainer, studio = FakeTrainer(tmp_path), tmp_path / "studio"
    (studio / "vits-piper-cs_CZ-jirka-medium").mkdir(parents=True)
    lab = build_lab(replace(plain_setup(tmp_path), trainer=trainer))
    lab.recording.add_script("mine", "Test Speaker", "Věta.")
    trainer.ready = True
    lab.rounds.add(Round(kind="training", status="failed", voice="mine", baseline=True))

    finished(lab, lab.training.snapshot("mine"))

    assert [r.status for r in lab.rounds.listed() if r.baseline].count("done") == 1
    lab.close()


@pytest.mark.parametrize(
    ("clips", "epochs", "reason"),
    [
        (9, 1000, r"record at least 10 sentences first \(9 so far\)"),
        (10, 9, "choose between 10 and 4000 epochs"),
        (10, 4001, "choose between 10 and 4000 epochs"),
    ],
)
def test_training_that_cannot_start_is_refused(bare_lab: Lab, clips: int, epochs: int, reason: str) -> None:
    ready_to_train(bare_lab, clips)

    with pytest.raises(LibraryError, match=reason):
        bare_lab.training.train("mine", epochs)

    assert not bare_lab.trainer.data_folder("mine").exists()


def test_only_one_voice_trains_at_a_time(bare_lab: Lab, monkeypatch: pytest.MonkeyPatch) -> None:
    ready_to_train(bare_lab, 10)
    monkeypatch.setattr(PiperTrainer, "running", property(lambda _: True))
    monkeypatch.setattr(bare_lab.trainer, "name", "other", raising=False)

    with pytest.raises(TrainerError, match=r"other is still training\. Stop it first"):
        bare_lab.training.train("mine")


@pytest.mark.parametrize(
    "unfit",
    [
        Round(kind="training", status="done", voice="mine", baseline=True),
        Round(kind="training", status="running", voice="mine", baseline=False),
        Round(kind="clone", status="done", voice="mine"),
    ],
    ids=["baseline", "unfinished", "clone"],
)
def test_only_a_finished_training_snapshot_is_released(bare_lab: Lab, unfit: Round) -> None:
    round_id = bare_lab.rounds.add(unfit)

    with pytest.raises(LibraryError, match="only a finished training snapshot"):
        bare_lab.releases.release(round_id)


def test_starting_a_finished_voice_again_trains_further_instead_of_stopping_at_once(
    scripted_trainer: ScriptedTrainer, tmp_path: Path
) -> None:
    trainer = scripted_trainer(
        """#!/bin/bash
run="$(dirname "$0")/../models/piper-training/runs/$2"
echo "fresh=$FRESH" >> "$run/starts"
version="$run/lightning_logs/version_$(wc -l < "$run/starts" | tr -d ' ')"
mkdir -p "$version/checkpoints"
printf 'epoch,val_mel\\n4,0.9\\n%s,0.5\\n' "$((EPOCHS - 1))" > "$version/metrics.csv"
date +%s%N > "$version/checkpoints/last.ckpt"
"""
    )
    data = tmp_path / "data"
    (data / "wavs").mkdir(parents=True)
    starts = tmp_path / "models/piper-training/runs/mine/starts"

    for count in (1, 2, 3):
        assert trainer.complete("mine") is (count > 1)
        done = threading.Event()
        trainer.start("mine", data, 10, finished=done.set)
        assert done.wait(10)
        while trainer.running:
            time.sleep(0.01)
        assert len(starts.read_text().splitlines()) == count

    assert starts.read_text().split() == ["fresh=", "fresh=1", "fresh=1"]
    assert [point.stage for point in trainer.history("mine")] == [1, 1, 2, 2, 3, 3]


def test_a_snapshot_says_how_far_its_checkpoint_had_come(
    scripted_trainer: ScriptedTrainer, tmp_path: Path
) -> None:
    trainer = scripted_trainer("#!/bin/bash\nsleep 30\n")
    run = tmp_path / "models/piper-training/runs/mine"
    version = run / "lightning_logs/version_1"
    (version / "checkpoints").mkdir(parents=True)
    (version / "checkpoints/last.ckpt").write_text("weights")
    (version / "metrics.csv").write_text("epoch,val_mel\n9,0.5\n", encoding="utf-8")
    (run / "epochs.txt").write_text("10")
    data = tmp_path / "data"
    (data / "wavs").mkdir(parents=True)

    assert trainer.complete("mine")
    trainer.start("mine", data, 10)
    try:
        saved = trainer.saved("mine")
        assert saved is not None
        assert (saved.stage, saved.epoch) == (1, 9)
        with pytest.raises(TrainerError, match="stop training first"):
            trainer.forget_data("mine")
    finally:
        trainer.stop()
    assert not trainer.complete("mine")


def test_erasing_a_recording_also_erases_the_copy_training_made(bare_lab: Lab) -> None:
    ready_to_train(bare_lab, 1)
    copy = bare_lab.trainer.data_folder("mine")
    bare_lab.datasets.write_training_data("mine", copy)
    bare_lab.datasets.remove_sentence("mine", 0)

    bare_lab.training.erase_sentence("mine", 0)

    assert not copy.exists()
