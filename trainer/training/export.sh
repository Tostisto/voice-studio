#!/usr/bin/env bash
# Exports a training run as a voice folder that voice-studio can load.
#
#   training/export.sh NAME [OUT_DIR] [CHECKPOINT]
#
# OUT_DIR defaults to models/piper-training/voices, CHECKPOINT to the run's newest last.ckpt.
# Environment: RUNS and VOICE_LANGUAGE (as for train.sh), ESPEAK_DATA, PRECISION (fp16|full), BASE_VOICE (if not the stock one).
set -euo pipefail
lab="$(cd "$(dirname "$0")/.." && pwd)"
home="$lab/models/piper-training"
python="$home/venv/bin/python"

[ $# -ge 1 ] || { sed -n '2,7p' "$0" >&2; exit 2; }
name="$1"
out="${2:-$home/voices}"
run="${RUNS:-$home/runs}/$name"
# shellcheck disable=SC2012 # our own file names; ls -t picks the newest
checkpoint="${3:-$(ls -t "$run"/lightning_logs/version_*/checkpoints/last.ckpt 2>/dev/null | head -n 1 || true)}"
language="${VOICE_LANGUAGE:-cs}"
about() { "$python" -I "$lab/training/language.py" "$language" "$1"; }
locale="$(about locale)"
base_source="$(about base-source)"
base_credit="$(about base-credit)"
[ -f "$checkpoint" ] || { echo "No checkpoint found for $name in $run" >&2; exit 1; }

installed="$lab/../models/vits-piper-cs_CZ-jirka-medium/espeak-ng-data"
if [ -z "${ESPEAK_DATA:-}" ]; then
  if [ -d "$installed" ]; then ESPEAK_DATA="$installed"
  else ESPEAK_DATA="$home/piper1-gpl/src/piper_tts/espeak-ng-data"; fi
fi

work="$run/export"
mkdir -p "$work"
"$python" -I -m piper_tts.train.export_onnx --checkpoint "$checkpoint" --output-file "$work/model.onnx"

{
  echo "# Model card for $name (medium)"
  echo
  echo "* Language: $locale"
  echo "* Exported: $(date +%Y-%m-%d) from $(basename "$checkpoint")"
  echo
  echo "## Base model"
  echo
  if [ -n "${BASE_VOICE:-}" ]; then echo "Started from the trained voice $BASE_VOICE, which came from the base below."; fi
  echo "Fine-tuned from $base_source."
  echo
  echo "* Credit: $base_credit"
  echo
  echo "## Dataset"
  echo
  if [ -f "$run/DATASET_CARD" ]; then
    cat "$run/DATASET_CARD"
  else
    echo "* License: not recorded"
    echo
    echo "NOT RECORDED. Record the speaker, licence and consent before using or sharing this voice."
  fi
} >"$work/MODEL_CARD"

"$python" -I "$lab/training/package_voice.py" \
  --onnx "$work/model.onnx" \
  --config "$run/$locale-$name-medium.onnx.json" \
  --model-card "$work/MODEL_CARD" \
  --name "$name" \
  --language "$language" \
  --precision "${PRECISION:-fp16}" \
  --started-from "${BASE_VOICE:-}" \
  --espeak-data "$ESPEAK_DATA" \
  --out "$out"
