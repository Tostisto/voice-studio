import json
import os
import sys
from pathlib import Path


def choose_provider(available: list[str]) -> str:
    wanted = os.environ.get("VOICE_DEVICE") or "auto"
    if wanted in {"auto", "cuda"} and "CUDAExecutionProvider" in available:
        return "cuda"
    if wanted == "cuda":
        print("VOICE_DEVICE is cuda, but onnxruntime-gpu is not installed. Using the CPU", file=sys.stderr)
    return "cpu"


def main() -> None:
    code, weights = Path(sys.argv[1]), Path(sys.argv[2])
    replies, sys.stdout = sys.stdout, sys.stderr
    sys.path.insert(0, str(code))
    import onnxruntime  # noqa: PLC0415
    from onnx_tts_runtime import OnnxTtsRuntime  # noqa: PLC0415

    runtime = OnnxTtsRuntime(
        model_dir=weights,
        thread_count=4,
        execution_provider=choose_provider(onnxruntime.get_available_providers()),
    )
    print(json.dumps({"ready": True}), file=replies, flush=True)

    for line in sys.stdin:
        request = json.loads(line)
        try:
            runtime.synthesize(
                text=request["text"],
                prompt_audio_path=request["reference"],
                output_audio_path=request["output"],
                enable_wetext=False,
                enable_normalize_tts_text=False,
                seed=request["seed"],
            )
            reply: dict[str, object] = {"ok": True}
        except Exception as error:  # noqa: BLE001
            reply = {"ok": False, "error": f"{type(error).__name__}: {error}"}
        print(json.dumps(reply), file=replies, flush=True)


if __name__ == "__main__":
    main()
