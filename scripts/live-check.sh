#!/usr/bin/env bash
# Smoke check of the live app from a cloud session (ADR 0038, docs/automation/prod-access.md).
#   scripts/live-check.sh [sha]
# With a sha it first waits until that version is live (the deploy waits for a quiet moment,
# up to 15 minutes), then until the agent's demo household is ready. Then it checks health,
# the demo pages (200, made-up people only) and that closed areas stay closed (403).
# The cloud proxy adds the agent key; never add the header yourself. Exit 0 = all good.
set -euo pipefail
base=${LIVE_URL:-https://daolicious.fly.dev}
want=${1:-}
fail=0

status() { curl -fsS --max-time 20 "$base/ops/status"; }
field() { python3 -c "import json,sys; d=json.load(sys.stdin); print($1)"; }

if ! json=$(status); then
  echo "FAIL /ops/status not reachable (401: key or network secret missing, see prod-access.md)"
  exit 1
fi

if [ -n "$want" ]; then
  for _ in $(seq 1 40); do
    live=$(field "d['version']" <<<"$json")
    [[ "$live" == "$want"* ]] && break
    sleep 30
    json=$(status)
  done
  live=$(field "d['version']" <<<"$json")
  if [[ "$live" != "$want"* ]]; then
    echo "FAIL version $live is live, not $want after 20 minutes (deploy skipped, failed or still waiting)"
    exit 1
  fi
fi

echo "version $(field "d['version'][:7]" <<<"$json"), $(field "d['health']" <<<"$json"), errors last hour: $(field "d['errors']['lastHour']" <<<"$json")"
[ "$(field "d['health']" <<<"$json")" = Healthy ] || { echo "FAIL health"; fail=1; }
# The one machine getting full (wish 17f stage 3) is a warning for the maintainer, not a failure:
# only he decides on limits or more volume, never more machines.
if [ "$(field "(d.get('capacity') or {}).get('tight', False)" <<<"$json")" = True ]; then
  echo "WARN capacity tight: households $(field "d['capacity']['householdPercent']" <<<"$json") % of the limit, volume $(field "d['capacity']['diskUsedPercent']" <<<"$json") % used"
fi

# The demo household is built from about 20 s after a start; pages are 403 until then. It takes
# longer when an import runs first or memory is short (AgentDemoHousehold tries again).
for _ in $(seq 1 60); do
  [ "$(curl -s -o /dev/null -w '%{http_code}' --max-time 20 "$base/")" = 200 ] && break
  sleep 10
done

page=$(mktemp)
for path in / /week /shopping /profile /diary /eating-out /help; do
  code=$(curl -s -o "$page" -w '%{http_code}' --max-time 30 "$base$path")
  if [ "$code" != 200 ]; then
    echo "FAIL $path: $code"; fail=1
  elif ! grep -q 'Alex\|Sam' "$page" && [ "$path" = /profile ]; then
    echo "FAIL $path: demo people missing"; fail=1
  fi
done

recipe=$(grep -o 'href="/recipe/[^"]*"' <(curl -s --max-time 30 "$base/") | head -1 | cut -d'"' -f2 || true)
if [ -n "$recipe" ]; then
  code=$(curl -s -o /dev/null -w '%{http_code}' --max-time 30 "$base$recipe")
  [ "$code" = 200 ] || { echo "FAIL $recipe: $code"; fail=1; }
else
  echo "FAIL no recipe link on /"; fail=1
fi

for path in /import /data/export /ops/backup; do
  code=$(curl -s -o /dev/null -w '%{http_code}' --max-time 20 "$base$path")
  [ "$code" = 403 ] || { echo "FAIL $path should be closed to the agent, got $code"; fail=1; }
done
rm -f "$page"

[ "$fail" = 0 ] && echo "live check ok"
exit "$fail"
