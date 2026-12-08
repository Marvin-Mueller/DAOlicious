#!/usr/bin/env bash
# Start budget check for the automation (docs/automation/README.md, "Start budget and run ledger").
# Reads the run ledger (issue #322) and prints one line, for example:
#   fired_60m=3/8 fired_24h=41/160 review_active=no finish_only=no fire=yes
# finish_only=yes: three quarters of the daily budget are used, so fire only hand-backs and
# reviews (no fan-out, successor or idea agent); "idea" is refused then.
# Exit code 0: a run may be fired. Exit code 1: budget used up (or ledger unreadable),
# do not fire. With "review" as the first argument an active review run also blocks.
# Usage: scripts/run-budget.sh [dev|review|idea] [--ignore-own-heartbeat <run-id>]
set -euo pipefail

kind="${1:-dev}"
own_run=""
if [ "${2:-}" = "--ignore-own-heartbeat" ]; then own_run="${3:-}"; fi

repo="Marvin-Mueller/DAOlicious"
issue=322
readme="$(dirname "$0")/../docs/automation/README.md"

now=$(date -u +%s)
since=$(date -u -d "@$((now - 86400))" +%Y-%m-%dT%H:%M:%SZ)

# Boost or normal column by date (README "Throughput limits").
boost_until=$(grep -oE 'Boost until [0-9]{4}-[0-9]{2}-[0-9]{2} [0-9]{2}:[0-9]{2} UTC' "$readme" | head -1 | sed -E 's/Boost until (.*) UTC/\1/')
col=2
if [ -n "$boost_until" ] && [ "$now" -lt "$(date -u -d "$boost_until" +%s)" ]; then col=3; fi
limit() { # $1 = start of the row label in the throughput table
  grep -F "| $1" "$readme" | head -1 | awk -F'|' -v c="$((col + 1))" '{gsub(/ /, "", $c); print $c}'
}
max_hour=$(limit "Max fired runs per rolling 60 minutes")
max_day=$(limit "Max fired runs per rolling 24 hours")

comments=$(for page in 1 2 3 4; do
  gh api "repos/$repo/issues/$issue/comments?since=$since&per_page=100&page=$page" || exit 2
done | jq -s 'add // []') || { echo "ledger unreadable: fire=no"; exit 1; }

count() { # $1 = window in seconds
  jq --argjson now "$now" --argjson win "$1" '
    [ .[] | select(.body | startswith("<!-- auto-fire kind="))
          | select((.created_at | fromdateiso8601) > ($now - $win)) ] | length' <<<"$comments"
}
fired_hour=$(count 3600)
fired_day=$(count 86400)

review_active=$(jq -r --argjson now "$now" --arg own "$own_run" '
  [ .[] | .body | split("\n")[0]
        | select(startswith("<!-- auto-review-active "))
        | select(($own == "") or (contains("run=" + $own + " ") | not))
        | capture("until=(?<u>[0-9TZ:-]+)").u
        | select((sub("\\.[0-9]+Z$"; "Z") | fromdateiso8601) > $now) ] | if length > 0 then "yes" else "no" end' <<<"$comments")

finish_only=no
[ $((fired_day * 4)) -lt $((max_day * 3)) ] || finish_only=yes

fire=yes
[ "$fired_hour" -lt "$max_hour" ] || fire=no
[ "$fired_day" -lt "$max_day" ] || fire=no
if [ "$kind" = "review" ] && [ "$review_active" = "yes" ]; then fire=no; fi
if [ "$kind" = "idea" ] && [ "$finish_only" = "yes" ]; then fire=no; fi

echo "fired_60m=$fired_hour/$max_hour fired_24h=$fired_day/$max_day review_active=$review_active finish_only=$finish_only fire=$fire"
[ "$fire" = "yes" ]
