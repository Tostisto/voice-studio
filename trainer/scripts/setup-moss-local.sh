#!/usr/bin/env bash
# Installs MOSS-TTS-Local v1.5 (Apache-2.0, about 18 GB of weights) in its own environment.
# The models carry their own Python code. These revisions were reviewed; re-review before bumping.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
home="$root/models/moss-tts-local"
mkdir -p "$home"
[ -d "$home/venv" ] || python3.12 -m venv "$home/venv"
"$home/venv/bin/pip" install -q --upgrade pip
"$home/venv/bin/pip" install -q torch==2.9.1 torchaudio==2.9.1 transformers==4.57.1 safetensors==0.8.0 \
  numpy==2.5.5 soundfile==0.14.0 huggingface_hub==0.36.2

fetch() { # <repository> <revision> <folder> <file>...
  local base="https://huggingface.co/OpenMOSS-Team/$1/resolve/$2" folder="$home/$3"
  shift 3
  mkdir -p "$folder"
  for file in "$@"; do
    local target="$folder/$file" want
    want="$(curl -fsSIL "$base/$file" | tr -d '\r' | awk 'tolower($1)=="content-length:"{n=$2} END{print n}')"
    [ -f "$target" ] && [ "$(size "$target")" = "$want" ] && continue
    [ -f "$target" ] && mv "$target" "$target.part"
    for _ in $(seq 100); do
      [ -f "$target.part" ] && [ "$(size "$target.part")" = "$want" ] && break
      curl -fL -C - -o "$target.part" "$base/$file" || sleep 5
    done
    [ "$(size "$target.part")" = "$want" ] || { echo "incomplete: $file (run again)" >&2; exit 1; }
    mv "$target.part" "$target"
    echo "got $file"
  done
}
size() { wc -c <"$1" | tr -d ' '; }

fetch MOSS-TTS-Local-Transformer-v1.5 d6c6076c164060c822fbc6ef9fce409cb5f99cc6 model \
  __init__.py added_tokens.json chat_template.jinja config.json configuration_moss_tts.py gpt2_decoder.py \
  merges.txt modeling_moss_tts.py processing_moss_tts.py processor_config.json qwen3_decoder.py \
  special_tokens_map.json tokenizer.json tokenizer_config.json vocab.json model.safetensors

fetch MOSS-Audio-Tokenizer-v2 f6e20e543b33d2c252a7ef71bdf8aa71e5ff9169 codec \
  __init__.py config.json configuration_moss_audio_tokenizer.py modeling_moss_audio_tokenizer.py \
  model.safetensors.index.json model-00001-of-00003.safetensors model-00002-of-00003.safetensors \
  model-00003-of-00003.safetensors

echo "MOSS-TTS-Local is ready in $home"
