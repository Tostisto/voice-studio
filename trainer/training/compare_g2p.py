import sys
from pathlib import Path

LAB = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(LAB / "src"))

from piper.phonemize_espeak import EspeakPhonemizer  # noqa: E402
from voice_lab.domain.g2p import phonemize  # noqa: E402
from voice_lab.domain.scoring import character_error_rate  # noqa: E402

NOTATION = str.maketrans({"ɛ": "e", "ɪ": "i", "ɦ": "h", "ʲ": "", "ŋ": "n", "ɱ": "m"})


def plain(ipa: str) -> str:
    return "".join(c for c in ipa if c not in "ˈˌ͡.,;:!?…- ").translate(NOTATION)


def main() -> None:
    espeak = EspeakPhonemizer()
    sentences = [line for line in Path(sys.argv[1]).read_text(encoding="utf-8").splitlines() if line]
    total = 0.0
    exact = 0
    worst = []
    for sentence in sentences:
        theirs = plain("".join("".join(part) for part in espeak.phonemize("cs", sentence)))
        ours = plain(phonemize(sentence))
        rate = character_error_rate(theirs, ours)
        total += rate
        exact += theirs == ours
        worst.append((rate, sentence, theirs, ours))
    print(f"{len(sentences)} sentences, {exact} identical, mean difference {total / len(sentences):.1%}")
    for rate, sentence, theirs, ours in sorted(worst, reverse=True)[:8]:
        print(f"{rate:.1%}  {sentence}\n   espeak {theirs}\n   ours   {ours}")


if __name__ == "__main__":
    main()
