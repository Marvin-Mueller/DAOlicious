#!/usr/bin/env bash
# Copy/paste detection with jscpd (config: .jscpd.json, see docs/automation/README.md).
#   scripts/duplication.sh [BASE]   gate: fail on clones that BASE does not have yet
#                                   (default: merge base with origin/master). Existing
#                                   duplication never fails, moved code is not "new".
#   scripts/duplication.sh report   every clone, tests included, as console output plus
#                                   a markdown report in jscpd-report/ (weekly cleanup).
# Intentional duplication (rare): wrap it in `jscpd:ignore-start` / `jscpd:ignore-end`
# comments and say why in the comment.
set -euo pipefail
cd "$(dirname "$0")/.."

version=5.4.3
jscpd=(npx --yes "jscpd@$version" -c .jscpd.json --no-tips --no-colors)

if [ "${1:-}" = "report" ]; then
  # Tests and E2E count here: copy-paste there is cleanup material, not a gate.
  exec "${jscpd[@]}" --reporters console,markdown --output jscpd-report \
    src tests ingest/daolicious_ingest ingest/tests extension/src extension/tests e2e/tests
fi

log=$(mktemp)
base="${1:-}"
if [ -z "$base" ]; then
  git rev-parse -q --verify origin/master >/dev/null || git fetch -q origin master
  base=$(git merge-base origin/master HEAD)
fi
echo "New duplication compared with $(git rev-parse --short "$base"):"
if ! "${jscpd[@]}" --reporters console --baseline-from-ref "$base" --fail-on-new-clones \
  >"$log" 2>&1; then
  # Show only the new clones, not the whole list of known ones.
  grep -A2 '\[NEW\]' "$log" || cat "$log"
  echo "::error::New copy-pasted code (clones marked [NEW] above). Extract a shared"\
    "helper, component or CSS class instead of copying; see docs/automation/README.md."
  exit 1
fi
tail -n 2 "$log"
echo "Duplication ok"
