class LibraryError(ValueError):
    pass


class TrainerError(RuntimeError):
    pass


class NormalizerRefusedError(RuntimeError):
    def __init__(self, code: int, reason: str) -> None:
        super().__init__(f"{code} {reason}")
        self.code = code
        self.reason = reason


class NormalizerUnavailableError(RuntimeError):
    def __init__(self, reason: str) -> None:
        super().__init__(reason)
        self.reason = reason


class AudioError(RuntimeError):
    pass
