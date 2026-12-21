import io
import json
import zipfile
from pathlib import Path

import pytest

from voice_lab.adapters.studio_folder import StudioModels
from voice_lab.application.lab import Lab
from voice_lab.domain.errors import LibraryError, TrainerError
from voice_lab.domain.training import TrainingOptions
from voice_lab.domain.tuning import DEFAULT_VARIETY, Tuning, respell

from .wavs import tone

STOCK = "cs_CZ-jirka-medium"


@pytest.fixture
def voice(tmp_path: Path) -> Path:
    folder = tmp_path / "studio" / f"vits-piper-{STOCK}"
    (folder / "espeak-ng-data").mkdir(parents=True)
    (folder / "espeak-ng-data" / "cs_dict").write_text("words")
    (folder / f"{STOCK}.onnx").write_bytes(b"weights")
    (folder / "tokens.txt").write_text("_ 0\n")
    (folder / "MODEL_CARD").write_text("* License: CC0\n")
    return folder


def test_a_downloaded_voice_is_configured_and_keeps_its_settings(lab: Lab, voice: Path) -> None:
    assert [(m.id, m.license, m.trained) for m in lab.models.listed()] == [(STOCK, "CC0", False)]

    lab.models.configure(STOCK, Tuning(0.4, 0.5, {" meeting ": " mítink ", "empty": ""}))

    saved = json.loads((voice / "voice.json").read_text(encoding="utf-8"))
    assert saved["defaults"] == {"noiseScale": 0.4, "noiseW": 0.5}
    assert saved["pronunciations"] == {"meeting": "mítink"}
    assert saved["model"]["file"] == f"{STOCK}.onnx"
    assert len(saved["model"]["sha256"]) == 64
    assert lab.models.listed()[0].tuning.variety == 0.4


@pytest.mark.parametrize(
    "odd",
    [
        '{"defaults":{"noiseScale":null}}',
        '{"defaults":{"noiseScale":"high"}}',
        '{"defaults":{"noiseScale":NaN}}',
        '{"defaults":[1]}',
        '{"pronunciations":["a"]}',
        "[]",
    ],
)
def test_odd_settings_of_a_voice_do_not_break_the_list(lab: Lab, voice: Path, odd: str) -> None:
    (voice / "voice.json").write_text(odd, encoding="utf-8")

    tuning = lab.models.listed()[0].tuning

    assert (tuning.variety, tuning.pronunciations) == (DEFAULT_VARIETY, {})


@pytest.mark.usefixtures("voice")
def test_a_voice_of_another_language_keeps_its_language(lab: Lab, tmp_path: Path) -> None:
    english = "en_US-ljspeech-high"
    folder = tmp_path / "studio" / f"vits-piper-{english}"
    (folder / "espeak-ng-data").mkdir(parents=True)
    (folder / f"{english}.onnx").write_bytes(b"weights")
    (folder / "tokens.txt").write_text("_ 0\n")

    lab.models.configure(english, Tuning(0.4, 0.5, {}))

    assert [model.id for model in lab.models.listed()] == [STOCK, english]
    assert json.loads((folder / "voice.json").read_text(encoding="utf-8"))["language"] == "en-US"


@pytest.mark.parametrize("variety", [-0.1, 1.3])
def test_settings_outside_the_sliders_are_refused(lab: Lab, voice: Path, variety: float) -> None:
    with pytest.raises(LibraryError, match="go from 0"):
        lab.models.configure(STOCK, Tuning(variety, 0.5, {}))
    assert not (voice / "voice.json").exists()


@pytest.mark.usefixtures("voice")
def test_the_packages_hold_what_each_place_needs(lab: Lab) -> None:
    name, complete = lab.models.package(STOCK, complete=True)
    small_name, small = lab.models.package(STOCK, complete=False)

    files = set(zipfile.ZipFile(io.BytesIO(complete)).namelist())
    assert name == f"{STOCK}.zip"
    assert {
        f"{STOCK}/{f}" for f in ("speak.py", "README.txt", "voice.json", "espeak-ng-data/cs_dict")
    } <= files
    assert small_name == f"{STOCK}.voice"
    assert set(zipfile.ZipFile(io.BytesIO(small)).namelist()) == {
        f"{STOCK}.onnx",
        "tokens.txt",
        "MODEL_CARD",
        "voice.json",
    }


@pytest.mark.parametrize("unknown", ["cs_CZ-nobody-medium", "../secrets", ""])
def test_only_voices_of_the_studio_are_packed(lab: Lab, voice: Path, unknown: str) -> None:
    assert voice.is_dir()
    with pytest.raises(LibraryError, match="no such voice"):
        lab.models.package(unknown, complete=True)


@pytest.mark.parametrize(
    "options",
    [TrainingOptions(learning_rate=1.0), TrainingOptions(batch_size=7), TrainingOptions(precision="int4")],
)
def test_only_offered_training_settings_are_taken(bare_lab: Lab, options: TrainingOptions) -> None:
    with pytest.raises(LibraryError, match=r"offered training settings|must be between"):
        bare_lab.training.train("mine", 100, options)


def test_training_cannot_start_from_a_voice_without_a_checkpoint(bare_lab: Lab) -> None:
    for name in ("mine", "other"):
        bare_lab.datasets.add(name, "Test Speaker", ["Věta."] * 10)
    for index in range(10):
        bare_lab.datasets.add_clip("mine", index, tone(1, 8000))

    with pytest.raises(LibraryError, match="has been trained"):
        bare_lab.training.train("mine", 100, TrainingOptions(base="other"))


def test_an_imported_recording_brings_its_sentence(bare_lab: Lab) -> None:
    bare_lab.datasets.add("mine", "Test Speaker", ["První."])

    bare_lab.recording.import_clip("mine", " Druhá | věta. ", tone(1, 8000))

    found = bare_lab.datasets.get("mine")
    assert found.script.sentences == ["První.", "Druhá věta."]
    assert found.recorded == [1]


def test_a_refused_recording_leaves_no_sentence(bare_lab: Lab) -> None:
    bare_lab.datasets.add("mine", "Test Speaker", ["První."])

    with pytest.raises(LibraryError, match="half a second"):
        bare_lab.recording.import_clip("mine", "Moc krátké.", tone(0.1, 8000))

    assert bare_lab.datasets.get("mine").script.sentences == ["První."]


def test_hearing_a_voice_without_the_training_setup_says_what_to_do(lab: Lab, voice: Path) -> None:
    assert voice.is_dir()
    with pytest.raises(TrainerError, match="setup-piper-training"):
        lab.models.preview(STOCK, "Dobrý den.", Tuning(0.5, 0.5, {}))


def test_respellings_match_the_studios_rule() -> None:
    entries = {"meeting": "mítink", "meeting room": "zasedačka"}

    assert respell("Meeting, meetingy a meeting room.", entries) == "mítink, meetingy a zasedačka."


@pytest.mark.parametrize(
    ("tuned", "variety", "words"), [(True, 0.4, {"a": "hand", "b": "new"}), (False, 0.9, {"b": "new"})]
)
def test_a_newer_snapshot_keeps_what_was_set_by_hand(
    tmp_path: Path, *, tuned: bool, variety: float, words: dict[str, str]
) -> None:
    def voice(where: Path, scale: float, said: dict[str, str], **extra: bool) -> Path:
        folder = where / "vits-piper-cs_CZ-mine-medium"
        folder.mkdir(parents=True)
        content = {"defaults": {"noiseScale": scale}, "pronunciations": said, **extra}
        (folder / "voice.json").write_text(json.dumps(content), encoding="utf-8")
        return folder

    installed = voice(tmp_path / "studio", 0.4, {"a": "hand"}, tuned=tuned)
    (installed / ".voice-lab").touch()

    StudioModels(tmp_path / "studio").install(voice(tmp_path / "new", 0.9, {"b": "new"}))

    after = json.loads((installed / "voice.json").read_text(encoding="utf-8"))
    assert after["defaults"]["noiseScale"] == variety
    assert after["pronunciations"] == words


@pytest.mark.parametrize(
    ("card", "read"),
    [
        ("* License: CC0", "CC0"),
        ("**Licence:** MIT", "MIT"),
        ("- license: A\n- License: B\n- License: A", "A; B"),
        ("The License: is elsewhere", ""),
        (f"License: {'x' * 301}", ""),
    ],
)
def test_a_model_card_is_read_as_the_studio_reads_it(lab: Lab, voice: Path, card: str, read: str) -> None:
    (voice / "MODEL_CARD").write_text(card, encoding="utf-8")

    assert lab.models.listed()[0].license == read
