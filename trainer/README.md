# Voice Trainer

Record a speaker, train a small Czech or English voice from the recordings and judge it by ear. Everything runs
on your own computer. The finished voice is used by [Voice Studio](../README.md), the app this folder belongs to.

[How it works](docs/how-it-works.md) explains cloning and training on one page.

## Set up

Needs Python 3.12 and Node 22.12 or newer. We use it on macOS with Apple Silicon. Linux and Windows with WSL need
`ffmpeg`, `git`, `curl`, `procps`, `build-essential`, `python3.12-venv` and `python3.12-dev`, and are not tested.
In `trainer/`:

```sh
python3.12 -m venv .venv && .venv/bin/pip install uv
.venv/bin/uv sync --locked --inexact --extra asr   # asr adds Whisper, leave it out if you only record
.venv/bin/python -c "from faster_whisper import download_model; download_model('large-v3')"   # about 3 GB, for uploads
./scripts/setup-piper-training.sh                  # the training program and its Czech base voice, about 3 GB
./scripts/setup-piper-training.sh en               # only for English voices: its base voice, 850 MB
../scripts/start.sh                                # http://localhost:5028
```

Voice Lab's cloning models are set up here too: `scripts/setup-moss-local.sh` (about 18 GB, better) or
`scripts/setup-moss-nano.sh`.

| Setting | What it chooses |
|---|---|
| `VOICE_DEVICE` | Hardware for training and Whisper: `auto`, `mps` (Mac), `cuda` (NVIDIA) or `cpu`. Whisper has no `mps` support and uses the CPU instead |
| `VOICE_AUDIO_CONVERTER` | `afconvert` or `ffmpeg`. If not set, the first one found |

Both are environment variables. Set them before you start the app. The cloning models follow `Lab:Device` of Voice Lab
instead, see [settings](../docs/usage.md#settings). MOSS Nano runs on the CPU, because its setup installs the CPU version
of onnxruntime.

## Use

You choose the language when you create a voice, and it stays that way. Voices made before there was a choice are Czech.

1. **Recordings:** paste a text and read it, or upload recordings and let Whisper cut them into sentences.
2. **Training:** start, stop and continue whenever you like. It needs 8 GB of free disk.
3. **Snapshots:** listen on the way, compare two blind, and install the best one into Voice Studio.

Recordings stay in `data/private/lab/`, which git ignores. **Delete this voice** removes a person's recordings,
checkpoints, snapshots, installed voice and any listening test it is in.

Working without the page, or on a rented GPU: [training/README.md](training/README.md).

## Languages

Czech numbers, dates and units are written out as words by Voice Studio before you read them. English text is left as
it is, and espeak reads it: `250` is fine, but `1984` becomes "nineteen hundred eighty-four", `$250` becomes "dollar two
hundred fifty" and `kg` is spelled out. Write those as words. The word check skips an English take when only the text
or only the recogniser has digits.

A third language needs an entry in `src/voice_lab/domain/language.py` with its base voice, revision and checksum, a
`web/trainer/public/starter.<code>.txt`, and its phrases in `web/shared/phrases.ts`. Its rare sounds are optional, in
`web/trainer/src/logic.ts`.

## Develop

`./scripts/check.sh` runs every check. Layers: `domain` <- `application` <- `adapters` <- `composition.py`.

| Command | Purpose |
|---|---|
| `.venv/bin/voice-lab-dataset <source> --out <folder>` | Makes a training folder from existing recordings. `--language en` for English |
| `.venv/bin/voice-lab --voice <id>` | Reads the test sentences with a voice. `--score` checks them with Whisper |
| `./scripts/compare-voices.sh "text"` | Lets every installed Czech voice read one text. `VOICE_LANGUAGE=en` for English |

## Consent and licences

Clone or train only your own voice, or one whose owner agreed, and say that what you publish is synthetic.

The code is [MIT](../LICENSE). Models, datasets and the Piper trainer (GPL-3.0) are downloaded by you and keep
their own licences. Read them before using a voice commercially.
