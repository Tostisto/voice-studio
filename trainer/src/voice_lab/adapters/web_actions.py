import contextlib
import json
from collections.abc import Callable, Iterator, Mapping
from typing import Any

from voice_lab.application.lab import Lab
from voice_lab.domain.errors import LibraryError
from voice_lab.domain.language import CZECH, language_of
from voice_lab.domain.training import TrainingOptions
from voice_lab.domain.tuning import Tuning

type _Fields = Mapping[str, Any]
type _Reply = dict[str, object]


class IncompleteRequestError(Exception): ...


@contextlib.contextmanager
def _reading() -> Iterator[None]:
    try:
        yield
    except (AttributeError, KeyError, TypeError, ValueError) as error:
        raise IncompleteRequestError from error


def act(lab: Lab, path: str, body: bytes) -> _Reply:
    fields = _parsed(body)
    action = _ACTIONS.get(path)
    if action is None:
        msg = "unknown action"
        raise LibraryError(msg)
    return action(lab, fields) or {}


def upload(lab: Lab, query: Mapping[str, str], recording: bytes) -> _Reply:
    return {"problems": lab.recording.add_clip(text(query, "dataset"), _whole(query, "index"), recording)}


def preview(lab: Lab, body: bytes) -> bytes:
    fields = _parsed(body)
    return lab.models.preview(text(fields, "id"), text(fields, "text"), _tuning(fields))


def _delete_voice(lab: Lab, fields: _Fields) -> None:
    name = text(fields, "name")
    lab.training.delete_dataset(name)
    lab.listening.forget(name)


def _parsed(body: bytes) -> _Fields:
    with _reading():
        fields = json.loads(body or b"{}")
    if not isinstance(fields, dict):
        raise IncompleteRequestError
    return fields


def text(fields: _Fields, key: str) -> str:
    value = fields.get(key)
    if not isinstance(value, str):
        raise IncompleteRequestError
    return value


def _whole(fields: _Fields, key: str) -> int:
    with _reading():
        return int(fields[key])


def _words(fields: _Fields, key: str) -> dict[str, str]:
    with _reading():
        return {str(word): str(said) for word, said in fields[key].items()}


def _tuning(fields: _Fields) -> Tuning:
    with _reading():
        return Tuning(float(fields["variety"]), float(fields["rhythm"]), _words(fields, "pronunciations"))


def _clip(fields: _Fields) -> tuple[str, int]:
    return text(fields, "dataset"), _whole(fields, "index")


def _piece(fields: _Fields) -> tuple[str, int]:
    return text(fields, "dataset"), _whole(fields, "piece")


def _placed(fields: _Fields) -> tuple[str, int, str, int | None]:
    sentence = None if fields.get("sentence") is None else _whole(fields, "sentence")
    return *_piece(fields), text(fields, "text"), sentence


def _add_dataset(lab: Lab, fields: _Fields) -> None:
    if fields.get("consent") is not True:
        msg = "confirm that the speaker agreed to be recorded and used"
        raise LibraryError(msg)
    language = language_of(text({"language": CZECH.code, **fields}, "language"))
    lab.recording.add_script(text(fields, "name"), text(fields, "speaker"), text(fields, "text"), language)


def _keep_all(lab: Lab, fields: _Fields) -> _Reply:
    kept, left = lab.transcribing.keep_all(text(fields, "dataset"))
    return {"kept": kept, "left": left}


def _start_listening(lab: Lab, fields: _Fields) -> None:
    with _reading():
        voices = [str(voice) for voice in fields["voices"]]
    lab.listening.start(voices, text(fields, "sentences").splitlines())


def _start_training(lab: Lab, fields: _Fields) -> None:
    name = text(fields, "name")
    with _reading():
        epochs = int(fields.get("epochs", lab.trainer.epochs(name)))
        kept = lab.trainer.options(name) or TrainingOptions()
        options = TrainingOptions(
            base=str(fields.get("base", kept.base)),
            learning_rate=float(fields.get("learningRate", kept.learning_rate)),
            final_ratio=float(fields.get("finalRatio", kept.final_ratio)),
            mel_weight=int(fields.get("melWeight", kept.mel_weight)),
            batch_size=int(fields.get("batchSize", kept.batch_size)),
            precision=str(fields.get("precision", kept.precision)),
            save_every=int(fields.get("saveEvery", kept.save_every)),
        )
    lab.training.train(name, epochs, options)


def _snapshot(lab: Lab, fields: _Fields) -> _Reply:
    return {"id": lab.training.snapshot(text(fields, "name") if "name" in fields else None)}


def _delete_snapshots(lab: Lab, fields: _Fields) -> None:
    rounds = fields.get("rounds")
    if not isinstance(rounds, list) or not all(isinstance(item, str) for item in rounds):
        raise IncompleteRequestError
    lab.training.delete_snapshots(rounds)


def _rate(lab: Lab, fields: _Fields) -> None:
    if "rating" not in fields:
        raise IncompleteRequestError
    lab.training.rate(text(fields, "round"), _whole(fields, "sample"), fields["rating"])


_ACTIONS: dict[str, Callable[[Lab, _Fields], _Reply | None]] = {
    "/api/datasets": _add_dataset,
    "/api/datasets/add": lambda lab, fields: lab.recording.extend_script(
        text(fields, "name"), text(fields, "text")
    ),
    "/api/datasets/pronunciations": lambda lab, fields: lab.recording.set_pronunciations(
        text(fields, "name"), _words(fields, "entries")
    ),
    "/api/datasets/delete": _delete_voice,
    "/api/sentences/edit": lambda lab, fields: lab.recording.edit_sentence(
        *_clip(fields), text(fields, "text")
    ),
    "/api/sentences/remove": lambda lab, fields: lab.datasets.remove_sentence(*_clip(fields)),
    "/api/sentences/return": lambda lab, fields: lab.datasets.return_sentence(*_clip(fields)),
    "/api/sentences/erase": lambda lab, fields: lab.training.erase_sentence(*_clip(fields)),
    "/api/clips/delete": lambda lab, fields: lab.datasets.remove_clip(*_clip(fields)),
    "/api/clips/restore": lambda lab, fields: lab.recording.restore_clip(*_clip(fields)),
    "/api/clips/erase": lambda lab, fields: lab.training.erase_previous(*_clip(fields)),
    "/api/imports/remove": lambda lab, fields: lab.transcribing.remove(text(fields, "dataset")),
    "/api/imports/discard": lambda lab, fields: lab.transcribing.discard(*_piece(fields)),
    "/api/imports/edit": lambda lab, fields: lab.transcribing.edit(*_placed(fields)),
    "/api/imports/keep": lambda lab, fields: {"problems": lab.transcribing.keep(*_placed(fields))},
    "/api/imports/keep-all": _keep_all,
    "/api/imports/join": lambda lab, fields: lab.transcribing.join(*_piece(fields)),
    "/api/imports/separate": lambda lab, fields: lab.transcribing.separate(*_piece(fields)),
    "/api/listening/start": _start_listening,
    "/api/listening/choose": lambda lab, fields: lab.listening.choose(
        _whole(fields, "turn"), text(fields, "answer")
    ),
    "/api/listening/remove": lambda lab, _: lab.listening.remove(),
    "/api/train/start": _start_training,
    "/api/train/stop": lambda lab, _: lab.trainer.stop(),
    "/api/train/snapshot": _snapshot,
    "/api/train/install": lambda lab, fields: {"voice": lab.training.use_in_studio(text(fields, "round"))},
    "/api/train/snapshots/delete": _delete_snapshots,
    "/api/rate": _rate,
    "/api/compare": lambda lab, fields: lab.training.compare(text(fields, "winner"), text(fields, "loser")),
    "/api/models/save": lambda lab, fields: lab.models.configure(text(fields, "id"), _tuning(fields)),
}
