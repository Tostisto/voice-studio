import sys
from pathlib import Path

LAB = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(LAB / "src"))

from voice_lab.domain.language import LANGUAGES  # noqa: E402

ARGUMENTS = 3


def main() -> None:
    if len(sys.argv) != ARGUMENTS or sys.argv[1] not in LANGUAGES:
        sys.exit(f"The language can be {' or '.join(LANGUAGES)}")
    language = LANGUAGES[sys.argv[1]]
    facts = {
        "locale": language.locale,
        "espeak-voice": language.espeak_voice,
        "base-folder": language.base.folder,
        "base-source": language.base.source,
        "base-credit": language.base.credit,
    }
    print(facts[sys.argv[2]])


if __name__ == "__main__":
    main()
