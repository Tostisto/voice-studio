import io
import wave


def _mono(rate: int, frames: bytes) -> bytes:
    buffer = io.BytesIO()
    with wave.open(buffer, "wb") as writer:
        writer.setparams((1, 2, rate, 0, "NONE", "NONE"))
        writer.writeframes(frames)
    return buffer.getvalue()


def wav(seconds: float) -> bytes:
    return _mono(8000, b"\0\0" * int(8000 * seconds))


def tone(seconds: float, level: int) -> bytes:
    frame = level.to_bytes(2, "little", signed=True) + (-level).to_bytes(2, "little", signed=True)
    return _mono(22050, frame * int(11025 * seconds))
