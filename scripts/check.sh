#!/usr/bin/env bash
# Runs the same checks as the CI (.github/workflows/ci.yml).
#   scripts/check.sh                 everything
#   scripts/check.sh dotnet python   only selected parts
# Parts: guardrails, stylelint, duplication, dotnet, e2e, python, extension, docker (docker only
# on request, needs a Docker daemon). e2e needs a prior dotnet build.
set -euo pipefail
cd "$(dirname "$0")/.."
root=$(pwd)

parts=("$@")
[ ${#parts[@]} -gt 0 ] || parts=(guardrails stylelint duplication dotnet e2e python extension)

step() { printf '\n==> %s\n' "$*"; }

for part in "${parts[@]}"; do
  case "$part" in
    guardrails)
      step "Guardrails"
      bash scripts/guardrails.sh
      ;;
    stylelint)
      step "Stylelint: design tokens instead of raw values"
      bash scripts/stylelint.sh
      ;;
    duplication)
      step "Duplication: no new copy-pasted code (jscpd)"
      bash scripts/duplication.sh
      ;;
    dotnet)
      step ".NET: Build + Tests"
      dotnet build DAOlicious.slnx --nologo -v quiet
      dotnet test DAOlicious.slnx --no-build --nologo -v quiet
      step "Demo data rated as checked in (scripts/demo-data.py)"
      "$root/ingest/.venv/bin/python" scripts/demo-data.py --check
      ;;
    python)
      step "Python ingest: ruff, mypy, pytest"
      py="$root/ingest/.venv/bin"
      [ -x "$py/python" ] || { echo "ingest/.venv missing: run scripts/setup-cloud.sh"; exit 1; }
      (cd ingest && "$py/ruff" check . && "$py/ruff" format --check . \
        && "$py/mypy" daolicious_ingest && "$py/pytest" -q)
      ;;
    extension)
      step "Extension: typecheck, tests, build"
      [ -d extension/node_modules ] || (cd extension && npm ci --no-audit --no-fund)
      (cd extension && npm run -s typecheck && npm test --silent && npm run -s build)
      ;;
    e2e)
      step "E2E: core flows on phone and desktop (Playwright)"
      bash scripts/e2e.sh
      ;;
    docker)
      step "Docker image"
      docker build -t daolicious:check .
      ;;
    *)
      echo "Unknown part: $part (guardrails|stylelint|duplication|dotnet|e2e|python|extension|docker)"; exit 2
      ;;
  esac
done

printf '\nAll green: %s\n' "${parts[*]}"
