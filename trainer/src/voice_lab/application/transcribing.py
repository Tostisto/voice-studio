import array
import contextlib
import logging
import secrets
import threading
from collections.abc import Callable
from dataclasses import dataclass
from pathlib import Path

from voice_lab.application.jobs import JobThread
from voice_lab.application.ports import AudioConverter, Listener, TextNormalizer
from voice_lab.application.recording import Recording
from voice_lab.application.spoken import spoken
from voice_lab.application.stores import DatasetStore, ImportStore
from voice_lab.application.wav import read_wav, write_wav
from voice_lab.domain.dataset import SAMPLE_RATE, Limits, Reason, audio_problems, measure, text_problems
from voice_lab.domain.errors import AudioError, LibraryError
from voice_lab.domain.matching import closest
from voice_lab.domain.script import check_clip_seconds
from voice_lab.domain.segmenting import Import, Piece, Track, TrackStatus, cut, explain, whole

_FORMATS = (".wav", ".mp3", ".m4a", ".flac")
_DECODED = "decoded.wav"
_RESAMPLED = "whole.wav"
_PIECES_BETWEEN_NOTES = 25
_LIMITS = Limits()


class _CancelledError(Exception): ...


@dataclass(frozen=True, slots=True)
class Hearing:
    converter: Callable[[], AudioConverter]
    listener: Listener | None


class Transcribing:
    def __init__(
        self,
        imports: ImportStore,
        datasets: DatasetStore,
        recording: Recording,
        normalizer: TextNormalizer,
        hearing: Hearing,
    ) -> None:
        self._imports = imports
        self._datasets = datasets
        self._recording = recording
        self._normalizer = normalizer
        self._hearing = hearing
        self._jobs = JobThread()
        self._lock = threading.RLock()

    def fail_interrupted(self) -> None:
        for name in self._imports.names():
            found = self._imports.get(name)
            stopped = [track for track in found.tracks if track.status == "cutting"] if found else []
            for track in stopped:
                track.status, track.message = "failed", "interrupted when Voice Trainer stopped. Add it again"
                for file in (track.id + Path(track.file).suffix.lower(), _DECODED, _RESAMPLED):
                    self._imports.source(name, file).unlink(missing_ok=True)
            if found and stopped:
                self._imports.save(name, found)

    def found(self, name: str) -> Import | None:
        return self._imports.get(name)

    def audio(self, name: str, file: str) -> Path:
        return self._imports.source(name, file)

    def sound(self, name: str, found: Import, index: int) -> Path:
        joined = found.pieces[index].joined
        return self._imports.joined(name, index) if joined else self._imports.piece(name, index)

    def begin(self, name: str, file: str) -> Path:
        suffix = Path(file).suffix.lower()
        if suffix not in _FORMATS:
            msg = "send a WAV, MP3, M4A or FLAC file"
            raise LibraryError(msg)
        self._listener()
        self._datasets.get(name)
        track = Track(f"source_{secrets.token_hex(6)}", Path(file).name, "cutting", "Receiving the file")
        with self._lock:
            found = self._imports.get(name) or Import([], [])
            found.tracks.append(track)
            self._imports.create(name, found)
        return self._imports.source(name, track.id + suffix)

    def cut_up(self, name: str, source: Path) -> None:
        with contextlib.suppress(_CancelledError):
            self._note(name, source, "Waiting")
            self._jobs.put(lambda: self._cut(name, source))

    def drop(self, name: str, source: Path) -> None:
        source.unlink(missing_ok=True)
        with self._lock:
            found = self._imports.get(name)
            if not found:
                return
            found.tracks = [track for track in found.tracks if track.id != source.stem]
            if found.tracks:
                self._imports.save(name, found)
            else:
                self._imports.delete(name)

    def edit(self, name: str, index: int, text: str, sentence: int | None) -> None:
        with self._lock:
            found, piece = self._open(name, index)
            piece.edited, piece.sentence = text.strip(), sentence
            self._imports.save(name, found)

    def keep(self, name: str, index: int, text: str, sentence: int | None = None) -> list[str]:
        with self._lock:
            found, piece = self._open(name, index)
            recording = self.sound(name, found, index).read_bytes()
            if sentence is None:
                sentence, problems = self._recording.import_clip(name, text, recording)
            else:
                problems = self._recording.replace_take(name, sentence, text, recording)
            piece.state, piece.sentence = "kept", sentence
            if found.finished:
                self._imports.delete(name)
            else:
                for part in found.parts(index):
                    found.pieces[part].text = found.pieces[part].edited = ""
                    self._imports.piece(name, part).unlink(missing_ok=True)
                self._imports.joined(name, index).unlink(missing_ok=True)
                self._imports.save(name, found)
        return problems

    def keep_all(self, name: str) -> tuple[int, int]:
        found = self._imports.get(name)
        if not found:
            return 0, 0
        waiting = [index for index, piece in enumerate(found.pieces) if piece.is_open]
        kept = sum(self._keep_ready(name, index) for index in waiting)
        return kept, len(waiting) - kept

    def _keep_ready(self, name: str, index: int) -> bool:
        with self._lock:
            found = self._imports.get(name)
            if not found or index >= len(found.pieces) or found.pieces[index].state != "todo":
                return False
            piece = found.pieces[index]
            dataset = self._datasets.get(name)
            text, sentence = found.text(index), piece.sentence
            if sentence is not None and dataset.script.has(sentence):
                if sentence in dataset.recorded:
                    return False
                text = piece.edited or dataset.script.sentences[sentence]
            else:
                sentence = None
            try:
                self.keep(name, index, text, sentence)
            except LibraryError:
                return False
            return True

    def discard(self, name: str, index: int) -> None:
        with self._lock:
            found, piece = self._open(name, index)
            piece.state = "discarded"
            self._imports.save(name, found)

    def join(self, name: str, index: int) -> None:
        with self._lock:
            found, _ = self._open(name, index)
            following = found.following(index)
            if following is None:
                msg = "there is no later piece to join"
                raise LibraryError(msg)
            check_clip_seconds(found.seconds(index) + found.seconds(following))
            found.join(index, following)
            samples: array.array[int] = array.array("h")
            for part in found.parts(index):
                samples.extend(read_wav(self._imports.piece(name, part))[0])
            write_wav(self._imports.joined(name, index), samples, SAMPLE_RATE)
            self._place(name, found, [index])
            self._imports.save(name, found)

    def separate(self, name: str, index: int) -> None:
        with self._lock:
            found, piece = self._open(name, index)
            parts = found.parts(index)
            if not piece.joined:
                msg = "nothing is joined to this piece"
                raise LibraryError(msg)
            found.separate(index)
            self._place(name, found, parts)
            self._imports.save(name, found)

    def remove(self, name: str) -> None:
        with self._lock:
            self._imports.delete(name)

    def _listener(self) -> Listener:
        if self._hearing.listener is None:
            msg = "speech recognition is not set up, see the README"
            raise LibraryError(msg)
        return self._hearing.listener

    def _open(self, name: str, index: int) -> tuple[Import, Piece]:
        found = self._imports.get(name)
        if not found or not 0 <= index < len(found.pieces):
            msg = "there is no such sentence to review"
            raise LibraryError(msg)
        piece = found.pieces[index]
        if piece.state in ("kept", "joined"):
            msg = "this sentence cannot be changed any more"
            raise LibraryError(msg)
        return found, piece

    def _place(self, name: str, found: Import, indexes: list[int]) -> None:
        dataset = self._datasets.get(name)
        for index in indexes:
            sentence = closest(found.text(index), dataset.script.current(), dataset.recorded)
            found.pieces[index].sentence = sentence

    def _note(self, name: str, source: Path, message: str) -> None:
        self._change(name, source, "cutting", message, [])

    def _change(
        self, name: str, source: Path, status: TrackStatus, message: str, pieces: list[Piece]
    ) -> None:
        with self._lock:
            found = self._imports.get(name)
            track = found.track(source.stem) if found else None
            if not found or not track:
                raise _CancelledError
            track.status, track.message = status, message
            first = len(found.pieces)
            found.pieces.extend(pieces)
            if pieces:
                self._place(name, found, list(range(first, len(found.pieces))))
            if not self._imports.save(name, found):
                raise _CancelledError

    def _cut(self, name: str, source: Path) -> None:
        with contextlib.suppress(_CancelledError):
            try:
                pieces = self._pieces(name, source)
                self._change(name, source, "done" if pieces else "failed", _outcome(pieces), pieces)
            except (LibraryError, AudioError) as error:
                self._change(name, source, "failed", str(error), [])
            except _CancelledError:
                raise
            except Exception as error:
                logging.getLogger(__name__).exception("cutting %s failed", source)
                self._change(name, source, "failed", f"the recording could not be cut: {error}", [])
        source.unlink(missing_ok=True)

    def _pieces(self, name: str, source: Path) -> list[Piece]:
        listener = self._listener()
        converter = self._hearing.converter()
        decoded = source.with_name(_DECODED)
        resampled = source.with_name(_RESAMPLED)
        try:
            self._note(name, source, "Reading the file")
            converter.decode(source, decoded)
            converter.resample(decoded, resampled, SAMPLE_RATE)
            samples, rate, _ = read_wav(resampled)
            seconds = len(samples) / rate
            self._note(name, source, "Listening to it")
            words = listener.words(
                resampled,
                self._datasets.get(name).script.language.code,
                lambda done: self._note(name, source, f"Listening, {min(done / seconds, 1):.0%} heard"),
            )
            pieces = cut(words, seconds)
            entire = whole(words, seconds)
            if seconds <= _LIMITS.max_seconds and (not pieces or self._is_one_passage(name, entire.text)):
                pieces = [entire]
            return self._write_pieces(name, source, samples, pieces)
        finally:
            decoded.unlink(missing_ok=True)
            resampled.unlink(missing_ok=True)

    def _is_one_passage(self, name: str, heard: str) -> bool:
        return closest(self._spoken(name, heard), self._datasets.get(name).script.current(), ()) is not None

    def _spoken(self, name: str, text: str) -> str:
        with contextlib.suppress(LibraryError):
            return spoken(text, self._datasets.get(name).script.language, self._normalizer)
        return text

    def _write_pieces(
        self, name: str, source: Path, samples: array.array[int], pieces: list[Piece]
    ) -> list[Piece]:
        found = self._imports.get(name)
        first = len(found.pieces) if found else 0
        for index, piece in enumerate(pieces):
            if index % _PIECES_BETWEEN_NOTES == 0:
                self._note(name, source, f"Cutting, {index} of {len(pieces)}")
            part = samples[round(piece.start * SAMPLE_RATE) : round(piece.end * SAMPLE_RATE)]
            if not self._imports.add_piece(name, first + index, part, SAMPLE_RATE):
                raise _CancelledError
            piece.track, piece.text = source.stem, self._spoken(name, piece.text)
            if problems := _problems(part, piece.text):
                piece.state, piece.reason = "rejected", explain(problems)
        return pieces


def _problems(samples: array.array[int], text: str) -> list[Reason]:
    stats = measure(samples, SAMPLE_RATE, 1, _LIMITS.silence_dbfs)
    return audio_problems(stats, _LIMITS) or [
        problem
        for problem in text_problems(text, stats.voiced_seconds, _LIMITS)
        if problem is not Reason.UNREAD_DIGITS
    ]


def _outcome(pieces: list[Piece]) -> str:
    usable = sum(piece.state == "todo" for piece in pieces)
    if usable:
        return f"{usable} to check"
    return "nothing in it passed the checks" if pieces else "no usable sentence was found in it"
