from dataclasses import dataclass

from voice_lab.application.jobs import RoundJobs
from voice_lab.application.listening import Listening
from voice_lab.application.models import Models
from voice_lab.application.ports import Trainer
from voice_lab.application.recording import Recording
from voice_lab.application.releasing import Releases
from voice_lab.application.stores import DatasetStore, RoundStore
from voice_lab.application.training import Training
from voice_lab.application.transcribing import Transcribing


@dataclass(frozen=True)
class Lab:
    jobs: RoundJobs
    rounds: RoundStore
    datasets: DatasetStore
    trainer: Trainer
    recording: Recording
    transcribing: Transcribing
    training: Training
    releases: Releases
    models: Models
    listening: Listening

    def fail_interrupted(self) -> None:
        self.jobs.fail_interrupted()
        self.transcribing.fail_interrupted()
        self.listening.fail_interrupted()

    def close(self) -> None:
        self.trainer.stop()
