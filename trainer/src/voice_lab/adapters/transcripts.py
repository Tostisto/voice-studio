import csv
import json
from collections import Counter
from collections.abc import Sequence
from dataclasses import asdict, dataclass
from pathlib import Path, PurePosixPath

from voice_lab.domain.dataset import CLIPS_FOLDER, CLIPS_TABLE, Limits, PreparedClip, Rejection, SourceClip

AUTO = "auto"
_LJSPEECH = "ljspeech"
_COMMON_VOICE = "common-voice"
FORMATS = (AUTO, _LJSPEECH, _COMMON_VOICE)

_COMMON_VOICE_TABLE = "validated.tsv"
_AUDIO_EXTENSIONS = (".wav", ".flac", ".mp3", ".m4a")
_AUDIO_FOLDERS = (CLIPS_FOLDER, "clips")


def load_clips(source: Path, layout: str = AUTO) -> list[SourceClip]:
    transcript = _find_transcript(source, layout) if source.is_dir() else source
    if not transcript.is_file():
        msg = f"transcript file not found: {transcript}"
        raise FileNotFoundError(msg)
    if layout == _COMMON_VOICE or (layout == AUTO and transcript.suffix.lower() == ".tsv"):
        return _read_common_voice(transcript)
    return _read_ljspeech(transcript)


def _find_transcript(folder: Path, layout: str) -> Path:
    names = {
        _LJSPEECH: [CLIPS_TABLE],
        _COMMON_VOICE: [_COMMON_VOICE_TABLE],
        AUTO: [CLIPS_TABLE, _COMMON_VOICE_TABLE],
    }[layout]
    for name in names:
        if (folder / name).is_file():
            return folder / name
    tables = sorted(folder.glob("*.tsv"))
    if layout != _LJSPEECH and len(tables) == 1:
        return tables[0]
    msg = f"no {' or '.join(names)} in {folder}. Pass the transcript file itself"
    raise FileNotFoundError(msg)


def _locate(root: Path, name: str, folders: Sequence[str]) -> Path:
    for folder in folders:
        for extension in ("", *_AUDIO_EXTENSIONS):
            candidate = root / folder / f"{name}{extension}"
            if candidate.is_file():
                return candidate
    return root / folders[0] / name


def _clip_id(name: str) -> str:
    path = PurePosixPath(name)
    if path.suffix.lower() in _AUDIO_EXTENSIONS:
        path = path.with_suffix("")
    parts = path.parts
    if len(parts) > 1 and parts[0] in _AUDIO_FOLDERS:
        parts = parts[1:]
    return "/".join(parts)


def _read_ljspeech(transcript: Path) -> list[SourceClip]:
    clips: list[SourceClip] = []
    lines = transcript.read_text(encoding="utf-8-sig").split("\n")
    for number, line in enumerate(lines, start=1):
        if not line.strip():
            continue
        name, *columns = line.rstrip("\r").split("|")
        if not columns:
            msg = f"{transcript.name} line {number}: expected 'id|text'"
            raise ValueError(msg)
        audio = _locate(transcript.parent, name, (*_AUDIO_FOLDERS, "."))
        clips.append(SourceClip(_clip_id(name), audio, columns[0]))
    return clips


def _read_common_voice(transcript: Path) -> list[SourceClip]:
    with transcript.open(encoding="utf-8-sig", newline="") as file:
        reader = csv.DictReader(file, delimiter="\t", quoting=csv.QUOTE_NONE)
        if not {"path", "sentence"} <= set(reader.fieldnames or []):
            msg = f"{transcript.name}: expected the columns 'path' and 'sentence'"
            raise ValueError(msg)
        return [
            SourceClip(
                _clip_id(row["path"] or ""),
                _locate(transcript.parent, row["path"] or "", ("clips", ".")),
                row["sentence"] or "",
                row.get("client_id") or None,
            )
            for row in reader
        ]


def write_table(path: Path, rows: Sequence[Sequence[str]]) -> None:
    with path.open("w", encoding="utf-8", newline="") as file:
        csv.writer(file, delimiter="|", lineterminator="\n").writerows(rows)


@dataclass(frozen=True, slots=True)
class DatasetReport:
    train: Sequence[PreparedClip]
    validation: Sequence[PreparedClip]
    rejections: Sequence[Rejection]
    limits: Limits
    speakers: int
    settings: dict[str, object]


def write_dataset(folder: Path, dataset: DatasetReport) -> None:
    train, validation, rejections = dataset.train, dataset.validation, dataset.rejections
    everything = sorted([*train, *validation], key=lambda clip: clip.id)
    training = sorted(train, key=lambda clip: clip.id)
    for name, clips in (("metadata", training), ("train", train), ("validation", validation)):
        write_table(folder / f"{name}.csv", [(clip.id, clip.spoken) for clip in clips])
    write_table(folder / "originals.csv", [(clip.id, clip.text) for clip in everything])

    with (folder / "rejected.csv").open("w", encoding="utf-8", newline="") as file:
        writer = csv.writer(file)
        writer.writerow(["clip_id", "reasons", "detail"])
        writer.writerows([r.clip_id, ";".join(r.reasons), r.detail] for r in rejections)

    report = {
        "accepted": len(everything),
        "accepted_seconds": round(sum(clip.seconds for clip in everything), 1),
        "train": len(train),
        "validation": len(validation),
        "rejected": len(rejections),
        "rejected_by_reason": Counter(reason for r in rejections for reason in r.reasons),
        "speakers_in_source": dataset.speakers,
        "settings": dataset.settings,
        "limits": asdict(dataset.limits),
    }
    text = json.dumps(report, ensure_ascii=False, indent=2)
    (folder / "report.json").write_text(text + "\n", encoding="utf-8")
