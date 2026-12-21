import argparse
import statistics
import sys
from pathlib import Path
from urllib.error import URLError

from voice_lab.adapters.files import load_sentences, write_results
from voice_lab.adapters.studio_api import (
    DEFAULT_API,
    StudioApiNormalizer,
    StudioApiSynthesizer,
    api_error_message,
)
from voice_lab.application.bakeoff import Scorer, run_bakeoff
from voice_lab.domain.errors import NormalizerRefusedError, NormalizerUnavailableError
from voice_lab.domain.language import CZECH
from voice_lab.domain.release import studio_id


def _parse_args(argv: list[str] | None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(prog="voice-lab", description="Czech TTS experiments")
    parser.add_argument("--api", default=DEFAULT_API, help="VoiceStudio API address")
    parser.add_argument(
        "--voice", default=studio_id(CZECH.base.name, CZECH), help="voice id, as the studio lists it"
    )
    parser.add_argument("--text", help="speak this one text instead of the test sentences")
    parser.add_argument("--sentences", type=Path, default=Path("data/sentences.cs.jsonl"))
    parser.add_argument("--out", type=Path, default=Path("out"))
    parser.add_argument("--score", action="store_true", help="transcribe with Whisper and score")
    return parser.parse_args(argv)


def main(argv: list[str] | None = None) -> int:
    args = _parse_args(argv)
    try:
        return _run(args)
    except (URLError, NormalizerRefusedError, NormalizerUnavailableError) as error:
        print(f"error: {api_error_message(args.api, error)}", file=sys.stderr)
    except (FileNotFoundError, ImportError, ValueError) as error:
        print(f"error: {error}", file=sys.stderr)
    return 2


def _run(args: argparse.Namespace) -> int:
    output = args.out / args.voice
    synthesizer = StudioApiSynthesizer(args.api, args.voice)

    if args.text:
        output.mkdir(parents=True, exist_ok=True)
        speech = output / "speech.wav"
        speech.write_bytes(synthesizer.synthesize(args.text))
        print(f"written {speech}")
        return 0

    scorer = None
    if args.score:
        from voice_lab.adapters.whisper import WhisperTranscriber  # noqa: PLC0415

        scorer = Scorer(WhisperTranscriber(), StudioApiNormalizer(args.api))

    results = []
    for result in run_bakeoff(load_sentences(args.sentences), synthesizer, output, scorer):
        results.append(result)
        write_results(output / "results.csv", results)

    print(f"{len(results)} sentences written to {output}")
    print(f"median real-time factor: {statistics.median(r.real_time_factor for r in results):.3f}")
    errors = [r.character_error_rate for r in results if r.character_error_rate is not None]
    if errors:
        print(f"mean character error rate: {statistics.mean(errors):.3f}")
    return 0
