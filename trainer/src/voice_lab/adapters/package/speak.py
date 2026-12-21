"""Reads text aloud with the voice in this folder, on any computer.

pip install sherpa-onnx
python speak.py "Your sentence." hello.wav
"""

import json
import re
import sys
import wave
from array import array
from pathlib import Path

import sherpa_onnx

HERE = Path(__file__).resolve().parent


def main() -> None:
    if len(sys.argv) not in (2, 3):
        sys.exit(__doc__)
    text, out = sys.argv[1], sys.argv[2] if len(sys.argv) == 3 else "speech.wav"
    voice = json.loads((HERE / "voice.json").read_text(encoding="utf-8"))
    defaults = voice.get("defaults") or {}
    respelled = {word.lower(): said for word, said in (voice.get("pronunciations") or {}).items()}
    if respelled:
        words = "|".join(map(re.escape, sorted(respelled, key=len, reverse=True)))
        found = rf"(?<![^\W_])(?:{words})(?![^\W_])"
        text = re.sub(found, lambda m: respelled.get(m[0].lower(), m[0]), text, flags=re.IGNORECASE)
    vits = sherpa_onnx.OfflineTtsVitsModelConfig(
        model=str(HERE / voice["model"]["file"]),
        tokens=str(HERE / "tokens.txt"),
        data_dir=str(HERE / "espeak-ng-data"),
        noise_scale=defaults.get("noiseScale", 0.667),
        noise_scale_w=defaults.get("noiseW", 0.8),
    )
    tts = sherpa_onnx.OfflineTts(
        sherpa_onnx.OfflineTtsConfig(model=sherpa_onnx.OfflineTtsModelConfig(vits=vits))
    )
    audio = tts.generate(text)
    with wave.open(out, "wb") as writer:
        writer.setparams((1, 2, audio.sample_rate, 0, "NONE", "NONE"))
        writer.writeframes(array("h", (int(max(-1, min(1, s)) * 32767) for s in audio.samples)).tobytes())
    print(f"Saved {out}")


if __name__ == "__main__":
    main()
