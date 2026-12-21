import importlib.util
import shutil
import subprocess
import sys
from pathlib import Path
from types import ModuleType, SimpleNamespace

import pytest

from voice_lab.adapters import whisper
from voice_lab.domain.errors import LibraryError

ROOT = Path(__file__).parent.parent


def load_worker(name: str) -> ModuleType:
    spec = importlib.util.spec_from_file_location(name, ROOT / "workers" / f"{name}.py")
    assert spec
    assert spec.loader
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


moss_local = load_worker("moss_local_worker")
moss_nano = load_worker("moss_nano_worker")


def fake_torch(*, cuda: bool = False, mps: bool = False, bf16: bool = True) -> SimpleNamespace:
    return SimpleNamespace(
        cuda=SimpleNamespace(is_available=lambda: cuda, is_bf16_supported=lambda: bf16),
        backends=SimpleNamespace(mps=SimpleNamespace(is_available=lambda: mps)),
        float32="float32",
        float16="float16",
        bfloat16="bfloat16",
    )


@pytest.mark.parametrize(
    ("wanted", "torch", "device", "dtype"),
    [
        ("", fake_torch(mps=True), "mps", "bfloat16"),
        ("auto", fake_torch(cuda=True), "cuda", "bfloat16"),
        ("cuda", fake_torch(cuda=True, bf16=False), "cuda", "float16"),
        ("auto", fake_torch(), "cpu", "float32"),
        ("cpu", fake_torch(cuda=True), "cpu", "float32"),
    ],
)
def test_the_large_model_runs_on_the_chosen_device(
    monkeypatch: pytest.MonkeyPatch, wanted: str, torch: SimpleNamespace, device: str, dtype: str
) -> None:
    monkeypatch.setenv("VOICE_DEVICE", wanted)

    chosen = moss_local.choose_device(torch)

    assert (chosen, moss_local.choose_dtype(torch, chosen)) == (device, dtype)


@pytest.mark.parametrize("wanted", ["cuda", "toaster"])
def test_the_large_model_refuses_a_device_that_is_not_there(
    monkeypatch: pytest.MonkeyPatch, wanted: str
) -> None:
    monkeypatch.setenv("VOICE_DEVICE", wanted)

    with pytest.raises(SystemExit, match=f"VOICE_DEVICE is {wanted}. This computer can use auto, mps, cpu"):
        moss_local.choose_device(fake_torch(mps=True))


@pytest.mark.parametrize(
    ("wanted", "gpu", "provider"),
    [
        ("auto", True, "cuda"),
        ("cuda", True, "cuda"),
        ("cuda", False, "cpu"),
        ("cpu", True, "cpu"),
        ("mps", False, "cpu"),
    ],
)
def test_the_small_model_uses_the_gpu_when_its_runtime_can(
    monkeypatch: pytest.MonkeyPatch, wanted: str, provider: str, *, gpu: bool
) -> None:
    monkeypatch.setenv("VOICE_DEVICE", wanted)
    available = ["CUDAExecutionProvider"] * gpu + ["CPUExecutionProvider"]

    assert moss_nano.choose_provider(available) == provider


@pytest.fixture
def whisper_devices(monkeypatch: pytest.MonkeyPatch) -> list[object]:
    used: list[object] = []
    model = SimpleNamespace(WhisperModel=lambda *_, **options: used.append(options["device"]))
    monkeypatch.setitem(sys.modules, "faster_whisper", model)
    monkeypatch.setitem(sys.modules, "ctranslate2", SimpleNamespace(get_cuda_device_count=lambda: 0))
    return used


@pytest.mark.parametrize(
    ("wanted", "cards", "device"),
    [
        ("", 0, "auto"),
        ("auto", 1, "auto"),
        ("mps", 0, "cpu"),
        ("cuda", 1, "cuda"),
        ("gpu", 1, "cuda"),
        ("cpu", 1, "cpu"),
    ],
)
def test_whisper_runs_on_the_chosen_device(
    monkeypatch: pytest.MonkeyPatch, wanted: str, cards: int, device: str
) -> None:
    monkeypatch.setenv("VOICE_DEVICE", wanted)

    assert whisper.choose_device(cards) == device


@pytest.mark.parametrize("wanted", ["cuda", "gpu"])
def test_whisper_uses_the_cpu_and_says_so_when_cuda_is_not_there(
    monkeypatch: pytest.MonkeyPatch,
    caplog: pytest.LogCaptureFixture,
    whisper_devices: list[object],
    wanted: str,
) -> None:
    monkeypatch.setenv("VOICE_DEVICE", wanted)

    whisper.WhisperTranscriber()

    assert whisper_devices == ["cpu"]
    assert f"VOICE_DEVICE is {wanted}" in caplog.text


@pytest.mark.usefixtures("whisper_devices")
def test_an_unknown_device_is_not_reported_as_a_missing_whisper(
    monkeypatch: pytest.MonkeyPatch, caplog: pytest.LogCaptureFixture
) -> None:
    monkeypatch.setenv("VOICE_DEVICE", "toaster")
    recording = Path("a.wav")

    with pytest.raises(LibraryError, match="VOICE_DEVICE is toaster"):
        whisper.InstalledWhisper().words(recording, "cs", lambda _: None)
    assert whisper.whisper_transcripts([recording], "cs") is None

    assert "VOICE_DEVICE is toaster" in caplog.text


@pytest.fixture
def train(tmp_path: Path) -> Path:
    script = tmp_path / "training" / "train.sh"
    script.parent.mkdir()
    for file in ("train.sh", "language.py"):
        shutil.copy(ROOT / "training" / file, script.parent)
    shutil.copytree(ROOT / "src/voice_lab/domain", tmp_path / "src/voice_lab/domain")
    home = tmp_path / "models" / "piper-training"
    python = home / "venv/bin/python"
    base = home / "base/jirka-medium/weights.ckpt"
    for needed in (python, base):
        needed.parent.mkdir(parents=True)
    base.touch()
    python.write_text(
        f'#!/bin/sh\ncase "$2" in */language.py) exec "{sys.executable}" "$@" ;; esac\necho "$@"\n'
    )
    python.chmod(0o755)
    return script


def run_training(script: Path, environment: dict[str, str]) -> subprocess.CompletedProcess[str]:
    return subprocess.run(  # noqa: S603
        [str(script), str(script.parent), "mine"],
        env={"PATH": "/usr/bin:/bin", **environment},
        capture_output=True,
        text=True,
        check=False,
    )


@pytest.mark.parametrize(
    ("environment", "accelerator"),
    [
        ({}, "auto"),
        ({"VOICE_DEVICE": "cuda"}, "cuda"),
        ({"VOICE_DEVICE": "cuda", "DEVICE": "cpu"}, "cpu"),
    ],
)
def test_training_runs_on_the_chosen_device(
    train: Path, environment: dict[str, str], accelerator: str
) -> None:
    assert f"--trainer.accelerator {accelerator} " in run_training(train, environment).stdout


def test_training_uses_the_language_it_is_given(train: Path) -> None:
    base = train.parent.parent / "models/piper-training/base/ljspeech-medium/weights.ckpt"

    czech = run_training(train, {})
    refused = run_training(train, {"VOICE_LANGUAGE": "en"})
    base.parent.mkdir()
    base.touch()
    english = run_training(train, {"VOICE_LANGUAGE": "en"})

    assert "--data.espeak_voice cs " in czech.stdout
    assert "/cs_CZ-mine-medium.onnx.json " in czech.stdout
    assert "setup-piper-training.sh en" in refused.stderr
    assert "--data.espeak_voice en-us " in english.stdout
    assert "/en_US-mine-medium.onnx.json " in english.stdout
    assert str(base) in english.stdout
    assert run_training(train, {"VOICE_LANGUAGE": "xx"}).returncode != 0


def test_training_refuses_an_unknown_device(train: Path) -> None:
    done = run_training(train, {"VOICE_DEVICE": "toaster"})

    assert done.returncode == 2
    assert "VOICE_DEVICE is toaster. It can be auto, mps, cuda or cpu" in done.stderr
