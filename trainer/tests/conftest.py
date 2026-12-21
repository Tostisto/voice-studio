import threading
import time
from collections.abc import Callable, Iterator
from dataclasses import replace
from pathlib import Path

import pytest

from voice_lab.adapters.trainer import PiperTrainer
from voice_lab.adapters.web import Server
from voice_lab.application.lab import Lab
from voice_lab.composition import Setup, build_lab
from voice_lab.domain.errors import NormalizerUnavailableError
from voice_lab.domain.rounds import Kind, Round, Sample, Status

ScriptedTrainer = Callable[[str], PiperTrainer]


class Plain:
    def normalize(self, text: str) -> str:
        return text


class Offline:
    def normalize(self, text: str) -> str:
        raise NormalizerUnavailableError(text)


def plain_setup(root: Path) -> Setup:
    return Setup(root / "lab", PiperTrainer(root), Plain(), root / "studio")


def new_round(lab: Lab, kind: Kind, status: Status = "done", voice: str = "", samples: int = 0) -> str:
    takes = [Sample(f"{i}.wav") for i in range(samples)]
    return lab.rounds.add(Round(kind=kind, status=status, voice=voice, samples=takes))


def wait_until(reached: Callable[[], bool], what: str) -> None:
    for _ in range(500):
        if reached():
            return
        time.sleep(0.02)
    pytest.fail(f"waited too long until {what}")


def finished(lab: Lab, round_id: str) -> Round:
    wait_until(lambda: not lab.rounds.get(round_id).unfinished, "the round finished")
    return lab.rounds.get(round_id)


@pytest.fixture
def lab(tmp_path: Path) -> Iterator[Lab]:
    made = build_lab(plain_setup(tmp_path))
    yield made
    made.close()


@pytest.fixture
def bare_lab(tmp_path: Path) -> Iterator[Lab]:
    made = build_lab(replace(plain_setup(tmp_path), normalizer=Offline()))
    yield made
    made.close()


@pytest.fixture
def served(lab: Lab) -> Iterator[str]:
    server = Server(0, lab)
    threading.Thread(target=server.serve_forever, daemon=True).start()
    yield f"127.0.0.1:{server.server_port}"
    server.shutdown()
    server.server_close()


@pytest.fixture
def scripted_trainer(tmp_path: Path) -> ScriptedTrainer:
    def make(script: str) -> PiperTrainer:
        home = tmp_path / "models" / "piper-training"
        for needed in (home / "venv/bin/python", home / "base/jirka-medium/weights.ckpt"):
            needed.parent.mkdir(parents=True)
            needed.touch()
        train = tmp_path / "training" / "train.sh"
        train.parent.mkdir()
        train.write_text(script)
        train.chmod(0o755)
        return PiperTrainer(tmp_path)

    return make
