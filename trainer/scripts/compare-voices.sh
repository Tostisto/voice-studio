#!/usr/bin/env bash
# Every installed voice reads the same text; open out/compare/index.html to listen.
# Usage: scripts/compare-voices.sh ["text"]   (needs the VoiceStudio API running)
# Environment: VOICE_LANGUAGE (cs if not set): only voices of this language read it.
set -euo pipefail
cd "$(dirname "$0")/.."
VOICE_LANGUAGE="${VOICE_LANGUAGE:-cs}" API="${API:-http://localhost:5016}" TEXT="${1:-Dobrý den, vítejte u našeho pořadu. Dnes si budeme povídat o tom, jak vzniká mluvené slovo.}" \
  python3 -I - <<'PY'
import html, json, os, pathlib, sys, urllib.request

api, text, language = os.environ["API"], os.environ["TEXT"], os.environ["VOICE_LANGUAGE"]
out = pathlib.Path("out/compare")
out.mkdir(parents=True, exist_ok=True)
try:
    voices = json.load(urllib.request.urlopen(f"{api}/api/voices", timeout=30))
except OSError as error:
    sys.exit(f"Cannot reach the VoiceStudio API at {api}: {error}")

rows = []
for voice in voices:
    if voice["language"].partition("-")[0] != language:
        continue
    body = json.dumps({"text": text, "voice": voice["id"]}).encode()
    request = urllib.request.Request(f"{api}/api/speech", body, {"Content-Type": "application/json"})
    name = "".join(c for c in voice["id"] if c.isalnum() or c in "-_")
    (out / f"{name}.wav").write_bytes(urllib.request.urlopen(request, timeout=300).read())
    print(voice["id"])
    rows.append(f"<h2>{html.escape(voice['id'])}</h2><audio controls src='{name}.wav'></audio>")

(out / "index.html").write_text(
    f"<!doctype html><meta charset='utf-8'><title>Voices</title><p lang='{html.escape(language)}'>{html.escape(text)}</p>" + "".join(rows),
    encoding="utf-8",
)
print(f"open {out.resolve()}/index.html")
PY
