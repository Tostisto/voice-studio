import json
import os
import sys
from pathlib import Path
from typing import Any

LANGUAGES = {"cs": "Czech", "en": "English"}


def choose_device(torch: Any) -> str:  # noqa: ANN401
    available = {"cuda": torch.cuda.is_available(), "mps": torch.backends.mps.is_available(), "cpu": True}
    wanted = os.environ.get("VOICE_DEVICE") or "auto"
    if wanted == "auto":
        return next(device for device, found in available.items() if found)
    if not available.get(wanted):
        usable = ", ".join(device for device, found in available.items() if found)
        sys.exit(f"VOICE_DEVICE is {wanted}. This computer can use auto, {usable}")
    return wanted


def choose_dtype(torch: Any, device: str) -> Any:  # noqa: ANN401
    if device == "cpu":
        return torch.float32
    if device == "cuda" and not torch.cuda.is_bf16_supported():
        return torch.float16
    return torch.bfloat16


def main() -> None:
    home = Path(sys.argv[1])
    replies, sys.stdout = sys.stdout, sys.stderr

    import soundfile  # noqa: PLC0415
    import torch  # noqa: PLC0415
    from transformers import AutoModel, AutoProcessor  # noqa: PLC0415

    device = choose_device(torch)
    dtype = choose_dtype(torch, device)
    processor = AutoProcessor.from_pretrained(
        str(home / "model"),
        codec_path=str(home / "codec"),
        trust_remote_code=True,
        codec_weight_dtype="fp32",
    )
    processor.audio_tokenizer = processor.audio_tokenizer.to(device).eval()
    model = (
        AutoModel.from_pretrained(
            str(home / "model"), trust_remote_code=True, attn_implementation="sdpa", dtype=dtype
        )
        .to(device)
        .eval()
    )
    print(json.dumps({"ready": True}), file=replies, flush=True)

    for line in sys.stdin:
        request = json.loads(line)
        try:
            samples, rate = soundfile.read(request["reference"], dtype="float32", always_2d=True)
            codes = processor.encode_audios_from_wav(torch.from_numpy(samples.T), rate)[0]
            language = LANGUAGES[request.get("language", "cs")]
            message = processor.build_user_message(text=request["text"], reference=[codes], language=language)
            batch = processor([[message]], mode="generation")
            torch.manual_seed(int(request["seed"]))
            with torch.no_grad():
                outputs = model.generate(
                    input_ids=batch["input_ids"].to(device),
                    attention_mask=batch["attention_mask"].to(device),
                    max_new_tokens=min(4096, 100 + 3 * len(request["text"])),
                    do_sample=True,
                    audio_temperature=float(request.get("temperature", 1.7)),
                    audio_top_p=float(request.get("top_p", 0.8)),
                    audio_top_k=25,
                    audio_repetition_penalty=1.0,
                )
                audio = processor.decode(outputs)[0].audio_codes_list[0]
            soundfile.write(
                request["output"],
                audio.float().cpu().numpy().T,
                processor.model_config.sampling_rate,
                subtype="PCM_16",
            )
            reply: dict[str, object] = {"ok": True}
        except Exception as error:  # noqa: BLE001
            reply = {"ok": False, "error": f"{type(error).__name__}: {error}"}
        print(json.dumps(reply), file=replies, flush=True)


if __name__ == "__main__":
    main()
