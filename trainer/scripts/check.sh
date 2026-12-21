#!/usr/bin/env bash
# The one gate: formatting, lint, strict typing, tests.
set -euo pipefail
cd "$(dirname "$0")/.."
.venv/bin/ruff format --check .
.venv/bin/ruff check .
.venv/bin/mypy
.venv/bin/lint-imports --no-cache
.venv/bin/pytest -q
../scripts/check-web.sh
