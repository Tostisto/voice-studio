import re
import unicodedata
from collections.abc import Sequence

_LETTERS = {
    "a": "a",
    "á": "aː",
    "e": "ɛ",
    "é": "ɛː",
    "i": "ɪ",
    "í": "iː",
    "y": "ɪ",
    "ý": "iː",
    "o": "o",
    "ó": "oː",
    "u": "u",
    "ú": "uː",
    "ů": "uː",
    "b": "b",
    "c": "ts",
    "č": "tʃ",
    "d": "d",
    "ď": "ɟ",
    "f": "f",
    "g": "ɡ",
    "h": "ɦ",
    "j": "j",
    "k": "k",
    "l": "l",
    "m": "m",
    "n": "n",
    "ň": "ɲ",
    "p": "p",
    "r": "r",
    "ř": "r̝",
    "s": "s",
    "š": "ʃ",
    "t": "t",
    "ť": "c",
    "v": "v",
    "w": "v",
    "z": "z",
    "ž": "ʒ",
}
_TWO_SOUNDS = {"x": ("k", "s"), "q": ("k", "v")}
_DIGRAPHS = {"ch": "x", "dz": "dz", "dž": "dʒ", "ou": "oʊ", "au": "aʊ", "eu": "ɛʊ"}
_SOFTENED = {"d": "ɟ", "t": "c", "n": "ɲ"}
_GLIDES = {"b": "j", "p": "j", "v": "j", "f": "j", "m": "ɲ"}
_VOICED_TO_VOICELESS = {
    "b": "p",
    "d": "t",
    "ɟ": "c",
    "ɡ": "k",
    "v": "f",
    "z": "s",
    "ʒ": "ʃ",
    "ɦ": "x",
    "dz": "ts",
    "dʒ": "tʃ",
    "r̝": "r̝̊",
}
_VOICELESS_TO_VOICED = {
    "p": "b",
    "t": "d",
    "c": "ɟ",
    "k": "ɡ",
    "f": "v",
    "s": "z",
    "ʃ": "ʒ",
    "x": "ɣ",
    "ts": "dz",
    "tʃ": "dʒ",
}
_VOICELESS = frozenset(_VOICELESS_TO_VOICED)
_HARD_STEMS = re.compile(
    r"^(?:anti|dikt|dipl|dis(?!k)|disk|dirig|divi|elektroni|energeti|etik|fyzi|gymnasti|informati|"
    r"klini|komuni|kritik|matemati|medici|moderni|monito|optik|organi|panik|politi|prakti|roman|"
    r"sympati|taktik|technik|technic|tenis|textil|titul|tradi|univer)"
)
_ONE_SOUND_PREPOSITIONS = {"k", "s", "v", "z"}


def _sounds(word: str) -> list[str]:
    hard = _HARD_STEMS.match(word) is not None
    sounds: list[str] = []
    position = 0
    while position < len(word):
        pair = word[position : position + 2]
        if pair in _DIGRAPHS:
            sounds.append(_DIGRAPHS[pair])
            position += 2
        else:
            previous = word[position - 1 : position]
            sounds.extend(_letter_sounds(pair[0], previous, pair[1:], hard=hard))
            position += 1
    return sounds


def _letter_sounds(letter: str, previous: str, following: str, *, hard: bool) -> Sequence[str]:
    softens = following == "ě" or (following in ("i", "í") and not hard)
    if softens and letter in _SOFTENED:
        return (_SOFTENED[letter],)
    if letter == "ě":
        return (_GLIDES[previous], "ɛ") if previous in _GLIDES else ("ɛ",)
    if letter in _TWO_SOUNDS:
        return _TWO_SOUNDS[letter]
    return (_LETTERS[letter],) if letter in _LETTERS else ()


def _is_obstruent(sound: str) -> bool:
    return sound in _VOICED_TO_VOICELESS or sound in _VOICELESS


def _assimilate(sounds: list[str]) -> list[str]:
    result = list(sounds)
    voiced: bool | None = False
    for index in range(len(result) - 1, -1, -1):
        sound = result[index]
        if sound == " ":
            continue
        if not _is_obstruent(sound):
            voiced = None
            continue
        if voiced is True:
            result[index] = _VOICELESS_TO_VOICED.get(sound, sound)
        elif voiced is False:
            result[index] = _VOICED_TO_VOICELESS.get(sound, sound)
        if sound not in ("v", "r̝"):
            voiced = result[index] not in _VOICELESS
    for index in range(1, len(result)):
        if result[index] == "r̝" and result[index - 1] in _VOICELESS:
            result[index] = "r̝̊"
    return result


def phonemize(text: str) -> str:
    cleaned = unicodedata.normalize("NFC", text).lower()
    phrases: list[str] = []
    for part in re.split(r"([.,;:!?…]+)", cleaned):
        words = re.findall(r"[^\W\d_]+", part)
        if not words:
            if part.strip() and phrases:
                phrases[-1] += part.strip()
            continue
        sounds: list[str] = []
        for number, word in enumerate(words):
            sounds.extend(_sounds(word))
            if number < len(words) - 1 and word not in _ONE_SOUND_PREPOSITIONS:
                sounds.append(" ")
        phrases.append("".join(_assimilate(sounds)))
    return " ".join(phrases)
