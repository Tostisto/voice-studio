import contextlib
import threading
from collections.abc import Sequence
from dataclasses import dataclass, replace
from pathlib import Path

from voice_lab.application.jobs import Progress, RoundJobs
from voice_lab.application.ports import Recognizer, StudioFolder, TextNormalizer, Trainer
from voice_lab.application.releasing import Releases
from voice_lab.application.spoken import spoken
from voice_lab.application.stores import DatasetStore, RoundStore
from voice_lab.domain.errors import LibraryError, TrainerError
from voice_lab.domain.language import Language
from voice_lab.domain.release import voice_folder
from voice_lab.domain.rounds import RATINGS, Round, Sample
from voice_lab.domain.scoring import character_error_rate
from voice_lab.domain.training import DEFAULT_EPOCHS, EPOCH_RANGE, MINIMUM_CLIPS, TrainingOptions


@dataclass(eq=False)
class Training:
    datasets: DatasetStore
    rounds: RoundStore
    trainer: Trainer
    studio: StudioFolder
    releases: Releases
    normalizer: TextNormalizer
    jobs: RoundJobs
    changing: threading.RLock
    recognizer: Recognizer | None = None

    def train(self, name: str, epochs: int = DEFAULT_EPOCHS, options: TrainingOptions | None = None) -> None:
        options = options or TrainingOptions()
        options.check()
        with self.changing:
            found = self.datasets.get(name)
            language, clips = found.script.language, len(found.recorded)
            if clips < MINIMUM_CLIPS:
                msg = f"record at least {MINIMUM_CLIPS} sentences first ({clips} so far)"
                raise LibraryError(msg)
            low, high = EPOCH_RANGE
            if not low <= epochs <= high:
                msg = f"choose between {low} and {high} epochs"
                raise LibraryError(msg)
            if options.base and self.trainer.checkpoint(name) is None:
                base = self.datasets.get(options.base)
                if options.base == name or self.trainer.checkpoint(base.id) is None:
                    msg = "start from a voice that has been trained"
                    raise LibraryError(msg)
                if base.script.language != language:
                    msg = "start from a voice that speaks the same language"
                    raise LibraryError(msg)
            self.trainer.check_ready(language)
            data = self.trainer.data_folder(name)
            self.datasets.write_training_data(name, data)
            self.trainer.start(
                name, data, epochs, replace(options, language=language.code), lambda: self._finished(name)
            )

    def _finished(self, name: str) -> None:
        with contextlib.suppress(LibraryError, TrainerError):
            self.snapshot(name)

    def snapshot(self, name: str | None = None) -> str:
        with self.changing:
            name = name or self.trainer.name
            if name is None or self.trainer.checkpoint(self.datasets.get(name).id) is None:
                msg = "no checkpoint yet: it appears after the first few epochs"
                raise TrainerError(msg)
            earlier = self._snapshots(name)
            has_baseline = any(r.baseline and r.status != "failed" for r in earlier)
            if not has_baseline and self._stock_voice(self._language(name)) is not None:
                self._queue(name, "Stock voice, for comparison")
            number = 1 + max((r.number or 0 for r in earlier), default=0)
            return self._queue(name, self._title(name, number), number)

    def _language(self, name: str) -> Language:
        return self.datasets.get(name).script.language

    def _stock_voice(self, language: Language) -> Path | None:
        return self.studio.voice(voice_folder(language.base.name, language))

    def _snapshots(self, name: str) -> list[Round]:
        return [r for r in self.rounds.listed() if r.voice == name and r.kind == "training"]

    def _title(self, name: str, number: int) -> str:
        saved = self.trainer.saved(name)
        if saved is None:
            return f"Snapshot {number}"
        stage = f", stage {saved.stage}" if saved.stage > 1 else ""
        return f"Snapshot {number}{stage}, epoch {saved.epoch}"

    def rate(self, round_id: str, index: int, rating: str | None) -> None:
        chosen = next((known for known in RATINGS if known == rating), None)
        if chosen != rating:
            msg = "a rating is good, bad or nothing"
            raise LibraryError(msg)

        def change(item: Round) -> None:
            if item.kind != "training" or not 0 <= index < len(item.samples):
                msg = "there is no such sample"
                raise LibraryError(msg)
            item.samples[index].rating = chosen

        self.rounds.change(round_id, change)

    def compare(self, winner: str, loser: str) -> None:
        first, second = self.rounds.get(winner), self.rounds.get(loser)
        if winner == loser or first.kind != "training" or first.voice != second.voice:
            msg = "compare two snapshots of the same voice"
            raise LibraryError(msg)
        for round_id, won in ((winner, 1), (loser, 0)):

            def count(item: Round, won: int = won) -> None:
                item.wins = (item.wins or 0) + won
                item.comparisons = (item.comparisons or 0) + 1

            self.rounds.change(round_id, count)

    def use_in_studio(self, round_id: str) -> str:
        with self.changing:
            voice = self.studio.install(self.releases.release(round_id))

            def installed(item: Round) -> None:
                item.installed = voice if item.id == round_id else ""

            for item in self.rounds.listed():
                if item.id == round_id or (item.kind == "training" and item.installed == voice):
                    self.rounds.change(item.id, installed)
        return voice

    def delete_snapshots(self, round_ids: Sequence[str]) -> None:
        with self.changing:
            for item in map(self.rounds.get, round_ids):
                if item.kind != "training":
                    msg = "that is not a snapshot"
                    raise LibraryError(msg)
                if item.unfinished:
                    msg = "wait until this snapshot is finished, then delete it"
                    raise LibraryError(msg)
            for round_id in dict.fromkeys(round_ids):
                self.rounds.delete(round_id)

    def erase_sentence(self, name: str, index: int) -> None:
        with self.changing:
            self.trainer.forget_data(name)
            self.datasets.erase_sentence(name, index)

    def erase_previous(self, name: str, index: int) -> None:
        with self.changing:
            self.trainer.forget_data(name)
            self.datasets.erase_previous(name, index)

    def delete_dataset(self, name: str) -> None:
        self.datasets.folder(name)
        with self.changing:
            if any(item.unfinished for item in self._snapshots(name)):
                msg = "wait until this voice's snapshots are finished, then delete it"
                raise LibraryError(msg)
            self.trainer.forget(name)
            self.studio.uninstall(name)
            self.datasets.delete(name)

    def _queue(self, name: str, title: str, number: int | None = None) -> str:
        sentences = self._language(name).test_sentences
        round_id = self.rounds.add(
            Round(
                kind="training",
                status="queued",
                voice=name,
                text=title,
                number=number,
                baseline=number is None,
                installed="",
                wins=0,
                comparisons=0,
                samples=[Sample(f"{i}.wav", text=text) for i, text in enumerate(sentences)],
            )
        )
        self.jobs.add(round_id, self._read_test_sentences)
        return round_id

    def _read_test_sentences(self, queued: Round, progress: Progress) -> None:
        folder = self.rounds.folder(queued.id)
        language = self._language(queued.voice)
        sentences = [sample.text or "" for sample in queued.samples]
        if queued.baseline:
            progress("The stock voice is reading the test sentences…")
            stock = self._stock_voice(language)
            if stock is None:
                msg = "the studio no longer has the stock voice"
                raise LibraryError(msg)
            self.trainer.speak(stock, folder, sentences)
        elif queued.number is not None:
            progress("Exporting the checkpoint and reading the test sentences…")
            title = self._title(queued.voice, queued.number)

            def titled(item: Round) -> None:
                item.text = title

            self.rounds.change(queued.id, titled)
            self.trainer.snapshot(queued.voice, folder, sentences)

        def all_ready(item: Round) -> None:
            for sample in item.samples:
                sample.ready = True

        self.rounds.change(queued.id, all_ready)
        self._score(queued.id, sentences, language, progress)

    def _score(self, round_id: str, sentences: list[str], language: Language, progress: Progress) -> None:
        if self.recognizer is None:
            return
        progress("Checking what a speech recogniser hears…")
        folder = self.rounds.folder(round_id)
        heard = self.recognizer([folder / f"{i}.wav" for i in range(len(sentences))], language.code)
        if heard is None:
            return
        try:
            rates = [
                character_error_rate(
                    *(spoken(text, language, self.normalizer) for text in (expected, actual))
                )
                for expected, actual in zip(sentences, heard, strict=True)
            ]
        except LibraryError:
            return
        score = round(sum(rates) / len(rates), 3)

        def scored(item: Round) -> None:
            item.score = score

        self.rounds.change(round_id, scored)
