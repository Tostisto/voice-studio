"""`voice-lab-dataset`: turn recordings and transcripts into an LJSpeech-style training set."""

import argparse
import shutil
import sys
import tempfile
from http import HTTPStatus
from pathlib import Path

from voice_lab.adapters.audio import audio_converter
from voice_lab.adapters.studio_api import DEFAULT_API, StudioApiNormalizer, api_error_message
from voice_lab.adapters.transcripts import AUTO, FORMATS, DatasetReport, load_clips, write_dataset
from voice_lab.application.ports import TextNormalizer, Transcriber
from voice_lab.application.prepare_dataset import DatasetTools, prepare_clips
from voice_lab.domain.dataset import SAMPLE_RATE, Limits, SourceClip, split_validation
from voice_lab.domain.errors import AudioError, NormalizerRefusedError, NormalizerUnavailableError
from voice_lab.domain.language import CZECH, LANGUAGES


class _PerClipNormalizer:
    def __init__(self, inner: TextNormalizer) -> None:
        self._inner = inner

    def normalize(self, text: str) -> str:
        try:
            return self._inner.normalize(text) if text else text
        except NormalizerRefusedError as error:
            if error.code != HTTPStatus.BAD_REQUEST:
                raise
            msg = f"the API refused the text: {error.reason}"
            raise ValueError(msg) from error


def _parse_args(argv: list[str] | None) -> argparse.Namespace:
    defaults = Limits()
    parser = argparse.ArgumentParser(prog="voice-lab-dataset", description=__doc__)
    parser.add_argument("source", type=Path, help="folder, metadata.csv or Common Voice TSV")
    parser.add_argument("--out", type=Path, required=True, help="new folder, e.g. data/private/my-voice")
    parser.add_argument("--format", choices=FORMATS, default=AUTO)
    parser.add_argument("--language", choices=LANGUAGES, default=CZECH.code)
    parser.add_argument("--api", default=DEFAULT_API, help="VoiceStudio API (text normaliser)")
    parser.add_argument("--validation-fraction", type=float, default=0.05)
    parser.add_argument("--seed", type=int, default=42, help="seed of the train/validation split")
    parser.add_argument("--min-seconds", type=float, default=defaults.min_seconds)
    parser.add_argument("--max-seconds", type=float, default=defaults.max_seconds)
    parser.add_argument("--min-sample-rate", type=int, default=defaults.min_sample_rate)
    parser.add_argument("--max-clipped", type=float, default=defaults.max_clipped_fraction)
    parser.add_argument("--max-silent", type=float, default=defaults.max_silent_fraction)
    parser.add_argument("--silence-dbfs", type=float, default=defaults.silence_dbfs)
    parser.add_argument("--min-cps", type=float, default=defaults.min_characters_per_second)
    parser.add_argument("--max-cps", type=float, default=defaults.max_characters_per_second)
    parser.add_argument("--transcribe", action="store_true", help="compare with Whisper (needs extra asr)")
    parser.add_argument("--max-mismatch", type=float, default=defaults.max_mismatch)
    args = parser.parse_args(argv)
    if not 0 <= args.validation_fraction < 1:
        parser.error("--validation-fraction must be at least 0 and below 1")
    return args


def _limits(args: argparse.Namespace) -> Limits:
    return Limits(
        min_seconds=args.min_seconds,
        max_seconds=args.max_seconds,
        min_sample_rate=args.min_sample_rate,
        max_clipped_fraction=args.max_clipped,
        max_silent_fraction=args.max_silent,
        silence_dbfs=args.silence_dbfs,
        min_characters_per_second=args.min_cps,
        max_characters_per_second=args.max_cps,
        max_mismatch=args.max_mismatch,
    )


def _tools(args: argparse.Namespace) -> DatasetTools:
    transcriber: Transcriber | None = None
    if args.transcribe:
        from voice_lab.adapters.whisper import WhisperTranscriber  # noqa: PLC0415

        transcriber = WhisperTranscriber()
    normalizer = _PerClipNormalizer(StudioApiNormalizer(args.api))
    return DatasetTools(audio_converter(), normalizer, transcriber, LANGUAGES[args.language])


def _prepare(
    args: argparse.Namespace, clips: list[SourceClip], tools: DatasetTools, folder: Path
) -> DatasetReport:
    (folder / ".gitignore").write_text("*\n", encoding="utf-8")
    root = args.source if args.source.is_dir() else args.source.parent
    limits = _limits(args)
    result = prepare_clips(clips, root, folder, tools, limits)
    train, validation = split_validation(result.accepted, args.validation_fraction, args.seed)
    settings: dict[str, object] = {
        "source": args.source.name,
        "language": args.language,
        "sample_rate": SAMPLE_RATE,
        "validation_fraction": args.validation_fraction,
        "seed": args.seed,
        "transcribed": args.transcribe,
    }
    speakers = len({clip.speaker for clip in clips if clip.speaker})
    report = DatasetReport(train, validation, result.rejected, limits, speakers, settings)
    write_dataset(folder, report)
    return report


def _run(args: argparse.Namespace) -> int:
    if args.out.exists() and (not args.out.is_dir() or any(args.out.iterdir())):
        msg = f"{args.out} already exists and is not empty"
        raise FileExistsError(msg)
    clips = load_clips(args.source, args.format)
    tools = _tools(args)

    args.out.parent.mkdir(parents=True, exist_ok=True)
    staging = Path(tempfile.mkdtemp(prefix=".preparing-", dir=args.out.parent))
    try:
        report = _prepare(args, clips, tools, staging)
        staging.rename(args.out)
    finally:
        shutil.rmtree(staging, ignore_errors=True)

    accepted = [*report.train, *report.validation]
    minutes = sum(clip.seconds for clip in accepted) / 60
    print(f"accepted {len(accepted)} of {len(clips)} clips ({minutes:.1f} min) into {args.out}")
    print(f"train {len(report.train)}, validation {len(report.validation)}. See rejected.csv and report.json")
    if report.speakers > 1:
        print(
            f"warning: the source has {report.speakers} speakers. A single voice needs one", file=sys.stderr
        )
    return 0 if accepted else 1


def main(argv: list[str] | None = None) -> int:
    args = _parse_args(argv)
    try:
        return _run(args)
    except (NormalizerRefusedError, NormalizerUnavailableError) as error:
        print(f"error: {api_error_message(args.api, error)}", file=sys.stderr)
    except (OSError, ValueError, AudioError) as error:
        print(f"error: {error}", file=sys.stderr)
    return 2
