#!/usr/bin/env bash
# Builds piper1-gpl's training code in its own environment under models/piper-training and downloads the
# base voice of one language (850 MB). Run it once for every language you train.
#
#   scripts/setup-piper-training.sh [cs|en]
#
# piper1-gpl and espeak-ng are GPL-3.0: they stay in that ignored folder, never in our source.
# Code is pinned to the reviewed revision; re-review before bumping it.
# Needs git, python3.12 and a C and C++ compiler: the Xcode command line tools on macOS, or build-essential,
# python3.12-venv and python3.12-dev on Debian, Ubuntu and WSL. No sudo.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
language="${1:-cs}"
python3.12 -I "$root/training/language.py" "$language" locale >/dev/null
home="$root/models/piper-training"
code="$home/piper1-gpl"
revision=d38c23a6bfcd8f35341a01f44136883a622402bd # v1.9.2

mkdir -p "$home"
if [ ! -d "$code" ]; then
  git clone -q https://github.com/OHF-Voice/piper1-gpl.git "$code"
fi
git -C "$code" cat-file -e "$revision^{commit}" 2>/dev/null || git -C "$code" fetch -q origin "$revision"
git -C "$code" checkout -q "$revision"

[ -d "$home/venv" ] || python3.12 -m venv "$home/venv"
export VIRTUAL_ENV="$home/venv"
export PATH="$home/venv/bin:$PATH"
constraints="$code/.github/constraints.txt" # upstream's own CI pins
python -m pip install -q --upgrade pip
python -m pip install -q -c "$constraints" cmake ninja scikit-build setuptools wheel
(cd "$code" && python -m pip install -q -c "$constraints" -e '.[train]')
(cd "$code" && ./build_monotonic_align.sh)
(cd "$code" && python setup.py -q build_ext --inplace)

"$home/venv/bin/python" -I -c 'import piper_tts.espeakbridge, piper_tts.train.vits.lightning'
SSL_CERT_FILE="$(python -m certifi)" "$home/venv/bin/python" -I "$root/training/fetch_base.py" "$language"
echo "Piper training tools are ready in $home"
