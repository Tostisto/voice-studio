import contextlib
import logging
import queue
import threading
from collections.abc import Callable

from voice_lab.application.stores import RoundStore
from voice_lab.domain.errors import LibraryError
from voice_lab.domain.rounds import Round, Status


class JobThread:
    def __init__(self) -> None:
        self._jobs: queue.Queue[Callable[[], None]] = queue.Queue()
        threading.Thread(target=self._work, daemon=True).start()

    def put(self, job: Callable[[], None]) -> None:
        self._jobs.put(job)

    def _work(self) -> None:
        while True:
            try:
                self._jobs.get()()
            except Exception:
                logging.getLogger(__name__).exception("a job failed")


Progress = Callable[[str], None]


class RoundJobs:
    def __init__(self, rounds: RoundStore) -> None:
        self._rounds = rounds
        self._thread = JobThread()

    def fail_interrupted(self) -> None:
        for item in self._rounds.listed():
            if item.unfinished and item.kind == "training":
                self.mark(item.id, "failed", "interrupted when the trainer stopped")

    def add(
        self,
        round_id: str,
        work: Callable[[Round, Progress], None],
    ) -> None:
        def job() -> None:
            try:
                work(self._rounds.get(round_id), self._progress(round_id))
                self.mark(round_id, "done", "")
            except Exception as error:  # noqa: BLE001
                self.mark(round_id, "failed", str(error))

        self._thread.put(job)

    def mark(self, round_id: str, status: Status, message: str) -> None:
        def change(item: Round) -> None:
            item.status, item.message = status, message

        with contextlib.suppress(LibraryError):
            self._rounds.change(round_id, change)

    def _progress(self, round_id: str) -> Progress:
        def progress(message: str) -> None:
            def change(item: Round) -> None:
                item.status, item.message = "running", message

            self._rounds.change(round_id, change)

        return progress
