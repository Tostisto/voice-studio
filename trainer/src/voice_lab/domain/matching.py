from collections.abc import Collection, Sequence

from voice_lab.domain.scoring import canonical, character_error_rate

_MOST_DIFFERENT = 0.35
_CANDIDATES = 5


def closest(heard: str, sentences: Sequence[str], recorded: Collection[int]) -> int | None:
    words = set(canonical(heard).split())
    shared = []
    for index, sentence in enumerate(sentences):
        own = set(canonical(sentence).split())
        if common := len(words & own):
            shared.append((-common / len(words | own), index in recorded, index))
    matches = [
        (difference, index in recorded, index)
        for _, _, index in sorted(shared)[:_CANDIDATES]
        if (difference := character_error_rate(sentences[index], heard)) <= _MOST_DIFFERENT
    ]
    return min(matches)[2] if matches else None
