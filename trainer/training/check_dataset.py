import csv
import sys
import wave
from pathlib import Path

SAMPLE_RATE = 22050
MINIMUM_CLIPS = 10
COLUMNS = 2


def read_rows(metadata: Path) -> list[list[str]]:
    with metadata.open(encoding="utf-8") as file:
        return list(csv.reader(file, delimiter="|"))


def check(dataset: Path, metadata: Path) -> tuple[list[str], list[str], float]:
    errors: list[str] = []
    warnings: list[str] = []
    seconds = 0.0
    seen: set[str] = set()
    rows = read_rows(metadata)
    for number, row in enumerate(rows, start=1):
        if len(row) != COLUMNS or not row[0] or not row[1].strip():
            errors.append(f"row {number}: expected id|text")
            continue
        clip, text = row
        if "\n" in text:
            errors.append(f'row {number}: unbalanced " swallows the following lines')
        if Path(clip).name != clip:
            errors.append(f"row {number}: id must be a plain file name")
            continue
        if clip in seen:
            errors.append(f"row {number}: duplicate id {clip}")
        seen.add(clip)
        audio = dataset / "wavs" / (clip if clip.endswith(".wav") else f"{clip}.wav")
        try:
            with wave.open(str(audio), "rb") as wav:
                rate, channels = wav.getframerate(), wav.getnchannels()
                seconds += wav.getnframes() / rate
        except (OSError, EOFError, wave.Error) as error:
            errors.append(f"row {number}: cannot read {audio.name}: {error}")
            continue
        if rate != SAMPLE_RATE or channels != 1:
            warnings.append(f"{audio.name}: {rate} Hz, {channels} channel(s). It will be converted")
    if len(rows) < MINIMUM_CLIPS:
        errors.append(f"need at least {MINIMUM_CLIPS} clips, found {len(rows)}")
    return errors, warnings, seconds


def main() -> int:
    dataset = Path(sys.argv[1])
    metadata = Path(sys.argv[2]) if len(sys.argv) > 2 else dataset / "metadata.csv"  # noqa: PLR2004
    errors, warnings, seconds = check(dataset, metadata)
    for line in warnings[:5]:
        print(f"warning: {line}")
    if len(warnings) > 5:  # noqa: PLR2004
        print(f"warning: and {len(warnings) - 5} more")
    for line in errors[:20]:
        print(f"error: {line}")
    print(f"{seconds / 60:.1f} minutes of audio, {len(errors)} error(s)")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
