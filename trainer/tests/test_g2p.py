import pytest

from voice_lab.domain.g2p import phonemize


@pytest.mark.parametrize(
    ("text", "ipa"),
    [
        ("chata", "xata"),
        ("děti", "ɟɛcɪ"),
        ("město", "mɲɛsto"),
        ("běh", "bjɛx"),
        ("led", "lɛt"),
        ("kdo", "ɡdo"),
        ("tři", "tr̝̊ɪ"),
        ("dřevo", "dr̝ɛvo"),
        ("v poli", "fpolɪ"),
        ("v domě", "vdomɲɛ"),
        ("politika", "polɪtɪka"),
        ("tvůj", "tvuːj"),
        ("prosba", "prozba"),
        ("dub, les.", "dup, lɛs."),
    ],
)
def test_czech_pronunciation_rules(text: str, ipa: str) -> None:
    assert phonemize(text) == ipa
