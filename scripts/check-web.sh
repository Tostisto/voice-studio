#!/usr/bin/env bash
# Formatting, lint, types, builds and tests of the three web pages. Both gates run it.
set -euo pipefail
cd "$(dirname "$0")/../web"
[ -d node_modules ] || npm ci --ignore-scripts
npm run format:check
npm run lint
npm run build
npm test
