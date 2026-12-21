from voice_lab.application.jobs import JobThread
from voice_lab.application.ports import Recognizer, TextNormalizer
from voice_lab.application.spoken import spoken
from voice_lab.application.stores import DatasetStore
from voice_lab.domain.dataset import clean_text
from voice_lab.domain.errors import LibraryError
from voice_lab.domain.language import CZECH, Language
from voice_lab.domain.scoring import character_error_rate
from voice_lab.domain.script import split_script
from voice_lab.domain.tuning import check_pronunciations, cleaned

_MISREAD = 0.2


class Recording:
    def __init__(
        self,
        datasets: DatasetStore,
        normalizer: TextNormalizer,
        recognizer: Recognizer | None = None,
    ) -> None:
        self._datasets = datasets
        self._normalizer = normalizer
        self.recognizer = recognizer
        self._takes = JobThread()

    def add_script(self, name: str, speaker: str, text: str, language: Language = CZECH) -> None:
        self._datasets.add(name, speaker, self._sentences(text, language), language)

    def extend_script(self, name: str, text: str) -> None:
        self._datasets.add_sentences(name, self._sentences(text, self._language(name)))

    def import_clip(self, name: str, text: str, recording: bytes) -> tuple[int, list[str]]:
        index, problems = self._datasets.import_clip(name, self._sentence(name, text), recording)
        self._queue_check(name, index)
        return index, problems

    def edit_sentence(self, name: str, index: int, text: str) -> None:
        sentence = self._sentence(name, text)
        if [sentence] == self._datasets.get(name).script.sentences[index : index + 1]:
            return
        self._datasets.set_sentence(name, index, sentence)
        self._queue_check(name, index)

    def replace_take(self, name: str, index: int, text: str, recording: bytes) -> list[str]:
        sentence = self._sentence(name, text)
        problems = self._datasets.add_clip(name, index, recording)
        if sentence != self._datasets.get(name).script.sentences[index]:
            self._datasets.set_sentence(name, index, sentence)
        self._queue_check(name, index)
        return problems

    def set_pronunciations(self, name: str, entries: dict[str, str]) -> None:
        kept = cleaned(entries)
        check_pronunciations(kept)
        self._datasets.set_pronunciations(name, kept)

    def add_clip(self, name: str, index: int, recording: bytes) -> list[str]:
        problems = self._datasets.add_clip(name, index, recording)
        self._queue_check(name, index)
        return problems

    def restore_clip(self, name: str, index: int) -> None:
        self._datasets.restore_clip(name, index)
        self._queue_check(name, index)

    def _language(self, name: str) -> Language:
        return self._datasets.get(name).script.language

    def _sentences(self, text: str, language: Language) -> list[str]:
        return [spoken(sentence, language, self._normalizer) for sentence in split_script(text)]

    def _sentence(self, name: str, text: str) -> str:
        sentence = clean_text(text)
        if not sentence:
            msg = "every recording needs its sentence"
            raise LibraryError(msg)
        return spoken(sentence, self._language(name), self._normalizer)

    def _queue_check(self, name: str, index: int) -> None:
        self._takes.put(lambda: self._check_words(name, index))

    def _check_words(self, name: str, index: int) -> None:
        if self.recognizer is None:
            return
        try:
            script = self._datasets.get(name).script
            sentence, language = script.sentences[index], script.language
            take = self._datasets.take(name, index)
            recording = take.read_bytes()
            heard = self.recognizer([take], language.code)
            if not heard:
                return
            expected, actual = (spoken(text, language, self._normalizer) for text in (sentence, heard[0]))
            if (
                not language.can_compare(expected, actual)
                or character_error_rate(expected, actual) <= _MISREAD
            ):
                return
        except (LibraryError, OSError):
            return
        if self._datasets.get(name).script.sentences[index] != sentence:
            return
        problem = f"check the words, the recogniser heard: {heard[0]}"
        self._datasets.note_take(name, index, recording, problem)
