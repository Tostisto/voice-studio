import shutil
from pathlib import Path

import pytest

from voice_lab.adapters.studio_folder import StudioModels
from voice_lab.domain.errors import LibraryError


def test_the_studio_voice_folder_of_someone_else_is_not_overwritten(tmp_path: Path) -> None:
    source = tmp_path / "vits-piper-cs_CZ-mine-medium"
    source.mkdir()
    models = tmp_path / "studio"
    (models / source.name).mkdir(parents=True)

    with pytest.raises(LibraryError):
        StudioModels(models).install(source)


def test_an_installed_snapshot_replaces_only_what_the_lab_installed(tmp_path: Path) -> None:
    source = tmp_path / "vits-piper-cs_CZ-mine-medium"
    source.mkdir()
    (source / "model.onnx").write_text("first")
    models = tmp_path / "studio"
    models.mkdir()

    assert StudioModels(models).install(source) == "cs_CZ-mine-medium"
    (source / "model.onnx").write_text("second")
    StudioModels(models).install(source)

    assert (models / source.name / "model.onnx").read_text() == "second"


def test_a_deleted_voice_leaves_the_studio_in_any_language(tmp_path: Path) -> None:
    for voice in ("cs_CZ-mine", "en_US-mine", "en_US-other"):
        folder = tmp_path / f"vits-piper-{voice}-medium"
        folder.mkdir()
        (folder / ".voice-lab").touch()

    StudioModels(tmp_path).uninstall("mine")

    assert [folder.name for folder in tmp_path.iterdir()] == ["vits-piper-en_US-other-medium"]


def test_a_failed_install_leaves_the_installed_voice_whole(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    source = tmp_path / "vits-piper-cs_CZ-mine-medium"
    source.mkdir()
    (source / "model.onnx").write_text("first")
    studio = StudioModels(tmp_path / "studio")
    studio.install(source)

    def disk_full(_source: Path, target: Path) -> None:
        target.mkdir()
        (target / "model.onnx").write_text("ha")
        msg = "disk full"
        raise OSError(msg)

    monkeypatch.setattr(shutil, "copytree", disk_full)
    with pytest.raises(OSError, match="disk full"):
        studio.install(source)

    assert (tmp_path / "studio" / source.name / "model.onnx").read_text() == "first"
