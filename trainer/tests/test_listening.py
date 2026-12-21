from collections.abc import Iterator
from dataclasses import replace
from pathlib import Path

import pytest

from voice_lab.adapters.storage.listening import ListeningFiles
from voice_lab.adapters.web_views import listening as listening_view
from voice_lab.application.lab import Lab
from voice_lab.application.listening import Listening
from voice_lab.composition import build_lab
from voice_lab.domain.errors import LibraryError
from voice_lab.domain.listening import (
    Choice,
    Contestant,
    ListeningTest,
    SpokenVoice,
    next_pair,
    strengths,
    times_heard,
)

from .conftest import plain_setup, wait_until
from .wavs import tone


def test_the_preferred_voice_ranks_first() -> None:
    choices = [Choice(0, 1, 1), Choice(1, 2, 1), Choice(2, 0, 0), Choice(1, 0, 0)]

    first, second, third = strengths(3, choices)

    assert first > second > third


def test_every_voice_is_heard_about_as_often() -> None:
    choices: list[Choice] = []
    for _ in range(30):
        pair = next_pair(6, 4, choices)
        assert pair.first != pair.second
        assert 0 <= pair.sentence < 4
        choices.append(Choice(pair.first, pair.second, 0.5))

    heard = times_heard(6, choices)
    assert max(heard) - min(heard) <= 1


class Studio:
    def voices(self) -> list[SpokenVoice]:
        czech = [
            SpokenVoice(*known, "cs") for known in (("a", "Alfa"), ("b", "Bravo"), ("mute", "Silent one"))
        ]
        return [*czech, SpokenVoice("c", "Charlie", "en"), SpokenVoice("d", "Delta", "en")]

    def say(self, voice: str, text: str) -> bytes:
        assert text
        level = 2000 if voice == "a" else 12000
        if voice == "mute":
            msg = "that voice could not speak"
            raise LibraryError(msg)
        return tone(1, level)


@pytest.fixture
def lab(tmp_path: Path) -> Iterator[Lab]:
    made = build_lab(replace(plain_setup(tmp_path), speaker=Studio()))
    yield made
    made.close()


def prepared(lab: Lab) -> ListeningTest:
    def made() -> bool:
        test = lab.listening.test()
        return test is not None and test.status != "making"

    wait_until(made, "the test was prepared")
    test = lab.listening.test()
    assert test is not None
    return test


def test_deleting_a_voice_removes_the_test_it_is_in(tmp_path: Path) -> None:
    files = ListeningFiles(tmp_path)
    listening = Listening(files, None)
    files.save(ListeningTest("ready", "", ["Věta."], [Contestant("cs_CZ-jana-medium", "Jana", [])], []))

    listening.forget("petr")
    assert listening.test() is not None

    listening.forget("jana")
    assert listening.test() is None


def test_a_voice_that_cannot_speak_is_left_out_and_names_stay_hidden(lab: Lab) -> None:
    lab.listening.start(["a", "b", "mute"], ["První věta.", "  ", "Druhá věta."])

    test = prepared(lab)
    assert test.status == "ready"
    assert [c.name for c in test.contestants] == ["Alfa", "Bravo"]
    assert "Silent one" in test.message

    shown = str(listening_view(lab, reveal=False))
    assert "Alfa" not in shown
    assert "Bravo" not in shown

    lab.listening.choose(0, "first")
    with pytest.raises(LibraryError, match="already been answered"):
        lab.listening.choose(0, "second")
    assert len(lab.listening.ranking()) == 2


@pytest.mark.parametrize(
    ("voices", "sentences"), [(["a"], ["Věta."]), (["a", "nobody"], ["Věta."]), (["a", "b"], [" "])]
)
def test_a_test_needs_two_voices_and_a_sentence(lab: Lab, voices: list[str], sentences: list[str]) -> None:
    with pytest.raises(LibraryError):
        lab.listening.start(voices, sentences)


def test_a_test_is_in_one_language(lab: Lab) -> None:
    with pytest.raises(LibraryError, match="speak the same language"):
        lab.listening.start(["a", "c"], ["Hello."])

    lab.listening.start(["c", "d"], ["Hello."])

    assert prepared(lab).language == "en"


def test_quiet_and_loud_voices_are_played_at_one_loudness(lab: Lab) -> None:
    lab.listening.start(["a", "b"], ["Věta."])

    files = [c.files[0] for c in prepared(lab).contestants]

    quiet, loud = (lab.listening.audio(file).read_bytes() for file in files)
    assert quiet == loud
