import json
import logging
import re
from collections.abc import Callable, Mapping
from dataclasses import asdict
from http import HTTPStatus
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from typing import Any
from urllib.parse import parse_qs, urlsplit

from voice_lab.adapters.web_actions import IncompleteRequestError, act, preview, text, upload
from voice_lab.adapters.web_views import imported, listening, state
from voice_lab.application.lab import Lab
from voice_lab.domain.errors import LibraryError, TrainerError

_RANGE = re.compile(r"bytes=(\d+)-(\d*)")
_WAV = "audio/wav"
_AUDIO = re.compile(r"/audio/(rounds|datasets|imports|listening)/([a-z0-9_]+)/([a-z0-9_]+\.wav)")
_MAX_BODY = 30_000_000
_MAX_UPLOAD = 1_500_000_000
_CHUNK = 1 << 20


def _query(line: str) -> dict[str, str]:
    return {key: values[0] for key, values in parse_qs(line).items()}


def _audio(lab: Lab, kind: str, name: str, file: str) -> Path:
    if kind == "listening":
        return lab.listening.audio(file)
    homes = {
        "rounds": lab.rounds.audio,
        "datasets": lab.datasets.audio,
        "imports": lab.transcribing.audio,
    }
    return homes[kind](name, file)


class Server(ThreadingHTTPServer):
    daemon_threads = True

    def __init__(self, port: int, lab: Lab) -> None:
        self.lab = lab
        super().__init__(("127.0.0.1", port), _Handler)


class _Handler(BaseHTTPRequestHandler):
    server: Server

    def log_message(self, format: str, *args: Any) -> None:  # noqa: A002, ANN401
        ...

    def _local(self) -> bool:
        port = self.server.server_port
        return self.headers.get("Host") in (f"127.0.0.1:{port}", f"localhost:{port}")

    def _send(
        self, status: HTTPStatus, body: bytes, content_type: str, extra: dict[str, str] | None = None
    ) -> None:
        self.send_response(status)
        self.send_header("Content-Type", content_type)
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", "no-store")
        self.send_header("X-Content-Type-Options", "nosniff")
        for key, value in (extra or {}).items():
            self.send_header(key, value)
        self.end_headers()
        self.wfile.write(body)

    def _json(self, content: Mapping[str, object], status: HTTPStatus = HTTPStatus.OK) -> None:
        self._send(status, json.dumps(content, ensure_ascii=False).encode(), "application/json")

    def _refuse(self, reason: str, status: HTTPStatus) -> None:
        self._json({"error": reason}, status)

    def _file(self, path: Path) -> None:
        if not path.is_file():
            self._refuse("not found", HTTPStatus.NOT_FOUND)
            return
        content = path.read_bytes()
        part = _RANGE.fullmatch(self.headers.get("Range", ""))
        first = int(part[1]) if part else 0
        if part is None or first >= len(content):
            self._send(HTTPStatus.OK, content, _WAV, {"Accept-Ranges": "bytes"})
            return
        last = min(int(part[2] or len(content)), len(content) - 1)
        where = {"Accept-Ranges": "bytes", "Content-Range": f"bytes {first}-{last}/{len(content)}"}
        self._send(HTTPStatus.PARTIAL_CONTENT, content[first : last + 1], _WAV, where)

    def do_GET(self) -> None:
        self._answer(self._get)

    def do_POST(self) -> None:
        self._answer(self._post)

    def _answer(self, handle: Callable[[], None]) -> None:
        try:
            handle()
        except IncompleteRequestError:
            self._refuse("that request is incomplete", HTTPStatus.BAD_REQUEST)
        except (LibraryError, TrainerError) as error:
            self._refuse(str(error), HTTPStatus.BAD_REQUEST)
        except ConnectionError:
            pass
        except Exception as error:
            logging.getLogger(__name__).exception("%s failed", self.path)
            self._refuse(f"Voice Trainer failed: {error}", HTTPStatus.INTERNAL_SERVER_ERROR)

    def _get(self) -> None:
        if not self._local():
            self._refuse("local only", HTTPStatus.FORBIDDEN)
            return
        url = urlsplit(self.path)
        path, query = url.path, _query(url.query)
        lab = self.server.lab
        if path == "/api/state":
            self._json(state(lab, query.get("known", "").split(",")))
        elif path == "/api/listening":
            self._json(listening(lab, reveal="reveal" in query))
        elif path == "/api/listening/voices":
            self._json({"voices": [asdict(voice) for voice in lab.listening.voices()]})
        elif path == "/api/imports":
            self._json({"import": imported(lab, query.get("dataset", ""))})
        elif path == "/api/models/package":
            complete = query.get("kind") != "voice"
            self._download(*lab.models.package(query.get("id", ""), complete=complete))
        elif path == "/api/package":
            self._download(*lab.releases.package(query.get("round", "")))
        elif found := _AUDIO.fullmatch(path):
            self._file(_audio(lab, *found.groups()))
        else:
            self._refuse("not found", HTTPStatus.NOT_FOUND)

    def _download(self, name: str, content: bytes) -> None:
        disposition = f'attachment; filename="{name}"'
        self._send(HTTPStatus.OK, content, "application/zip", {"Content-Disposition": disposition})

    def _post(self) -> None:
        if not self._local() or self.headers.get("X-Voice-Lab") != "1":
            self._refuse("local only", HTTPStatus.FORBIDDEN)
            return
        length = int(self.headers.get("Content-Length") or 0)
        url = urlsplit(self.path)
        query = _query(url.query)
        if url.path == "/api/imports/upload":
            self._receive(query, length)
            return
        if length > _MAX_BODY:
            self._discard(length)
            self._refuse("too large", HTTPStatus.REQUEST_ENTITY_TOO_LARGE)
            return
        body = self.rfile.read(length)
        lab = self.server.lab
        if url.path == "/api/models/speak":
            self._send(HTTPStatus.OK, preview(lab, body), _WAV)
        elif url.path == "/api/clips":
            self._json(upload(lab, query, body))
        else:
            self._json(act(lab, url.path, body))

    def _receive(self, query: dict[str, str], length: int) -> None:
        if not 0 < length <= _MAX_UPLOAD:
            self._discard(length)
            self._refuse("send a file of at most 1.5 GB", HTTPStatus.REQUEST_ENTITY_TOO_LARGE)
            return
        dataset, file = text(query, "dataset"), text(query, "file")
        transcribing = self.server.lab.transcribing
        try:
            target = transcribing.begin(dataset, file)
        except LibraryError:
            self._discard(length)
            raise
        try:
            self._write(target, length)
        except BaseException:
            transcribing.drop(dataset, target)
            raise
        transcribing.cut_up(dataset, target)
        self._json({})

    def _discard(self, length: int) -> None:
        while length and (chunk := self.rfile.read(min(length, _CHUNK))):
            length -= len(chunk)

    def _write(self, target: Path, length: int) -> None:
        with target.open("wb") as file:
            while length:
                chunk = self.rfile.read(min(length, _CHUNK))
                if not chunk:
                    raise ConnectionError
                file.write(chunk)
                length -= len(chunk)
