import threading
from collections.abc import Callable
from dataclasses import dataclass
from pathlib import Path

from voice_lab.adapters.audio import audio_converter
from voice_lab.adapters.storage.datasets import DatasetFiles
from voice_lab.adapters.storage.imports import ImportFiles
from voice_lab.adapters.storage.listening import ListeningFiles
from voice_lab.adapters.storage.rounds import RoundFiles
from voice_lab.adapters.studio_folder import StudioModels
from voice_lab.adapters.studio_voices import StudioVoices
from voice_lab.adapters.voice_export import PiperVoiceExport
from voice_lab.application.jobs import RoundJobs
from voice_lab.application.lab import Lab
from voice_lab.application.listening import Listening
from voice_lab.application.models import Models
from voice_lab.application.ports import AudioConverter, Listener, Recognizer, Speaker, TextNormalizer, Trainer
from voice_lab.application.recording import Recording
from voice_lab.application.releasing import Releases
from voice_lab.application.training import Training
from voice_lab.application.transcribing import Hearing, Transcribing


@dataclass(frozen=True)
class Setup:
    data: Path
    trainer: Trainer
    normalizer: TextNormalizer
    studio_models: Path
    recognizer: Recognizer | None = None
    listener: Listener | None = None
    converter: Callable[[], AudioConverter] = audio_converter
    speaker: Speaker | None = None


def build_lab(setup: Setup) -> Lab:
    data, trainer, normalizer = setup.data, setup.trainer, setup.normalizer
    writing = threading.RLock()
    changing = threading.RLock()
    rounds = RoundFiles(data, writing)
    imports = ImportFiles(data, writing)
    datasets = DatasetFiles(data, writing, rounds, imports)
    studio = StudioModels(setup.studio_models)
    releases = Releases(rounds, datasets, PiperVoiceExport(), changing)

    recording = Recording(datasets, normalizer, setup.recognizer)
    jobs = RoundJobs(rounds)
    transcribing = Transcribing(
        imports,
        datasets,
        recording,
        normalizer,
        Hearing(setup.converter, setup.listener),
    )
    listening = Listening(ListeningFiles(data), setup.speaker)
    return Lab(
        jobs=jobs,
        rounds=rounds,
        datasets=datasets,
        trainer=trainer,
        recording=recording,
        transcribing=transcribing,
        training=Training(
            datasets, rounds, trainer, studio, releases, normalizer, jobs, changing, setup.recognizer
        ),
        releases=releases,
        listening=listening,
        models=Models(StudioVoices(setup.studio_models), normalizer, trainer.preview),
    )
