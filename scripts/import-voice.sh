#!/usr/bin/env bash
# Installs a .voice file made by Voice Trainer into this studio.
#
#   scripts/import-voice.sh FILE.voice [MODELS_DIR]
#
# The espeak-ng data is not in the file. It is copied from a voice that is already installed. Needs unzip and Node.
set -euo pipefail
[ $# -ge 1 ] || { sed -n '2,6p' "$0" >&2; exit 2; }
file="$1"
models="${2:-$(cd "$(dirname "$0")/.." && pwd)/models}"
fail() { echo "$1" >&2; exit 1; }
[ -f "$file" ] || fail "No such file: $file"

espeak="$(ls -d "$models"/vits-piper-*/espeak-ng-data 2>/dev/null | head -n 1 || true)"
[ -n "$espeak" ] || fail "Download a Piper voice in Voice Studio first"

while IFS= read -r entry; do
  case "$entry" in
    */* | .*) fail "Unexpected file in the package: $entry" ;;
    *.onnx | *.onnx.json | tokens.txt | MODEL_CARD | voice.json) ;;
    *) fail "Unexpected file in the package: $entry" ;;
  esac
done < <(unzip -Z1 "$file")

mkdir -p "$models"
work="$(mktemp -d "$models/.import.XXXXXX")"
trap 'rm -rf "$work"' EXIT
unzip -q "$file" -d "$work"
[ -z "$(find "$work" -type l)" ] || fail "The package holds a link"

read_json() { node -p "JSON.parse(require('fs').readFileSync(process.argv[1], 'utf8')).$1" "$work/voice.json"; }
checksum() { node -p "require('crypto').createHash('sha256').update(require('fs').readFileSync(process.argv[1])).digest('hex')" "$1"; }
id="$(read_json id)"
[[ "$id" =~ ^[a-z]{2}_[A-Z]{2}-[a-z0-9_]{1,40}-medium$ ]] || fail "Unexpected voice id: $id"
model="$(read_json model.file)"
[ "$model" = "$id.onnx" ] && [ -f "$work/$model" ] || fail "The model file is missing"
[ -f "$work/tokens.txt" ] || fail "tokens.txt is missing"
[ "$(checksum "$work/$model")" = "$(read_json model.sha256)" ] || fail "The model is damaged"

target="$models/vits-piper-$id"
[ ! -e "$target" ] || fail "$id is already installed. Remove $target first"
cp -R "$espeak" "$work/espeak-ng-data"
chmod 755 "$work"
mv "$work" "$target"
trap - EXIT
echo "Installed $id"
