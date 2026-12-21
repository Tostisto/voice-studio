import csv
import json
from email.message import Message
from pathlib import Path
from urllib.error import HTTPError

import pytest

from voice_lab import cli

from .wavs import wav


def test_an_empty_sentences_file_is_explained_without_a_traceback(
    tmp_path: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    empty = tmp_path / "empty.jsonl"
    empty.write_text("", encoding="utf-8")

    assert cli.main(["--sentences", str(empty), "--out", str(tmp_path)]) == 2
    assert "no sentences" in capsys.readouterr().err


def test_unreachable_api_is_explained_without_a_traceback(
    tmp_path: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    exit_code = cli.main(["--api", "http://127.0.0.1:9", "--text", "Ahoj", "--out", str(tmp_path)])

    assert exit_code == 2
    assert "Start it in another terminal" in capsys.readouterr().err


API_ERROR = HTTPError("http://api/api/speech", 404, "Not Found", Message(), None)


@pytest.mark.parametrize(
    ("failure", "message"),
    [(API_ERROR, "answered 404 Not Found"), (ValueError("not a WAV file"), "not a WAV file")],
)
def test_a_failed_sentence_keeps_the_results_before_it(
    tmp_path: Path,
    monkeypatch: pytest.MonkeyPatch,
    capsys: pytest.CaptureFixture[str],
    failure: Exception,
    message: str,
) -> None:
    class FailsOnTheThird:
        def __init__(self, _base_url: str, _voice: str) -> None:
            pass

        def synthesize(self, text: str) -> bytes:
            if text == "three":
                raise failure
            return wav(1)

    sentences = tmp_path / "sentences.jsonl"
    rows = [{"id": t, "category": "c", "text": t, "spoken": t} for t in ("one", "two", "three")]
    sentences.write_text("".join(f"{json.dumps(row)}\n" for row in rows), encoding="utf-8")
    monkeypatch.setattr(cli, "StudioApiSynthesizer", FailsOnTheThird)

    exit_code = cli.main(["--sentences", str(sentences), "--out", str(tmp_path), "--voice", "v"])

    assert exit_code == 2
    error = capsys.readouterr().err
    assert message in error
    assert "Start it in another terminal" not in error
    with (tmp_path / "v" / "results.csv").open(encoding="utf-8") as file:
        assert [row["sentence_id"] for row in csv.DictReader(file)] == ["one", "two"]
