import io
import logging
import secrets
import threading
from dataclasses import dataclass
from pathlib import Path

from voice_lab.application.jobs import JobThread
from voice_lab.application.ports import Speaker
from voice_lab.application.stores import ListeningStore
from voice_lab.application.wav import read_wav, to_mono, write_wav
from voice_lab.domain.errors import LibraryError
from voice_lab.domain.language import LANGUAGES
from voice_lab.domain.listening import (
    Choice,
    Contestant,
    ListeningTest,
    Pair,
    SpokenVoice,
    next_pair,
    strengths,
    times_heard,
)
from voice_lab.domain.release import studio_id
from voice_lab.domain.tidy import tidy

_MOST_SENTENCES = 20
_FEWEST_VOICES = 2
_MOST_VOICES = 20
_LONGEST_SENTENCE = 400
_SCORES = {"first": 1.0, "second": 0.0, "same": 0.5}


def _levelled(recording: bytes) -> bytes:
    samples, rate, channels = read_wav(io.BytesIO(recording))
    buffer = io.BytesIO()
    write_wav(buffer, tidy(to_mono(samples, channels), rate), rate)
    return buffer.getvalue()


def _say(speaker: Speaker, voice: str, sentence: str) -> bytes | None:
    try:
        return _levelled(speaker.say(voice, sentence))
    except Exception:
        logging.getLogger(__name__).warning("%s cannot speak", voice, exc_info=True)
        return None


def _checked_sentences(lines: list[str]) -> list[str]:
    sentences = [" ".join(line.split()) for line in lines if line.strip()]
    if not 1 <= len(sentences) <= _MOST_SENTENCES or max(map(len, sentences)) > _LONGEST_SENTENCE:
        msg = f"write 1 to {_MOST_SENTENCES} sentences, each up to {_LONGEST_SENTENCE} characters"
        raise LibraryError(msg)
    return sentences


@dataclass(frozen=True, slots=True)
class Standing:
    name: str
    strength: float
    heard: int


class Listening:
    def __init__(self, store: ListeningStore, speaker: Speaker | None) -> None:
        self._store = store
        self._speaker = speaker
        self._jobs = JobThread()
        self._lock = threading.RLock()

    def fail_interrupted(self) -> None:
        found = self._store.get()
        if found and found.status == "making":
            found.status, found.message = "failed", "interrupted when Voice Trainer stopped"
            self._store.save(found)

    def voices(self) -> list[SpokenVoice]:
        return self._ready_speaker().voices()

    def test(self) -> ListeningTest | None:
        return self._store.get()

    def audio(self, file: str) -> Path:
        return self._store.audio(file)

    def start(self, voices: list[str], sentences: list[str]) -> None:
        chosen = self._chosen(voices)
        contestants = [Contestant(voice.id, voice.name, []) for voice in chosen]
        sentences = _checked_sentences(sentences)
        with self._lock:
            found = self._store.get()
            if found and found.status == "making":
                msg = "wait for the current test to be prepared, or remove it"
                raise LibraryError(msg)
            self._store.delete()
            run = secrets.token_hex(4)
            self._store.save(
                ListeningTest("making", "Waiting", sentences, contestants, [], run, chosen[0].language)
            )
        self._jobs.put(lambda: self._make(run))

    def choose(self, turn: int, answer: str) -> None:
        with self._lock:
            test = self._ready()
            if answer not in _SCORES or turn != len(test.choices):
                msg = "that question has already been answered"
                raise LibraryError(msg)
            pair = self.question(test)
            test.choices.append(Choice(pair.first, pair.second, _SCORES[answer]))
            self._store.save(test)

    def question(self, test: ListeningTest) -> Pair:
        return next_pair(len(test.contestants), len(test.sentences), test.choices)

    def ranking(self) -> list[Standing]:
        test = self._ready()
        values = strengths(len(test.contestants), test.choices)
        heard = times_heard(len(test.contestants), test.choices)
        found = [Standing(c.name, values[i], heard[i]) for i, c in enumerate(test.contestants)]
        return sorted(found, key=lambda s: (s.heard == 0, -s.strength))

    def remove(self) -> None:
        with self._lock:
            self._store.delete()

    def forget(self, voice: str) -> None:
        gone = {studio_id(voice, language) for language in LANGUAGES.values()}
        with self._lock:
            test = self._store.get()
            if test and any(contestant.id in gone for contestant in test.contestants):
                self._store.delete()

    def _chosen(self, voices: list[str]) -> list[SpokenVoice]:
        known = {voice.id: voice for voice in self.voices()}
        chosen = [known[voice] for voice in dict.fromkeys(voices) if voice in known]
        if not _FEWEST_VOICES <= len(chosen) <= _MOST_VOICES:
            msg = f"choose between {_FEWEST_VOICES} and {_MOST_VOICES} voices"
            raise LibraryError(msg)
        if len({voice.language for voice in chosen}) > 1:
            msg = "choose voices that speak the same language"
            raise LibraryError(msg)
        return chosen

    def _ready(self) -> ListeningTest:
        test = self._store.get()
        if not test or test.status != "ready":
            msg = "there is no test ready"
            raise LibraryError(msg)
        return test

    def _ready_speaker(self) -> Speaker:
        if self._speaker is None:
            msg = "Voice Trainer was started without Voice Studio"
            raise LibraryError(msg)
        return self._speaker

    def _current(self, run: str) -> ListeningTest | None:
        test = self._store.get()
        return test if test and test.status == "making" and test.run == run else None

    def _make(self, run: str) -> None:
        test = self._current(run)
        if not test:
            return
        speaker = self._ready_speaker()
        total = len(test.contestants) * len(test.sentences)
        made = 0
        for contestant in test.contestants:
            for sentence in test.sentences:
                audio = _say(speaker, contestant.id, sentence)
                if audio is None:
                    break
                made += 1
                file = self._add_recording(run, audio, f"{made} of {total} recordings made")
                if file is None:
                    return
                contestant.files.append(file)
        self._finish(run, test.contestants)

    def _add_recording(self, run: str, audio: bytes, message: str) -> str | None:
        with self._lock:
            test = self._current(run)
            if not test:
                return None
            file = f"{secrets.token_hex(8)}.wav"
            self._store.audio(file).write_bytes(audio)
            test.message = message
            self._store.save(test)
            return file

    def _finish(self, run: str, contestants: list[Contestant]) -> None:
        with self._lock:
            test = self._current(run)
            if not test:
                return
            test.contestants = [c for c in contestants if len(c.files) == len(test.sentences)]
            silent = [c.name for c in contestants if c not in test.contestants]
            left_out = f"Left out, could not speak: {', '.join(silent)}." if silent else ""
            if len(test.contestants) < _FEWEST_VOICES:
                test.status, test.message = "failed", left_out or "fewer than two voices could speak"
            else:
                test.status, test.message = "ready", left_out
            self._store.save(test)
