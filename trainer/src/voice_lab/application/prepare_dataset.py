import tempfile
import wave
from collections.abc import Sequence
from dataclasses import dataclass
from pathlib import Path

from voice_lab.application.ports import AudioConverter, TextNormalizer, Transcriber
from voice_lab.application.wav import read_wav
from voice_lab.domain.dataset import (
    CLIPS_FOLDER,
    SAMPLE_RATE,
    AudioStats,
    Limits,
    PreparedClip,
    Reason,
    Rejection,
    SourceClip,
    audio_problems,
    clean_text,
    measure,
    safe_id,
    text_problems,
)
from voice_lab.domain.language import CZECH, Language
from voice_lab.domain.scoring import canonical, character_error_rate


@dataclass(frozen=True, slots=True)
class DatasetTools:
    converter: AudioConverter
    normalizer: TextNormalizer
    transcriber: Transcriber | None = None
    language: Language = CZECH


@dataclass(frozen=True, slots=True)
class Preparation:
    accepted: list[PreparedClip]
    rejected: list[Rejection]


def prepare_clips(
    clips: Sequence[SourceClip],
    root: Path,
    output: Path,
    tools: DatasetTools,
    limits: Limits,
) -> Preparation:
    wavs = output / CLIPS_FOLDER
    wavs.mkdir(parents=True, exist_ok=True)
    accepted: list[PreparedClip] = []
    rejected: list[Rejection] = []
    seen: set[str] = set()
    with tempfile.TemporaryDirectory() as temporary:
        preparer = _Preparer(root.resolve(), Path(temporary) / "decoded.wav", tools, limits)
        for clip in clips:
            name = safe_id(clip.id)
            if not name or name.casefold() in seen:
                rejected.append(Rejection(clip.id, (Reason.DUPLICATE_ID,)))
                continue
            seen.add(name.casefold())
            target = wavs / f"{name}.wav"
            try:
                accepted.append(preparer.prepare(clip, name, target))
            except _RejectedError as error:
                target.unlink(missing_ok=True)
                rejected.append(Rejection(name, error.reasons, error.detail))
    return Preparation(accepted, rejected)


class _RejectedError(Exception):
    def __init__(self, *reasons: Reason, detail: str = "") -> None:
        super().__init__(reasons, detail)
        self.reasons = reasons
        self.detail = detail


@dataclass(frozen=True, slots=True)
class _Preparer:
    root: Path
    decoded: Path
    tools: DatasetTools
    limits: Limits

    def prepare(self, clip: SourceClip, name: str, target: Path) -> PreparedClip:
        audio = self._contained(clip.audio)
        text = clean_text(clip.text)
        if not canonical(text):
            raise _RejectedError(Reason.EMPTY_TEXT)
        stats = self._inspect(audio)
        spoken = self._spoken(text, stats)
        self._resample(target)
        self._verify(spoken, target)
        return PreparedClip(name, text, spoken, stats.seconds)

    def _contained(self, path: Path) -> Path:
        audio = path.resolve()
        if not audio.is_relative_to(self.root):
            raise _RejectedError(Reason.UNSAFE_PATH)
        if not audio.is_file():
            raise _RejectedError(Reason.MISSING_AUDIO)
        return audio

    def _inspect(self, audio: Path) -> AudioStats:
        self.decoded.unlink(missing_ok=True)
        try:
            self.tools.converter.decode(audio, self.decoded)
            stats = measure(*read_wav(self.decoded), self.limits.silence_dbfs)
        except (RuntimeError, OSError, EOFError, wave.Error) as error:
            raise _RejectedError(Reason.UNREADABLE_AUDIO, detail=str(error)) from error
        problems = audio_problems(stats, self.limits)
        if problems:
            detail = (
                f"{stats.seconds:.2f} s, {stats.sample_rate} Hz, "
                f"clipped {stats.clipped_fraction:.4f}, silent {stats.silent_fraction:.2f}"
            )
            raise _RejectedError(*problems, detail=detail)
        return stats

    def _normalize(self, text: str) -> str:
        if not self.tools.language.numbers_as_words:
            return text
        try:
            return self.tools.normalizer.normalize(text)
        except ValueError as error:
            raise _RejectedError(Reason.NORMALISATION_FAILED, detail=str(error)) from error

    def _spoken(self, text: str, stats: AudioStats) -> str:
        spoken = clean_text(self._normalize(text))
        problems = [
            problem
            for problem in text_problems(spoken, stats.voiced_seconds, self.limits)
            if self.tools.language.numbers_as_words or problem is not Reason.UNREAD_DIGITS
        ]
        if problems:
            raise _RejectedError(*problems, detail=f"{stats.voiced_seconds:.2f} s: {spoken}")
        return spoken

    def _resample(self, target: Path) -> None:
        try:
            self.tools.converter.resample(self.decoded, target, SAMPLE_RATE)
        except (RuntimeError, OSError, wave.Error) as error:
            raise _RejectedError(Reason.UNREADABLE_AUDIO, detail=str(error)) from error

    def _verify(self, spoken: str, target: Path) -> None:
        if self.tools.transcriber is None:
            return
        heard = self._normalize(self.tools.transcriber.transcribe(target, self.tools.language.code))
        if not self.tools.language.can_compare(spoken, heard):
            return
        mismatch = character_error_rate(spoken, heard)
        if mismatch > self.limits.max_mismatch:
            raise _RejectedError(Reason.TRANSCRIPT_MISMATCH, detail=f"{mismatch:.2f}: heard {heard}")
