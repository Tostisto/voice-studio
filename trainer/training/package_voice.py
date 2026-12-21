"""Turns a Piper ONNX export into a voice folder that voice-studio (sherpa-onnx 1.13.8) loads.

Creates ``<out>/vits-piper-<locale>-<name>-medium`` holding the model with sherpa metadata,
``tokens.txt``, ``espeak-ng-data``, ``MODEL_CARD`` and ``voice.json``. By default the weights are
stored as 16-bit floats, which halves the model (63 to 32 MB) with little change to the sound.
"""

import argparse
import hashlib
import json
import re
import shutil
import sys
from pathlib import Path
from typing import Any

import onnx

LAB = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(LAB / "src"))

from voice_lab.domain.language import CZECH, LANGUAGES, Language  # noqa: E402
from voice_lab.domain.release import studio_id, voice_folder  # noqa: E402


def tokens(config: dict[str, Any]) -> str:
    return "".join(
        f"{symbol} {ids[0]}\n"
        for symbol, ids in config["phoneme_id_map"].items()
        if len(symbol) == 1 and symbol != "\n"
    )


def add_metadata(
    source: Path, target: Path, config: dict[str, Any], precision: str, language: Language
) -> None:
    model = onnx.load(source)
    if precision == "fp16":
        from onnxruntime.transformers.float16 import convert_float_to_float16  # noqa: PLC0415

        model = convert_float_to_float16(model, keep_io_types=True)
    del model.metadata_props[:]
    values = {
        "model_type": "vits",
        "comment": "piper",
        "language": language.name,
        "voice": config["espeak"]["voice"],
        "version": 1,
        "has_espeak": 1,
        "has_g2pw": 0,
        "n_speakers": config["num_speakers"],
        "sample_rate": config["audio"]["sample_rate"],
    }
    for key, value in values.items():
        model.metadata_props.add(key=key, value=str(value))
    onnx.save(model, target)


def manifest(
    voice: str, model: Path, config: dict[str, Any], precision: str, language: Language
) -> dict[str, Any]:
    inference = config.get("inference") or {}
    return {
        "format": 1,
        "id": voice,
        "language": language.locale.replace("_", "-"),
        "model": {
            "file": model.name,
            "sha256": hashlib.sha256(model.read_bytes()).hexdigest(),
            "precision": precision,
            "sampleRate": config["audio"]["sample_rate"],
        },
        "defaults": {
            "noiseScale": inference.get("noise_scale", 0.667),
            "noiseW": inference.get("noise_w", 0.8),
        },
    }


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--onnx", type=Path, required=True)
    parser.add_argument("--config", type=Path, help="defaults to <onnx>.json")
    parser.add_argument("--model-card", type=Path, required=True)
    parser.add_argument("--name", required=True, help="lower-case letters, digits and _")
    parser.add_argument("--language", choices=LANGUAGES, default=CZECH.code)
    parser.add_argument("--espeak-data", type=Path, required=True)
    parser.add_argument("--out", type=Path, required=True, help="for example ../models")
    parser.add_argument("--precision", choices=["fp16", "full"], default="fp16")
    parser.add_argument("--started-from", default="", help="the trained voice the training began with")
    args = parser.parse_args()

    if not re.fullmatch(r"[a-z0-9_]+", args.name):
        sys.exit("--name may only hold lower-case letters, digits and _")
    language = LANGUAGES[args.language]
    voice = studio_id(args.name, language)
    target = args.out / voice_folder(args.name, language)
    if target.exists():
        sys.exit(f"{target} already exists. Remove it first")
    config_path = args.config or Path(f"{args.onnx}.json")
    config = json.loads(config_path.read_text(encoding="utf-8"))
    if config.get("vowel_clusters"):
        sys.exit("This voice was trained with vowel clusters, which sherpa-onnx 1.13.8 cannot load")
    if not (args.espeak_data / f"{language.code}_dict").is_file():
        sys.exit(f"No {language.name} espeak-ng data in {args.espeak_data}")

    staging = args.out / f".partial-{voice}"
    shutil.rmtree(staging, ignore_errors=True)
    staging.mkdir(parents=True)
    model = staging / f"{voice}.onnx"
    add_metadata(args.onnx, model, config, args.precision, language)
    described = manifest(voice, model, config, args.precision, language)
    if args.started_from:
        described["startedFrom"] = args.started_from
    (staging / "voice.json").write_text(json.dumps(described, ensure_ascii=False, indent=1), encoding="utf-8")
    shutil.copyfile(config_path, staging / f"{voice}.onnx.json")
    (staging / "tokens.txt").write_text(tokens(config), encoding="utf-8")
    shutil.copytree(args.espeak_data, staging / "espeak-ng-data")
    shutil.copyfile(args.model_card, staging / "MODEL_CARD")
    staging.rename(target)
    print(f"Voice {voice} is ready in {target}")


if __name__ == "__main__":
    main()
