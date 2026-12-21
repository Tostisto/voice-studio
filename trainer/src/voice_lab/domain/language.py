from dataclasses import dataclass

from voice_lab.domain.errors import LibraryError
from voice_lab.domain.scoring import has_digits


@dataclass(frozen=True, slots=True)
class BaseVoice:
    name: str
    source: str
    credit: str
    revision: str
    checkpoint: str
    sha256: str

    @property
    def folder(self) -> str:
        return f"{self.name}-medium"


@dataclass(frozen=True, slots=True)
class Language:
    code: str
    name: str
    locale: str
    espeak_voice: str
    numbers_as_words: bool
    base: BaseVoice
    test_sentences: tuple[str, ...]

    def can_compare(self, expected: str, heard: str) -> bool:
        return self.numbers_as_words or has_digits(expected) == has_digits(heard)


CZECH = Language(
    code="cs",
    name="Czech",
    locale="cs_CZ",
    espeak_voice="cs",
    numbers_as_words=True,
    base=BaseVoice(
        name="jirka",
        source="rhasspy/piper-checkpoints cs_CZ jirka medium (dataset CC0 per its card, fine-tuned from "
        "en_US hifi_tts_92: Hi-Fi TTS data, CC BY 4.0, credit required)",
        credit="base model trained on Hi-Fi TTS (reader 92, Cori Samuel), CC BY 4.0, "
        "via rhasspy/piper-checkpoints",
        revision="bcaab0ac11eeae422d699b123bf1d5793394e91d",
        checkpoint="epoch=2099-step=92400.ckpt",
        sha256="8685a93a6d8d3439b9e71b42307d43e6e59b93eacb5b1087c8e1a170ce449ad2",
    ),
    test_sentences=(
        "Dobrý den, vítejte u našeho pořadu.",
        "Řekl, že přijde zítra ráno, ale nepřišel.",
        "Tři sta třiatřicet stříbrných křepelek přeletělo přes střechy.",
        "Můžete mi prosím říct, kudy se dostanu na nádraží?",
        "To je opravdu skvělá zpráva, moc vám gratuluji!",
        "Strýc Ctirad šel do čtvrtého patra pro čtyři židle.",
    ),
)

ENGLISH = Language(
    code="en",
    name="English",
    locale="en_US",
    espeak_voice="en-us",
    numbers_as_words=False,
    base=BaseVoice(
        name="ljspeech",
        source="rhasspy/piper-checkpoints en_US ljspeech medium (LJ Speech dataset, public domain, trained "
        "from scratch by Bryce Beattie per its card)",
        credit="base model trained by Bryce Beattie on LJ Speech (read by Linda Johnson, LibriVox), "
        "public domain, via rhasspy/piper-checkpoints",
        revision="b18a8fea65d1e6b6519648456cabeff5d76ab8de",
        checkpoint="lj-med_1000.ckpt",
        sha256="dcf2449bdbdaad09256a08dfac211c59f6b36ce8d3f244fd844a9eb1d7384c7c",
    ),
    test_sentences=(
        "Hello, and welcome to our show.",
        "He said he would come tomorrow morning, but he never did.",
        "The weather up north is rather rough, though they thought otherwise.",
        "Could you please tell me how to get to the station?",
        "That is wonderful news, congratulations!",
        "George usually chose the large yellow jug with the strange shape.",
    ),
)

LANGUAGES = {language.code: language for language in (CZECH, ENGLISH)}


def language_of(code: str) -> Language:
    language = LANGUAGES.get(code)
    if language is None:
        msg = f"choose one of these languages: {', '.join(LANGUAGES)}"
        raise LibraryError(msg)
    return language
