import hashlib
import importlib.util
import shutil
import threading
from collections.abc import Iterator
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

import pytest

from voice_lab.domain.language import LANGUAGES

SCRIPT = Path(__file__).parent.parent / "training" / "fetch_base.py"
spec = importlib.util.spec_from_file_location("fetch_base", SCRIPT)
assert spec
assert spec.loader
fetch_base = importlib.util.module_from_spec(spec)
spec.loader.exec_module(fetch_base)

CONTENT = bytes(range(256)) * 40


class Shaky(BaseHTTPRequestHandler):
    starts: list[int]

    def do_GET(self) -> None:
        start = int(self.headers["Range"].removeprefix("bytes=").removesuffix("-"))
        self.starts.append(start)
        if start >= len(CONTENT):
            self.send_error(416)
            return
        rest = CONTENT[start:]
        self.send_response(206)
        self.send_header("Content-Length", str(len(rest)))
        self.end_headers()
        self.wfile.write(rest[:1000] if len(self.starts) == 1 else rest)

    def log_message(self, *_: object) -> None:
        pass


@pytest.fixture
def address() -> Iterator[str]:
    Shaky.starts = []
    server = ThreadingHTTPServer(("127.0.0.1", 0), Shaky)
    threading.Thread(target=server.serve_forever, daemon=True).start()
    yield f"http://127.0.0.1:{server.server_port}/base.ckpt"
    server.shutdown()
    server.server_close()


def test_every_language_has_its_own_pinned_base() -> None:
    addresses = [fetch_base.published(language, language.base.checkpoint) for language in LANGUAGES.values()]

    assert addresses[0].endswith("/cs/cs_CZ/jirka/medium/epoch%3D2099-step%3D92400.ckpt")
    assert addresses[1].endswith("/en/en_US/ljspeech/medium/lj-med_1000.ckpt")
    for language in LANGUAGES.values():
        assert len(language.base.revision) == 40
        assert len(language.base.sha256) == 64


def test_a_broken_download_continues_where_it_stopped(tmp_path: Path, address: str) -> None:
    target = tmp_path / "base.ckpt"

    fetch_base.download(address, target, pause_seconds=0)
    fetch_base.download(address, target, pause_seconds=0)

    assert target.read_bytes() == CONTENT
    assert Shaky.starts == [0, 1000, len(CONTENT)]


def test_only_the_published_file_becomes_the_base(tmp_path: Path, address: str) -> None:
    with pytest.raises(SystemExit, match="Run this again"):
        fetch_base.install(tmp_path, address, "0" * 64, shutil.copyfile)
    assert list(tmp_path.iterdir()) == []

    fetch_base.install(tmp_path, address, hashlib.sha256(CONTENT).hexdigest(), shutil.copyfile)

    assert [file.name for file in tmp_path.iterdir()] == ["weights.ckpt"]
