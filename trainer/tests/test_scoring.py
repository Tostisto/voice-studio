import pytest

from voice_lab.domain.scoring import canonical, character_error_rate


def test_canonical_ignores_case_and_punctuation_but_keeps_diacritics() -> None:
    assert canonical("Kůň,  ÚPĚL!") == "kůň úpěl"


def test_identical_text_has_no_errors() -> None:
    assert character_error_rate("Dobrý den.", "dobrý den") == 0


def test_missing_diacritic_counts_as_an_error() -> None:
    assert character_error_rate("kůň", "kun") == pytest.approx(2 / 3)


def test_empty_reference_is_rejected() -> None:
    with pytest.raises(ValueError, match="empty"):
        character_error_rate("...", "text")
