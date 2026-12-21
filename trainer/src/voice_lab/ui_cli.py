import argparse
import signal
import sys
from importlib.util import find_spec
from pathlib import Path

from voice_lab import ROOT
from voice_lab.adapters.studio_api import DEFAULT_API, StudioApiNormalizer, StudioApiSpeaker
from voice_lab.adapters.trainer import PiperTrainer
from voice_lab.adapters.web import Server
from voice_lab.adapters.whisper import InstalledWhisper, whisper_transcripts
from voice_lab.composition import Setup, build_lab

_ENDINGS = (signal.SIGTERM, signal.SIGHUP)


def _quit(*_: object) -> None:
    for again in _ENDINGS:
        signal.signal(again, signal.SIG_IGN)
    sys.exit(0)


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(prog="voice-trainer-ui", description="Record, train and compare voices")
    parser.add_argument("--port", type=int, default=5018)
    parser.add_argument("--api", default=DEFAULT_API, help="VoiceStudio API address")
    parser.add_argument("--data", type=Path, default=ROOT / "data" / "private" / "lab")
    args = parser.parse_args(argv)

    trainer = PiperTrainer(ROOT)
    setup = Setup(
        args.data.resolve(),
        trainer,
        StudioApiNormalizer(args.api),
        ROOT.parent / "models",
        whisper_transcripts,
        InstalledWhisper() if find_spec("faster_whisper") else None,
        speaker=StudioApiSpeaker(args.api),
    )
    lab = build_lab(setup)
    server = Server(args.port, lab)
    trainer.stop_left_over()
    lab.fail_interrupted()
    for wanted in _ENDINGS:
        if signal.getsignal(wanted) != signal.SIG_IGN:
            signal.signal(wanted, _quit)
    print(f"Voice Trainer API: http://localhost:{args.port}  (Ctrl+C to stop. This also stops training)")
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        pass
    finally:
        server.server_close()
        lab.close()
    return 0
