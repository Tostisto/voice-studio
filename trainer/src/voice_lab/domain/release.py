from collections.abc import Mapping
from dataclasses import dataclass

from voice_lab.domain.language import Language

FOLDER_PREFIX = "vits-piper-"


def voice_folder(name: str, language: Language) -> str:
    return f"{FOLDER_PREFIX}{studio_id(name, language)}"


def studio_id(name: str, language: Language) -> str:
    return f"{language.locale}-{name}-medium"


def language_code(voice: str) -> str:
    return voice.partition("_")[0]


@dataclass(frozen=True, slots=True)
class Release:
    name: str
    language: Language
    version: int
    speaker: str
    consent_given: str
    takes: int
    seconds: int
    pronunciations: Mapping[str, str]
    base: str = ""


def describe(manifest: Mapping[str, object], release: Release) -> dict[str, object]:
    stock = release.language.base.source
    return {
        **manifest,
        "name": release.name,
        "version": release.version,
        "pronunciations": dict(release.pronunciations),
        "provenance": {
            "base": f"the trained voice {release.base}, itself from {stock}" if release.base else stock,
            "takes": release.takes,
            "secondsRecorded": release.seconds,
        },
        "rights": {
            "speaker": release.speaker,
            "consent": release.consent_given,
            "commercialUse": False,
        },
    }
