import os
import subprocess
import sys
import threading
from pathlib import Path

import pytest

from voice_lab.adapters.trainer import PiperTrainer
from voice_lab.domain.training import TrainingOptions, held_back, save_every

from .conftest import ScriptedTrainer, wait_until


def test_stop_waits_for_a_trainer_that_outlives_its_script(
    tmp_path: Path, scripted_trainer: ScriptedTrainer
) -> None:
    trainer = scripted_trainer(
        f"#!/bin/sh\n'{sys.executable}' -c 'import signal,sys,time\n"
        'signal.signal(signal.SIGTERM, lambda *a: (time.sleep(1), open(sys.argv[1], "w"), sys.exit()))\n'
        f"print(1, flush=True)\ntime.sleep(60)' '{tmp_path / 'saved'}'\n:\n"
    )

    trainer.start("mine", tmp_path)
    wait_until(lambda: bool(trainer.log_tail()), "the trainer spoke")
    trainer.stop(patience_seconds=20)

    assert (tmp_path / "saved").exists()
    assert not trainer.running


def test_training_reports_the_epoch_and_a_crash(tmp_path: Path, scripted_trainer: ScriptedTrainer) -> None:
    trainer = scripted_trainer("#!/bin/sh\nprintf 'Epoch 1/9: 50%%\\rEpoch 2/9: 10%%'\nexit 3\n")

    trainer.start("mine", tmp_path)
    wait_until(lambda: not trainer.running, "the training ended")

    assert (trainer.epoch(), trainer.failed) == (2, True)
    restarted = PiperTrainer(tmp_path)
    wait_until(lambda: restarted.crashed("mine"), "the crash was noted")


def test_a_small_script_is_not_saved_after_every_step() -> None:
    options = TrainingOptions()

    assert save_every(options, clips=13, epochs=1000) == 10
    assert save_every(options, clips=100, epochs=1000) == 2
    assert save_every(options, clips=2000, epochs=1000) == 1
    assert save_every(options, clips=13, epochs=15) == 5
    assert save_every(TrainingOptions(save_every=1), clips=13, epochs=1000) == 1
    assert (held_back(13), held_back(200)) == (2, 5)


@pytest.mark.parametrize(("code", "told"), [(0, True), (3, False)])
def test_only_a_completed_training_says_it_finished(
    tmp_path: Path, scripted_trainer: ScriptedTrainer, code: int, *, told: bool
) -> None:
    trainer = scripted_trainer(f"#!/bin/sh\nexit {code}\n")
    finished = threading.Event()

    trainer.start("mine", tmp_path, finished=finished.set)

    assert finished.wait(5 if told else 0.5) is told


START_AND_DIE = """
import os, sys
from pathlib import Path
from voice_lab.adapters.trainer import PiperTrainer
PiperTrainer(Path(sys.argv[1])).start("mine", Path(sys.argv[1]))
os._exit(1)
"""


def group_lives(group: int) -> bool:
    try:
        os.killpg(group, 0)
    except (ProcessLookupError, PermissionError):
        return False
    return True


@pytest.mark.parametrize("remembers_owner", [True, False])
def test_a_training_whose_app_was_killed_is_stopped_at_the_next_start(
    tmp_path: Path, scripted_trainer: ScriptedTrainer, *, remembers_owner: bool
) -> None:
    trainer = scripted_trainer("#!/bin/sh\nsleep 60\n:\n")
    subprocess.run([sys.executable, "-c", START_AND_DIE, str(tmp_path)], check=False)  # noqa: S603
    mark = tmp_path / "models/piper-training/runs/trainer.pid"
    group, owner = map(int, mark.read_text().split())
    assert group_lives(group)
    mark.write_text(f"{group} {owner}" if remembers_owner else str(group))

    trainer.stop_left_over(patience_seconds=10)

    assert not group_lives(group)
    assert not mark.exists()


def test_the_training_of_an_app_still_running_is_left_alone(
    tmp_path: Path, scripted_trainer: ScriptedTrainer
) -> None:
    trainer = scripted_trainer("#!/bin/sh\nsleep 60\n:\n")
    trainer.start("mine", tmp_path)

    PiperTrainer(tmp_path).stop_left_over()

    assert trainer.running
    assert (tmp_path / "models/piper-training/runs/trainer.pid").is_file()
    trainer.stop()


def test_a_training_adopted_by_another_process_than_init_is_stopped(
    tmp_path: Path, scripted_trainer: ScriptedTrainer
) -> None:
    trainer = scripted_trainer("#!/bin/sh\nsleep 60\n:\n")
    trainer.start("mine", tmp_path)
    mark = tmp_path / "models/piper-training/runs/trainer.pid"
    group, _ = mark.read_text().split()
    another_app = os.getppid()
    mark.write_text(f"{group} {another_app}")

    PiperTrainer(tmp_path).stop_left_over(patience_seconds=10)

    assert not trainer.running


def test_a_finished_run_is_never_mistaken_for_a_later_program(
    tmp_path: Path, scripted_trainer: ScriptedTrainer, monkeypatch: pytest.MonkeyPatch
) -> None:
    trainer = scripted_trainer("#!/bin/sh\nexit 0\n")
    trainer.start("mine", tmp_path)
    wait_until(lambda: not trainer.running, "the training ended")
    monkeypatch.setattr(os, "killpg", lambda *_: None)

    assert not trainer.running
