#!/usr/bin/env bash
# Fine-tunes a Piper voice from the base checkpoint of its language, or resumes an earlier run.
#
#   training/train.sh DATASET_DIR NAME [extra piper_tts.train arguments]
#
# DATASET_DIR holds metadata.csv ("id|text"), wavs/<id>.wav and, ideally, a MODEL_CARD that records
# whose voice it is, the licence and the consent.
# Environment: VOICE_DEVICE (auto|mps|cuda|cpu, or DEVICE for this script alone), BATCH, EPOCHS,
# VOICE_LANGUAGE (cs|en, cs if not set), METADATA, RUNS, BASE (checkpoint to start from),
# FRESH (non-empty: do not resume, start a new schedule from BASE).
set -euo pipefail
lab="$(cd "$(dirname "$0")/.." && pwd)"
home="$lab/models/piper-training"
python="$home/venv/bin/python"

[ $# -ge 2 ] || { sed -n '2,10p' "$0" >&2; exit 2; }
dataset="$(cd "$1" && pwd)"
name="$2"
shift 2
[[ "$name" =~ ^[a-z0-9_]+$ ]] || { echo "NAME may only hold lower-case letters, digits and _" >&2; exit 2; }
[ -x "$python" ] || { echo "Run scripts/setup-piper-training.sh first" >&2; exit 1; }

device="${DEVICE:-${VOICE_DEVICE:-auto}}"
case "$device" in
  auto | mps | cuda | gpu | cpu) ;;
  *) echo "VOICE_DEVICE is $device. It can be auto, mps, cuda or cpu" >&2; exit 2 ;;
esac
language="${VOICE_LANGUAGE:-cs}"
about() { "$python" -I "$lab/training/language.py" "$language" "$1"; }
locale="$(about locale)"
espeak_voice="$(about espeak-voice)"
base_folder="$(about base-folder)"
batch="${BATCH:-16}"
epochs="${EPOCHS:-2000}"
metadata="${METADATA:-$dataset/metadata.csv}"
run="${RUNS:-$home/runs}/$name"

"$python" -I "$lab/training/check_dataset.py" "$dataset" "$metadata"

mkdir -p "$run"
run="$(cd "$run" && pwd)"
if [ -f "$dataset/MODEL_CARD" ]; then cp "$dataset/MODEL_CARD" "$run/DATASET_CARD"; fi

# shellcheck disable=SC2012 # our own file names; ls -t picks the newest
last="$(ls -t "$run"/lightning_logs/version_*/checkpoints/last.ckpt 2>/dev/null | head -n 1 || true)"
if [ -n "$last" ] && [ -z "${FRESH:-}" ]; then
  echo "Resuming from $last"
  start=(--ckpt_path "$last")
else
  base="${BASE:-$home/base/$base_folder/weights.ckpt}"
  [ -f "$base" ] || { echo "Run scripts/setup-piper-training.sh $language first" >&2; exit 1; }
  start=(--model.warmstart_ckpt "$base")
fi

PYTORCH_ENABLE_MPS_FALLBACK=1 "$python" -I -m piper_tts.train fit \
  --data.voice_name "$name" \
  --data.csv_path "$metadata" \
  --data.audio_dir "$dataset/wavs" \
  --data.espeak_voice "$espeak_voice" \
  --data.cache_dir "$run/cache" \
  --data.config_path "$run/$locale-$name-medium.onnx.json" \
  --data.batch_size "$batch" \
  --model.sample_rate 22050 \
  --model.mos_metric none \
  --trainer.accelerator "$device" \
  --trainer.devices 1 \
  --trainer.precision 32 \
  --trainer.max_epochs "$epochs" \
  --trainer.default_root_dir "$run" \
  --trainer.logger lightning.pytorch.loggers.CSVLogger \
  --trainer.logger.save_dir "$run" \
  --trainer.logger.name lightning_logs \
  "${start[@]}" \
  "$@"
