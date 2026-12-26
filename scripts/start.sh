#!/usr/bin/env bash
# Starts everything with Aspire: the APIs, their pages, and Voice Trainer if it is set up. Ctrl+C stops all.
set -euo pipefail
cd "$(dirname "$0")/.."
[ -d web/node_modules ] || (cd web && npm ci --ignore-scripts)
echo "Voice Studio  http://localhost:5026"
echo "Voice Lab     http://localhost:5027"
echo "Voice Trainer http://localhost:5028"
exec dotnet run --project src/VoiceStudio.AppHost --launch-profile https
