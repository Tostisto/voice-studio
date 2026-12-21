# Training from the command line

The Trainer page does all of this for you. Use these scripts to work without it, or on a rented GPU. Run them in
`trainer/`, after `./scripts/setup-piper-training.sh`. For English, also run
`./scripts/setup-piper-training.sh en`.

The trainer ([piper1-gpl](https://github.com/OHF-Voice/piper1-gpl) 1.9.2) and espeak-ng are GPL-3.0. They live in
`models/piper-training/`, which git ignores. Keep their code out of this repository.

## Data

```
data/private/myvoice/
  MODEL_CARD       speaker and consent, with "License: ..." and "Credit: ..." lines
  metadata.csv     one "id|text" per line, best with numbers written as words
  wavs/<id>.wav    mono, 22050 Hz, 1 to 15 seconds
```

`voice-lab-dataset` makes `metadata.csv` and `wavs/` from a folder with `metadata.csv` and `wavs/` or `clips/`, or
from a Common Voice style TSV. It needs voice-studio's API running, to read numbers. Dropped clips and the reasons
are in `rejected.csv`. `--transcribe` also drops clips where Whisper hears something else.

```sh
.venv/bin/voice-lab-dataset path/to/recordings --out data/private/myvoice --transcribe
```

Add `--language en` for English. Its numbers stay digits, see [Languages](../README.md#languages).

Common Voice's terms forbid cloning its speakers, so do not build a voice from it.

## Train and export

```sh
caffeinate -i ./training/train.sh data/private/myvoice myvoice
./training/export.sh myvoice ../models
```

- `EPOCHS` (2000) and `BATCH` (16) are environment variables.
- `VOICE_LANGUAGE` is `cs` (used when it is not set) or `en`. Give both scripts the same one.
- `VOICE_DEVICE` is `auto`, `mps`, `cuda` or `cpu`. `DEVICE` does the same for `train.sh` alone, and wins.
- Ctrl+C stops. The same command with the same `EPOCHS` continues.
- After changing any audio, delete `models/piper-training/runs/<name>/cache`: it does not notice.
- A run keeps about six checkpoints of 800 MB. Old `lightning_logs/version_*` folders can be deleted.
- `PRECISION=full` exports 63 MB instead of 32 MB. An existing voice folder is never overwritten.

## On a rented NVIDIA GPU

Not tried by us. Use Ubuntu with Python 3.12, 8 GB of GPU memory or more and 40 GB of disk. Recordings of a person are
personal data: rent only where you may put them, and delete them afterwards.

```sh
rsync -a --exclude models --exclude .venv --exclude out trainer/ user@gpu:trainer/
# there, in trainer/, after the same setup:
BATCH=24 tmux new -s train './training/train.sh data/private/myvoice myvoice'
./training/export.sh myvoice
# back on your computer:
rsync -a user@gpu:trainer/models/piper-training/voices/ models/
```

## Add a published Piper voice

`package_voice.py` packs a ready-made `.onnx`. This is how `kasandra` (Ondřej Šimek, CC BY 4.0) was added, from
[rhasspy/piper-voices](https://huggingface.co/rhasspy/piper-voices/tree/main/cs/cs_CZ/kasandra/medium):

```sh
K=models/piper-voices/kasandra   # the .onnx, .onnx.json and MODEL_CARD, with a "Credit:" line added
models/piper-training/venv/bin/python -I training/package_voice.py \
  --onnx $K/cs_CZ-kasandra-medium.onnx --model-card $K/MODEL_CARD --name kasandra \
  --espeak-data ../models/vits-piper-cs_CZ-jirka-medium/espeak-ng-data --out ../models
```

## Know before you release a voice

- In Czech, listen for `ou`, `au` and `eu`. The base voice had them as single sounds, which sherpa-onnx 1.13.8 cannot
  load, so the voice learns them again from your data.
- The Czech base data is CC0, fine-tuned upstream from Hi-Fi TTS (CC BY 4.0, credit required).
- The English base is `ljspeech` by Bryce Beattie. Its card says it was trained from scratch on LJ Speech, which is
  public domain. We cannot check that ourselves. It is one American woman's voice, and it has no merged vowels, so
  sherpa-onnx loads what it learned.
