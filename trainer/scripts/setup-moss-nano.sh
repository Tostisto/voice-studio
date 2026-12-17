#!/usr/bin/env bash
# Installs MOSS-TTS-Nano (Apache-2.0) in its own environment under models/moss-tts-nano.
# Code and weights are pinned to the revisions that were reviewed; re-review before bumping them.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
home="$root/models/moss-tts-nano"
code_revision=dc75ef90620157bc73cd2950614c79b4eba3ee01

mkdir -p "$home"
if [ ! -d "$home/code" ]; then
  git clone -q https://github.com/OpenMOSS/MOSS-TTS-Nano "$home/code"
fi
git -C "$home/code" cat-file -e "$code_revision^{commit}" 2>/dev/null ||
  git -C "$home/code" fetch -q origin "$code_revision"
git -C "$home/code" checkout -q "$code_revision"

[ -d "$home/venv" ] || python3.12 -m venv "$home/venv"
"$home/venv/bin/pip" install -q --upgrade pip
"$home/venv/bin/pip" install -q torch==2.7.0 torchaudio==2.7.0 onnxruntime==1.32.0 \
  numpy==2.5.5 sentencepiece==0.2.3 huggingface_hub==2.8.0 soundfile==0.14.0

"$home/venv/bin/python" -I - "$home/weights" <<'PY'
import sys
from huggingface_hub import snapshot_download

for name, revision in (
    ("MOSS-TTS-Nano-100M-ONNX", "1a901c370ea95b087bb36ed0b6e227c51c9801ef"),
    ("MOSS-Audio-Tokenizer-Nano-ONNX", "ceff0d0749bfb3fa2d61149794ec6feef0d1e1ae"),
):
    snapshot_download(
        f"OpenMOSS-Team/{name}",
        revision=revision,
        local_dir=f"{sys.argv[1]}/{name}",
        allow_patterns=["*.onnx", "*.data", "*.json", "tokenizer.model"],
    )
PY
echo "MOSS-TTS-Nano is ready in $home"
