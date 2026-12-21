import json
from collections.abc import Collection
from dataclasses import asdict
from hashlib import blake2b

from voice_lab.adapters.storage.records import dataset_to_json, round_to_json
from voice_lab.application.lab import Lab
from voice_lab.application.ports import Trainer
from voice_lab.domain.language import LANGUAGES
from voice_lab.domain.listening import CHOICES_PER_VOICE
from voice_lab.domain.script import Dataset
from voice_lab.domain.training import Point
from voice_lab.domain.tuning import PiperVoice

_MOST_POINTS = 240
_STAMP_BYTES = 8


def state(lab: Lab, known: Collection[str] = ()) -> dict[str, object]:
    return {
        "rounds": [
            {"id": item.id, **round_to_json(item)} for item in lab.rounds.listed() if item.kind == "training"
        ],
        "models": [_model(model) for model in lab.models.listed()],
        "datasets": [_unless_known(_dataset(lab, dataset), known) for dataset in lab.datasets.listed()],
        "languages": [
            {"id": language.code, "label": language.name, "missing": lab.trainer.missing(language)}
            for language in LANGUAGES.values()
        ],
        "training": _training(lab.trainer),
    }


def _unless_known(dataset: dict[str, object], known: Collection[str]) -> dict[str, object]:
    stamp = blake2b(json.dumps(dataset).encode(), digest_size=_STAMP_BYTES).hexdigest()
    return {"id": dataset["id"], "stamp": stamp} if stamp in known else {**dataset, "stamp": stamp}


def _model(model: PiperVoice) -> dict[str, object]:
    return {
        "id": model.id,
        "bytes": model.bytes,
        "license": model.license,
        "credit": model.credit,
        "trained": model.trained,
        "variety": model.tuning.variety,
        "rhythm": model.tuning.rhythm,
        "pronunciations": dict(model.tuning.pronunciations),
    }


def _dataset(lab: Lab, dataset: Dataset) -> dict[str, object]:
    name, trainer = dataset.id, lab.trainer
    options = trainer.options(name)
    return {
        **dataset_to_json(dataset),
        "epochs": trainer.fixed_epochs(name),
        "failed": trainer.crashed(name),
        "complete": trainer.complete(name),
        "options": asdict(options) if options else None,
        "history": [asdict(point) for point in _thinned(trainer.history(name))],
        "checkpoint": trainer.checkpoint(name) is not None,
        "import": _summary(lab, name),
    }


def _training(trainer: Trainer) -> dict[str, object]:
    return {
        "running": trainer.running,
        "name": trainer.name,
        "epoch": trainer.epoch(),
        "seconds": trainer.seconds(),
        "remaining": trainer.remaining_seconds(),
        "target": trainer.epochs(trainer.name) if trainer.name else None,
        "failed": trainer.failed,
        "log": trainer.log_tail(),
    }


def _summary(lab: Lab, name: str) -> dict[str, object] | None:
    found = lab.transcribing.found(name)
    if not found:
        return None
    return {
        "tracks": [asdict(track) for track in found.tracks],
        "pieces": len(found.pieces),
        "open": sum(piece.is_open for piece in found.pieces),
    }


def imported(lab: Lab, name: str) -> dict[str, object] | None:
    found = lab.transcribing.found(name)
    if not found:
        return None
    files = {track.id: track.file for track in found.tracks}
    return {
        "pieces": [
            {
                "index": index,
                "file": files.get(piece.track, ""),
                "audio": lab.transcribing.sound(name, found, index).name,
                "start": piece.start,
                "seconds": found.seconds(index),
                "text": found.text(index),
                "edited": bool(piece.edited),
                "state": piece.state,
                "reason": piece.reason,
                "sentence": piece.sentence,
                "joined": len(piece.joined),
                "following": found.following(index) is not None,
            }
            for index, piece in enumerate(found.pieces)
            if piece.state != "joined"
        ],
    }


def listening(lab: Lab, *, reveal: bool) -> dict[str, object]:
    test = lab.listening.test()
    if not test:
        return {"test": None}
    content: dict[str, object] = {
        "status": test.status,
        "message": test.message,
        "language": test.language,
        "made": len(test.choices),
        "wanted": CHOICES_PER_VOICE * len(test.contestants),
    }
    if test.status == "ready":
        pair = lab.listening.question(test)
        content["question"] = {
            "sentence": test.sentences[pair.sentence],
            "first": test.contestants[pair.first].files[pair.sentence],
            "second": test.contestants[pair.second].files[pair.sentence],
        }
        if reveal:
            content["ranking"] = [asdict(standing) for standing in lab.listening.ranking()]
    return {"test": content}


def _thinned(points: list[Point]) -> list[Point]:
    step = max(1, -(-len(points) // _MOST_POINTS))
    return points[::-1][::step][::-1]
