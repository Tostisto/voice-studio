import json
import urllib.request
from urllib.error import HTTPError, URLError

from voice_lab.domain.errors import LibraryError, NormalizerRefusedError, NormalizerUnavailableError
from voice_lab.domain.language import LANGUAGES
from voice_lab.domain.listening import SpokenVoice

DEFAULT_API = "http://localhost:5016"

_SPEECH = "/api/speech"
_SYNTHESIS_SECONDS = 300
_NORMALIZING_SECONDS = 30
_LISTENING_SECONDS = 600


def api_error_message(api: str, error: URLError | NormalizerRefusedError | NormalizerUnavailableError) -> str:
    if isinstance(error, HTTPError | NormalizerRefusedError):
        return f"the API at {api} answered {error.code} {error.reason}"
    return (
        f"cannot reach the VoiceStudio API at {api} ({error.reason}).\n"
        "Start it in another terminal:\n"
        "  cd .. && dotnet run --project src/VoiceStudio.Api --launch-profile http"
    )


def _request(base_url: str, path: str, body: dict[str, str] | None, timeout_seconds: float) -> bytes:
    if not base_url.startswith(("http://", "https://")):
        msg = f"not an HTTP address: {base_url}"
        raise ValueError(msg)
    request = urllib.request.Request(  # noqa: S310
        f"{base_url.rstrip('/')}{path}",
        data=None if body is None else json.dumps(body).encode(),
        headers={"Content-Type": "application/json"},
    )
    try:
        with urllib.request.urlopen(request, timeout=timeout_seconds) as response:  # noqa: S310
            content: bytes = response.read()
    except (TimeoutError, ConnectionError) as error:
        msg = str(error) or "timed out"
        raise URLError(msg) from error
    return content


class StudioApiSynthesizer:
    def __init__(self, base_url: str, voice: str) -> None:
        self._base_url = base_url
        self._voice = voice

    def synthesize(self, text: str) -> bytes:
        body = {"text": text, "voice": self._voice}
        return _request(self._base_url, _SPEECH, body, _SYNTHESIS_SECONDS)


class StudioApiNormalizer:
    def __init__(self, base_url: str) -> None:
        self._base_url = base_url

    def normalize(self, text: str) -> str:
        try:
            content = _request(self._base_url, "/api/text/normalize", {"text": text}, _NORMALIZING_SECONDS)
        except HTTPError as error:
            raise NormalizerRefusedError(error.code, str(error.reason)) from error
        except URLError as error:
            raise NormalizerUnavailableError(str(error.reason)) from error
        normalized: str = json.loads(content)["text"]
        return normalized


class StudioApiSpeaker:
    def __init__(self, base_url: str) -> None:
        self._base_url = base_url

    def voices(self) -> list[SpokenVoice]:
        content = self._ask("/api/voices", None)
        found = [
            SpokenVoice(voice["id"], voice["displayName"], voice["language"].partition("-")[0])
            for voice in json.loads(content)
        ]
        return [voice for voice in found if voice.language in LANGUAGES]

    def say(self, voice: str, text: str) -> bytes:
        return self._ask(_SPEECH, {"text": text, "voice": voice})

    def _ask(self, path: str, body: dict[str, str] | None) -> bytes:
        try:
            return _request(self._base_url, path, body, _LISTENING_SECONDS)
        except HTTPError as error:
            msg = f"Voice Studio refused: {error.code} {error.reason}"
            raise LibraryError(msg) from error
        except URLError as error:
            msg = "start Voice Studio: it speaks the voices for this test"
            raise LibraryError(msg) from error
