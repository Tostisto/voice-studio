import json
import socket
import threading

import pytest

from voice_lab.adapters import studio_api
from voice_lab.adapters.studio_api import StudioApiNormalizer, StudioApiSpeaker
from voice_lab.domain.errors import NormalizerUnavailableError


def test_only_voices_of_the_languages_it_can_test_are_listed(monkeypatch: pytest.MonkeyPatch) -> None:
    voices = [
        {"id": tag, "displayName": tag.upper(), "language": tag} for tag in ("cs-CZ", "en", "en-US", "de-DE")
    ]
    monkeypatch.setattr(studio_api, "_request", lambda *_: json.dumps(voices).encode())

    found = StudioApiSpeaker("http://studio").voices()

    assert [(voice.id, voice.language) for voice in found] == [("cs-CZ", "cs"), ("en", "en"), ("en-US", "en")]


def test_a_studio_that_hangs_up_counts_as_unavailable() -> None:
    with socket.create_server(("127.0.0.1", 0)) as server:

        def hang_up() -> None:
            connection, _ = server.accept()
            with connection:
                connection.recv(4096)

        threading.Thread(target=hang_up, daemon=True).start()
        port = server.getsockname()[1]

        with pytest.raises(NormalizerUnavailableError):
            StudioApiNormalizer(f"http://127.0.0.1:{port}").normalize("Ahoj")
