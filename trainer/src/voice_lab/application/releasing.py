import threading
from pathlib import Path

from voice_lab.application.ports import VoiceExport
from voice_lab.application.stores import DatasetStore, RoundStore
from voice_lab.domain.errors import LibraryError
from voice_lab.domain.release import Release, describe, voice_folder
from voice_lab.domain.rounds import Round
from voice_lab.domain.script import Dataset


class Releases:
    def __init__(
        self, rounds: RoundStore, datasets: DatasetStore, export: VoiceExport, changing: threading.RLock
    ) -> None:
        self._rounds = rounds
        self._datasets = datasets
        self._export = export
        self._changing = changing

    def release(self, round_id: str) -> Path:
        with self._changing:
            return self._release(round_id)[0]

    def package(self, round_id: str) -> tuple[str, bytes]:
        with self._changing:
            folder, about = self._release(round_id)
            return f"{about.name}-{about.version}.voice", self._export.archive(folder)

    def _release(self, round_id: str) -> tuple[Path, Release]:
        snapshot = self._rounds.get(round_id)
        if snapshot.kind != "training" or snapshot.status != "done" or snapshot.baseline:
            msg = "only a finished training snapshot can be released"
            raise LibraryError(msg)
        name = snapshot.voice
        dataset = self._datasets.get(name)
        language = dataset.script.language
        folder = self._rounds.folder(round_id) / voice_folder(name, language)
        manifest = self._export.read_manifest(folder)
        if manifest is None:
            msg = "this snapshot is from an older version of Voice Trainer. Make a new one"
            raise LibraryError(msg)
        about = Release(
            name=name,
            language=language,
            version=snapshot.version or self._new_version(round_id, dataset),
            speaker=dataset.script.speaker,
            consent_given=dataset.consented,
            takes=len(dataset.recorded),
            seconds=dataset.seconds,
            pronunciations=dataset.script.pronunciations or {},
            base=str(manifest.get("startedFrom") or ""),
        )
        self._export.write_manifest(folder, describe(manifest, about))
        return folder, about

    def _new_version(self, round_id: str, dataset: Dataset) -> int:
        version = (dataset.script.version or 0) + 1
        self._datasets.set_version(dataset.id, version)

        def versioned(item: Round) -> None:
            item.version = version

        self._rounds.change(round_id, versioned)
        return version
