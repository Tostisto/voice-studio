import json
import signal
import subprocess
import sys
import urllib.error
import urllib.request
from pathlib import Path

import pytest

from voice_lab.adapters import web
from voice_lab.application.lab import Lab

from .conftest import new_round
from .wavs import tone, wav


def test_the_page_refuses_other_sites_and_needs_consent(served: str) -> None:
    def status(path: str, headers: dict[str, str], body: bytes | None = None) -> int:
        request = urllib.request.Request(f"http://{served}{path}", data=body, headers=headers)
        try:
            with urllib.request.urlopen(request, timeout=5) as response:  # noqa: S310
                return int(response.status)
        except urllib.error.HTTPError as error:
            return error.code

    ours = {"X-Voice-Lab": "1"}
    assert status("/api/state", {}) == 200
    assert status("/api/state", {"Host": "evil.example"}) == 403
    assert status("/api/train/stop", {}, b"{}") == 403
    assert status("/api/imports/upload?dataset=me&file=a.wav", ours, wav(5)) == 400
    assert status("/audio/rounds/../secret.wav", {}) == 404
    assert status("/", {}) == 404
    assert status("/api/datasets", ours, json.dumps({"name": "a"}).encode()) == 400


def test_a_new_voice_gets_the_language_chosen_on_the_page(lab: Lab, served: str) -> None:
    def add(name: str, **more: str) -> int:
        content = {"name": name, "speaker": "Eve", "text": "Hello.", "consent": True, **more}
        return post(served, "/api/datasets", content)[0]

    assert (add("old"), add("new", language="en"), add("odd", language="xx")) == (200, 200, 400)
    with urllib.request.urlopen(f"http://{served}/api/state", timeout=5) as response:
        found = json.load(response)

    assert {item["id"]: item["language"] for item in found["datasets"]} == {"old": "cs", "new": "en"}
    assert [(item["id"], item["label"]) for item in found["languages"]] == [
        ("cs", "Czech"),
        ("en", "English"),
    ]
    assert "setup-piper-training.sh en" in found["languages"][1]["missing"]
    assert [item.id for item in lab.datasets.listed()] == ["new", "old"]


def test_clips_are_deleted_restored_and_erased_over_the_page(lab: Lab, served: str) -> None:
    lab.recording.add_script("mine", "Test Speaker", "První věta.")
    lab.datasets.add_clip("mine", 0, tone(2, 8000))
    address = f"http://{served}/api/clips/"
    body = json.dumps({"dataset": "mine", "index": 0}).encode()

    def post(action: str) -> tuple[list[int], list[int]]:
        request = urllib.request.Request(address + action, data=body, headers={"X-Voice-Lab": "1"})  # noqa: S310
        with urllib.request.urlopen(request, timeout=5):  # noqa: S310
            found = lab.datasets.listed()[0]
            return found.recorded, found.previous

    assert post("delete") == ([], [0])
    assert post("restore") == ([0], [])
    post("delete")
    assert post("erase") == ([], [])


def test_the_page_gets_a_reason_for_an_error_and_only_training_snapshots(
    lab: Lab, served: str, monkeypatch: pytest.MonkeyPatch
) -> None:
    new_round(lab, "training", voice="mine")
    new_round(lab, "clone", voice="me")

    def state() -> dict[str, list[dict[str, str]]]:
        with urllib.request.urlopen(f"http://{served}/api/state", timeout=5) as response:
            found: dict[str, list[dict[str, str]]] = json.load(response)
            return found

    def disk_error() -> list[dict[str, str]]:
        msg = "the disk is gone"
        raise OSError(msg)

    assert [item["kind"] for item in state()["rounds"]] == ["training"]

    monkeypatch.setattr(lab.rounds, "listed", disk_error)
    with pytest.raises(urllib.error.HTTPError) as failure:
        state()
    assert failure.value.code == 500
    assert "the disk is gone" in json.load(failure.value)["error"]


def test_a_voice_the_page_already_has_is_not_sent_again(lab: Lab, served: str) -> None:
    lab.recording.add_script("mine", "Test Speaker", "První věta.")

    def voice(known: str) -> dict[str, object]:
        with urllib.request.urlopen(f"http://{served}/api/state?known={known}", timeout=5) as response:
            found: dict[str, object] = json.load(response)["datasets"][0]
            return found

    first = voice("")
    assert first["sentences"] == ["První věta."]
    assert voice(f"other,{first['stamp']}") == {"id": "mine", "stamp": first["stamp"]}

    lab.datasets.add_clip("mine", 0, tone(2, 8000))
    changed = voice(str(first["stamp"]))
    assert changed["recorded"] == [0]
    assert changed["stamp"] != first["stamp"]


@pytest.mark.parametrize("wanted", [signal.SIGTERM, signal.SIGHUP])
def test_a_kill_or_a_closed_terminal_ends_the_lab_cleanly(tmp_path: Path, wanted: signal.Signals) -> None:
    start = "import sys; from voice_lab.ui_cli import main; sys.exit(main())"
    command = [sys.executable, "-u", "-c", start, "--port", "0", "--data", str(tmp_path)]
    with subprocess.Popen(command, stdout=subprocess.PIPE, text=True) as process:  # noqa: S603
        assert process.stdout is not None
        assert "Voice Trainer" in process.stdout.readline()
        process.send_signal(wanted)

        assert process.wait(timeout=10) == 0


def post(served: str, path: str, content: object) -> tuple[int, bytes]:
    request = urllib.request.Request(
        f"http://{served}{path}", data=json.dumps(content).encode(), headers={"X-Voice-Lab": "1"}
    )
    try:
        with urllib.request.urlopen(request, timeout=5) as response:  # noqa: S310
            return response.status, response.read()
    except urllib.error.HTTPError as error:
        return error.code, error.read()


INCOMPLETE = (400, b'{"error": "that request is incomplete"}')


def test_a_snapshot_is_rated_over_the_page(lab: Lab, served: str) -> None:
    round_id = new_round(lab, "training", samples=1)

    assert post(served, "/api/rate", {"round": round_id, "sample": 0, "rating": "good"}) == (200, b"{}")
    assert lab.rounds.get(round_id).samples[0].rating == "good"
    assert post(served, "/api/rate", {"round": round_id, "sample": 0}) == INCOMPLETE


@pytest.mark.parametrize(
    ("action", "content", "status", "reply"),
    [
        ("start", {}, 400, "that request is incomplete"),
        ("start", {"name": "mine", "epochs": "x"}, 400, "that request is incomplete"),
        ("start", {"name": "mine"}, 400, "that script does not exist"),
        ("snapshot", {}, 400, "no checkpoint yet: it appears after the first few epochs"),
        ("install", {}, 400, "that request is incomplete"),
        ("install", {"round": "abc"}, 400, "that round does not exist"),
        ("snapshots/delete", {"rounds": "abc"}, 400, "that request is incomplete"),
        ("snapshots/delete", {"rounds": ["abc"]}, 400, "that round does not exist"),
        ("snapshots/delete", {"rounds": []}, 200, None),
        ("stop", {}, 200, None),
        ("dance", {}, 400, "unknown action"),
    ],
)
def test_training_actions_over_the_page(
    served: str, action: str, content: dict[str, str], status: int, reply: str | None
) -> None:
    got, body = post(served, f"/api/train/{action}", content)

    assert (got, json.loads(body).get("error")) == (status, reply)


def test_a_file_that_is_too_large_gets_its_reason(served: str, monkeypatch: pytest.MonkeyPatch) -> None:
    monkeypatch.setattr(web, "_MAX_UPLOAD", 1_000_000)

    status, body = post(served, "/api/imports/upload?dataset=me&file=a.wav", "x" * 20_000_000)

    assert (status, json.loads(body)["error"]) == (413, "send a file of at most 1.5 GB")


def test_a_damaged_file_met_by_an_action_is_the_labs_failure(lab: Lab, served: str) -> None:
    broken = lab.rounds.folder("abc") / "round.json"
    broken.parent.mkdir(parents=True)
    broken.write_text("{")

    status, body = post(served, "/api/rate", {"round": "abc", "sample": 0, "rating": "good"})

    assert status == 500
    assert json.loads(body)["error"].startswith("Voice Trainer failed: ")


@pytest.mark.parametrize(
    ("wanted", "status", "part"),
    [("bytes=2-4", 206, slice(2, 5)), ("bytes=6-", 206, slice(6, None)), ("bytes=999999-", 200, slice(None))],
)
def test_sound_is_sent_in_the_part_asked_for(
    lab: Lab, served: str, wanted: str, status: int, part: slice
) -> None:
    round_id = new_round(lab, "training", samples=1)
    sound = wav(1)
    (lab.rounds.folder(round_id) / "0.wav").write_bytes(sound)
    request = urllib.request.Request(
        f"http://{served}/audio/rounds/{round_id}/0.wav", headers={"Range": wanted}
    )

    with urllib.request.urlopen(request, timeout=5) as response:  # noqa: S310
        assert (response.status, response.read()) == (status, sound[part])
