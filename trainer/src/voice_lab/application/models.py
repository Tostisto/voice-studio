import tempfile
from collections.abc import Callable
from pathlib import Path

from voice_lab.application.ports import TextNormalizer, VoiceModels
from voice_lab.application.spoken import spoken
from voice_lab.domain.errors import LibraryError
from voice_lab.domain.language import LANGUAGES
from voice_lab.domain.release import language_code
from voice_lab.domain.tuning import PiperVoice, Tuning, cleaned, respell

_MAX_PREVIEW = 400

Speak = Callable[[Path, Path, str, Tuning], None]


class Models:
    def __init__(self, voices: VoiceModels, normalizer: TextNormalizer, speak: Speak) -> None:
        self._voices = voices
        self._normalizer = normalizer
        self._speak = speak

    def listed(self) -> list[PiperVoice]:
        return self._voices.listed()

    def configure(self, voice: str, tuning: Tuning) -> None:
        tuning = Tuning(tuning.variety, tuning.rhythm, cleaned(tuning.pronunciations))
        tuning.check()
        self._voices.configure(voice, tuning)

    def preview(self, voice: str, text: str, tuning: Tuning) -> bytes:
        tuning.check()
        if not text.strip() or len(text) > _MAX_PREVIEW:
            msg = f"write between 1 and {_MAX_PREVIEW} characters"
            raise LibraryError(msg)
        if language := LANGUAGES.get(language_code(voice)):
            text = spoken(text, language, self._normalizer)
        said = respell(text, tuning.pronunciations)
        with tempfile.TemporaryDirectory() as out:
            self._speak(self._voices.folder(voice), Path(out), said, tuning)
            return (Path(out) / "0.wav").read_bytes()

    def package(self, voice: str, *, complete: bool) -> tuple[str, bytes]:
        return self._voices.package(voice, complete=complete)
