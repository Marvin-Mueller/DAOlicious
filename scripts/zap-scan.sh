#!/usr/bin/env bash
# OWASP ZAP baseline scan (passive: spider + header and cookie checks, no attacks) of the
# demo app that scripts/e2e.sh starts (audit 2026-12-19, chapter 9). Runs weekly from
# .github/workflows/zap.yml:  E2E_RUN_CMD="bash scripts/zap-scan.sh" bash scripts/e2e.sh
# Rules that do not apply are set to IGNORE with a reason in scripts/zap-rules.tsv; every
# other warning fails the scan, so the report stays empty.
set -euo pipefail
cd "$(dirname "$0")/.."
url=${E2E_BASE_URL:?E2E_BASE_URL missing}
mkdir -p zap-report
chmod 777 zap-report
docker run --rm --network host -v "$(pwd)/scripts/zap-rules.tsv:/zap/wrk/rules.tsv:ro" \
  -v "$(pwd)/zap-report:/zap/wrk/out" ghcr.io/zaproxy/zaproxy:stable \
  zap-baseline.py -t "$url" -m 2 -c rules.tsv -r out/report.html -J out/report.json -l WARN
