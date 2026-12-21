import functools
import logging
import os
import threading
from collections.abc import Callable, Sequence
from pathlib import Path

from voice_lab.domain.errors import LibraryError
from voice_lab.domain.segmenting import Word

_DEVICES = {"": "auto", "auto": "auto", "mps": "cpu", "cuda": "cuda", "gpu": "cuda", "cpu": "cpu"}
_LOG = logging.getLogger(__name__)
_NOT_SET_UP = (ImportError, OSError, RuntimeError, ValueError)


def choose_device(cuda_cards: int) -> str:
    wanted = os.environ.get("VOICE_DEVICE", "")
    device = _DEVICES.get(wanted)
    if device is None:
        msg = f"VOICE_DEVICE is {wanted}. It can be auto, mps, cuda or cpu"
        raise LibraryError(msg)
    if device == "cuda" and not cuda_cards:
        _LOG.warning("VOICE_DEVICE is %s, but Whisper cannot use CUDA here. Using the CPU", wanted)
        return "cpu"
    return device


class WhisperTranscriber:
    def __init__(self, *, local_files_only: bool = False) -> None:
        from ctranslate2 import get_cuda_device_count  # noqa: PLC0415
        from faster_whisper import WhisperModel  # noqa: PLC0415

        self._model = WhisperModel(
            "large-v3",
            device=choose_device(get_cuda_device_count()),
            compute_type="int8",
            local_files_only=local_files_only,
        )

    def transcribe(self, wav: Path, language: str) -> str:
        segments, _ = self._model.transcribe(str(wav), language=language)
        return " ".join(segment.text.strip() for segment in segments)

    def words(self, wav: Path, language: str, progress: Callable[[float], None]) -> list[Word]:
        segments, _ = self._model.transcribe(
            str(wav),
            language=language,
            word_timestamps=True,
            vad_filter=True,
            condition_on_previous_text=False,
        )
        found: list[Word] = []
        for segment in segments:
            found.extend(Word(w.start, w.end, w.word) for w in segment.words or [])
            progress(segment.end)
        return found


_loading = threading.Lock()


@functools.cache
def _loaded() -> WhisperTranscriber:
    return WhisperTranscriber(local_files_only=True)


def _installed() -> WhisperTranscriber:
    with _loading:
        return _loaded()


class InstalledWhisper:
    def words(self, wav: Path, language: str, progress: Callable[[float], None]) -> list[Word]:
        try:
            model = _installed()
        except LibraryError:
            raise
        except _NOT_SET_UP as error:
            msg = "speech recognition is not set up, see the README"
            raise LibraryError(msg) from error
        return model.words(wav, language, progress)


def whisper_transcripts(audio: Sequence[Path], language: str) -> list[str] | None:
    try:
        return [_installed().transcribe(path, language) for path in audio]
    except LibraryError as error:
        _LOG.warning("The words were not checked. %s", error)
        return None
    except _NOT_SET_UP:
        return None
