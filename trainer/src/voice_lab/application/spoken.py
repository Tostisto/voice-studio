from voice_lab.application.ports import TextNormalizer
from voice_lab.domain.errors import LibraryError, NormalizerRefusedError, NormalizerUnavailableError
from voice_lab.domain.language import Language
from voice_lab.domain.scoring import has_digits


def spoken(text: str, language: Language, normalizer: TextNormalizer) -> str:
    if not language.numbers_as_words:
        return text
    try:
        return normalizer.normalize(text)
    except NormalizerRefusedError as error:
        msg = f"the voice-studio API refused the text: {error.code} {error.reason}"
        raise LibraryError(msg) from error
    except NormalizerUnavailableError:
        if has_digits(text):
            msg = "start the voice-studio API to read numbers, or write them as words"
            raise LibraryError(msg) from None
        return text
