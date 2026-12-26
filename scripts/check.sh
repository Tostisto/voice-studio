#!/usr/bin/env bash
# The one gate: formatting, analyzers (as errors), tests (.NET and web pages).
# Restore audits packages: a known vulnerability (NU190x) is an error.
set -euo pipefail
cd "$(dirname "$0")/.."
./scripts/check-web.sh
dotnet restore
dotnet format --verify-no-changes --no-restore
dotnet build --no-restore
dotnet test --no-build
