#!/usr/bin/env bash
# Start and usage budget check for the automation (docs/automation/limits.md, "Start budget
# and run ledger" and "Weekly usage budget"). Reads the run ledger (the issues with the label
# auto:ledger) and prints one line, for example:
#   ledger=1300 usage=53% rate=3.6%/h pace=1.0%/h factor=0.28 max_parallel=3 new_work=yes
#   fired_60m=1/2 fired_24h=41/44 review_active=1/3 finish_only=yes fire=yes
# ledger: the issue that takes new entries. GitHub refuses comments on an issue that has 2,500, so
#   this script opens the next one in time; entries of the last 24 hours count wherever they are.
# factor: 1 below the weekly usage cap (100 % minus the reserve), 0 at the cap; there is no
#   pacing towards the reset (decided 2026-12-09). new_work=no: the cap is reached, start no new backlog work.
# finish_only=yes (3/4 of the daily fires used, less than 3 points below the usage cap, or the
#   file .automation-finish-only on master): fire only hand-backs and reviews (no fan-out
#   or idea agent, a successor only for a hand-back); "idea" is refused then. The file also prints new_work=no, so
#   no run starts a backlog entry, but it does not block fires for open work.
# reserve=N% (only while the "Reserve exception" of limits.md applies): the reserve in force.
# notice=redeem: near the cap, once per exception; tell the maintainer right away
#   (limits.md, "Reserve exception").
# Exit code 0: a run may be fired. Exit code 1: budget used up (or ledger unreadable or full, or
# this check broke), do not fire. With "review" as the first argument the parallel review limit
# also blocks, and next to active review runs a PR has to wait that no run fired moments ago will
# take (each takes up to 3).
# Usage: scripts/run-budget.sh [dev|review|idea] [--ignore-own-heartbeat <run-id>]
#          [--usage <utilization 0..1 or percent> --resets-at <epoch seconds>] [--no-record]
# --usage/--resets-at: the seven_day utilization and resetsAt of the calling session's newest
# rate_limit_event. The script records them in the ledger (at most every 20 minutes) unless
# --no-record is given.
set -euo pipefail
# Callers read this line: without one they would see no limit at all.
trap 'echo "budget check broke in line $LINENO: new_work=no finish_only=yes fire=no"; exit 1' ERR

kind="${1:-dev}"
shift || true
own_run=""
usage_arg=""
resets_arg=""
record=yes
while [ $# -gt 0 ]; do
  case "$1" in
    --ignore-own-heartbeat) own_run="${2:-}"; shift 2 ;;
    --usage) usage_arg="${2:-}"; shift 2 ;;
    --resets-at) resets_arg="${2:-}"; shift 2 ;;
    --no-record) record=no; shift ;;
    *) echo "unknown argument: $1" >&2; exit 2 ;;
  esac
done

repo="Marvin-Mueller/DAOlicious"
readme="$(dirname "$0")/../docs/automation/limits.md"

now=${RUN_BUDGET_NOW:-$(date -u +%s)}
since=$(date -u -d "@$((now - 86400))" +%Y-%m-%dT%H:%M:%SZ)

# Boost or normal column by date (limits.md "Throughput limits").
boost_until=$(grep -oE 'Boost until [0-9]{4}-[0-9]{2}-[0-9]{2} [0-9]{2}:[0-9]{2} UTC' "$readme" | head -1 | sed -E 's/Boost until (.*) UTC/\1/' || true)
col=2
if [ -n "$boost_until" ] && [ "$now" -lt "$(date -u -d "$boost_until" +%s)" ]; then col=3; fi
limit() { # $1 = start of the row label in the throughput table
  grep -F "| $1" "$readme" | head -1 | awk -F'|' -v c="$((col + 1))" '{gsub(/ /, "", $c); print $c}'
}
max_hour=$(limit "Max fired runs per rolling 60 minutes")
max_day=$(limit "Max fired runs per rolling 24 hours")
max_parallel_table=$(limit "Max developer runs in parallel")
max_review=$(limit "Max review runs in parallel")
reserve=$(limit "Weekly Claude usage kept free for the maintainer" || true)
reserve=${reserve:-10}
# Dated exception, for example "**Reserve exception from 2026-12-21 21:00 until 2026-12-24 12:00 UTC: 2**".
stamp='[0-9]{4}-[0-9]{2}-[0-9]{2} [0-9]{2}:[0-9]{2}'
exception=$(grep -oE "Reserve exception from $stamp until $stamp UTC: [0-9]+" "$readme" | head -1 || true)
if [ -n "$exception" ]; then
  exception_until=$(sed -E 's/.*until (.*) UTC: .*/\1/' <<<"$exception")
  exception_from=$(sed -E 's/.*from (.*) until .*/\1/' <<<"$exception")
  [ "$now" -lt "$(date -u -d "$exception_until UTC" +%s)" ] || exception=""
fi

# Oldest first: stopping before the last page would miss the newest fires.
ledger_since() { # $1 = ISO time; one JSON array per page, from every ledger that changed since
  local number page batch numbers
  numbers=$(jq -r --arg since "$1" '[.[] | select(.updated_at >= $since) | .number] | sort | .[]' <<<"$ledgers")
  for number in $numbers; do
    page=1
    while :; do
      batch=$(gh api "repos/$repo/issues/$number/comments?since=$1&per_page=100&page=$page") || return 1
      # Anyone may comment in a public repository; only the owner's entries count.
      # An answer that is no list must not pass as an empty ledger.
      jq -e --arg owner "${repo%%/*}" 'if type == "array" then map(select(.user.login == $owner)) else error("no list") end' \
        <<<"$batch" || return 1
      [ "$(jq length <<<"$batch")" -eq 100 ] || break
      page=$((page + 1))
    done
  done
}

if [ -n "${RUN_BUDGET_LEDGER_FILE:-}" ]; then # offline test: JSON array of ledger comments
  comments=$(cat "$RUN_BUDGET_LEDGER_FILE"); record=no
else
  ledgers=$(gh api "repos/$repo/issues?labels=auto:ledger&state=all&sort=created&direction=desc&per_page=100") \
    || { echo "ledger unreadable: fire=no"; exit 1; }
  # Early enough that runs which already know the old number can still finish there.
  if [ "$record" = "yes" ] && [ "$(jq '.[0].comments // 0' <<<"$ledgers")" -ge 2300 ] \
    && [ "$(jq -r '.[0].state' <<<"$ledgers")" = "open" ]; then
    body="Run ledger of the automatic development pipeline, continued from #$(jq '.[0].number' <<<"$ledgers"). Agents add one comment per fired run, review heartbeat and fan-out reservation (docs/automation/limits.md, \"Start budget and run ledger\"). Keep it open; humans do not need to read it."
    if next=$(gh api -X POST "repos/$repo/issues" -f title="Automation run ledger" -f "labels[]=auto:ledger" -f body="$body"); then
      ledgers=$(jq --argjson next "$next" '[$next] + .' <<<"$ledgers")
    fi
  fi
  issue=$(jq -r '.[0].number // ""' <<<"$ledgers")
  # A fire that cannot be written down would not count, so there is none.
  if [ -z "$issue" ] || jq -e '.[0] | .locked or .state != "open" or .comments >= 2490' <<<"$ledgers" >/dev/null; then
    echo "ledger missing, closed or full: fire=no"; exit 1
  fi
  comments=$(ledger_since "$since" | jq -s 'add // []') || { echo "ledger unreadable: fire=no"; exit 1; }
fi

# Unlocked PRs that a new review run could review. One with a verdict for its current head is only
# waiting for its merge or for master, so a run fired for it would find nothing to review.
waiting_prs() {
  local open n sha judged total=0
  open=$(gh api "repos/$repo/pulls?state=open&per_page=100" --jq '
    .[] | select(.draft | not) | select(.auto_merge == null)
        | select([.labels[].name] | index("auto:review-requested") and (index("auto:in-progress") | not)
                 and (index("auto:needs-human") | not))
        | "\(.number) \(.head.sha)"') || return 1
  while read -r n sha; do
    [ -n "$n" ] || continue
    judged=$(gh api "repos/$repo/issues/$n/comments?since=$since&per_page=100" --jq "
      any(.[]; .user.login == \"${repo%%/*}\" and (.body | startswith(\"<!-- auto-review verdict=\"))
               and (.body | split(\"\n\")[0] | contains(\"sha=$sha \")))") || judged=false
    [ "$judged" = "true" ] || total=$((total + 1))
  done <<<"$open"
  echo "$total"
}

count() { # $1 = window in seconds
  jq --argjson now "$now" --argjson win "$1" '
    [ .[] | select(.body | startswith("<!-- auto-fire kind="))
          | select((.created_at | fromdateiso8601) > ($now - $win)) ] | length' <<<"$comments"
}
fired_hour=$(count 3600)
fired_day=$(count 86400)

# Weekly usage budget (limits.md "Weekly usage budget"). Readings are ledger comments
#   <!-- auto-usage pct=<0..100> resets=<epoch> -->
# written by runs (through this script) or by hand (the maintainer or the coordinator).
if [ -n "$usage_arg" ]; then
  usage_arg=$(awk -v u="$usage_arg" 'BEGIN { if (u <= 1) u = u * 100; printf "%.1f", u }')
  last_at=$(jq -r '[ .[] | select(.body | startswith("<!-- auto-usage ")) | .created_at ] | last // ""' <<<"$comments")
  if [ "$record" = "yes" ] && [ -n "$resets_arg" ] && { [ -z "$last_at" ] || [ $((now - $(date -u -d "$last_at" +%s))) -ge 1200 ]; }; then
    body="<!-- auto-usage pct=$usage_arg resets=$resets_arg -->"
    gh api -X POST "repos/$repo/issues/$issue/comments" -f body="$body" >/dev/null 2>&1 || true
    comments=$(jq --arg b "$body" --arg at "$(date -u -d "@$now" +%Y-%m-%dT%H:%M:%SZ)" '. + [{body: $b, created_at: $at}]' <<<"$comments")
  fi
fi

# A clear drop between two readings means the usage was reset: the normal reserve is back.
# This looks at the whole exception period, not only the last 24 hours, so the end is lasting.
# An unreadable ledger keeps the normal reserve.
if [ -n "$exception" ]; then
  if [ -n "${RUN_BUDGET_LEDGER_FILE:-}" ]; then
    period=$comments
  else
    period=$(ledger_since "$(date -u -d "$exception_from UTC" +%Y-%m-%dT%H:%M:%SZ)" \
      | jq -s '[add // [] | .[] | select(.body | test("^<!-- auto-(usage|redeem-notice) ")) | {body, created_at}]') || exception=""
  fi
fi
if [ -n "$exception" ]; then
  was_reset=$(jq -r --arg u "$usage_arg" '
    [ .[] | select(.body | startswith("<!-- auto-usage "))
          | { t: .created_at, pct: (.body | capture("pct=(?<p>[0-9.]+)").p | tonumber?) } ]
    | (sort_by(.t) | map(.pct)) + (if $u != "" then [$u | tonumber] else [] end)
    | . as $p | any(range(1; length); $p[.] < $p[. - 1] - 20)' <<<"$period")
  if [ "$was_reset" = "true" ]; then exception=""; else reserve=${exception##* }; fi
fi

usage_line=$(jq -r --argjson now "$now" --arg u "$usage_arg" --arg r "$resets_arg" --argjson reserve "$reserve" '
  [ .[] | select(.body | startswith("<!-- auto-usage "))
        | (.body | split("\n")[0]) as $l
        | { t: (.created_at | fromdateiso8601),
            pct: ($l | capture("pct=(?<p>[0-9.]+)").p | tonumber?),
            resets: (($l | capture("resets=(?<r>[0-9]+)") | .r | tonumber)? // null) } ]
  | sort_by(.t) as $rs
  | (if $u != "" then { t: $now, pct: ($u | tonumber), resets: (if $r != "" then ($r | tonumber) else null end) }
     else ($rs | last) end) as $cur
  | if $cur == null or ($now - $cur.t) > 10800 then "unknown"
    else
      ([ $rs[] | select(.resets != null) | .resets ] | last) as $lastreset
      | ($cur.resets // $lastreset) as $reset
      # Reference reading: the newest one at least 60 minutes older than the current one,
      # at most 4 hours old, from the same week (usage did not drop since).
      | ([ $rs[] | select(.t <= $cur.t - 3600 and .t >= $cur.t - 14400 and .pct <= $cur.pct) ] | last) as $ref
      | (if $ref == null then null else ($cur.pct - $ref.pct) / (($cur.t - $ref.t) / 3600) end) as $rate
      | (100 - $reserve) as $cap
      | (if $reset == null then null else ([($reset - $now) / 3600, 0.5] | max) end) as $hours
      | (if $hours == null then null else (($cap - $cur.pct) / $hours) end) as $pace
      # Full speed until the reserve (decided 2026-12-09): no pacing towards the reset,
      # only a stop at the cap. rate and pace are printed for information.
      | (if $cur.pct >= $cap then 0 else 1 end) as $factor
      | "\($cur.pct) \($rate // "?") \($pace // "?") \($factor) \($cap - $cur.pct)"
    end' <<<"$comments")

usage_info="usage=unknown"
factor=1
if [ "$usage_line" != "unknown" ]; then
  read -r u_pct u_rate u_pace factor headroom <<<"$usage_line"
  fmt() { [ "$1" = "?" ] && echo "?" || awk -v x="$1" 'BEGIN { printf "%.1f", x }'; }
  usage_info="usage=$(awk -v x="$u_pct" 'BEGIN { printf "%.0f", x }')% rate=$(fmt "$u_rate")%/h pace=$(fmt "$u_pace")%/h factor=$(awk -v x="$factor" 'BEGIN { printf "%.2f", x }')"
fi
scale() { # $1 = table limit; at least 1 unless the factor is 0
  awk -v l="$1" -v f="$factor" 'BEGIN { v = int(l * f); if (v < 1 && f > 0) v = 1; print v }'
}
max_hour=$(scale "$max_hour") # the 24-hour cap protects session starts and stays unscaled
max_parallel=$(scale "$max_parallel_table")
new_work=yes
awk -v f="$factor" 'BEGIN { exit !(f > 0) }' || new_work=no

review_active=$(jq -r --argjson now "$now" --arg own "$own_run" '
  [ .[] | .body | split("\n")[0]
        | select(startswith("<!-- auto-review-active "))
        | select(($own == "") or (contains("run=" + $own + " ") | not))
        # Written by hand: seconds or the zone may be missing, and one slip must not stop every other run.
        | capture("until=(?<d>[0-9-]+T[0-9]{2}:[0-9]{2})(?<s>:[0-9]{2})?(\\.[0-9]+)?(Z|\\+00:00)?( |$)")
        | "\(.d)\(.s // ":00")Z"
        | select((fromdateiso8601? // 0) > $now) ] | length' <<<"$comments")
# A fired review run needs a few minutes until its heartbeat shows; count it from the start.
review_starting=$(jq -r --argjson now "$now" '
  def recent(p): [ .[] | select(.body | startswith(p))
    | select((.created_at | fromdateiso8601) > ($now - 600)) ] | length;
  [recent("<!-- auto-fire kind=review") - recent("<!-- auto-review-active "), 0] | max' <<<"$comments")

finish_only=no
[ $((fired_day * 4)) -lt $((max_day * 3)) ] || finish_only=yes
# Close to the reserve: finish what is open instead of starting runs that cannot finish.
[ -n "${headroom:-}" ] && awk -v h="$headroom" 'BEGIN { exit !(h < 3) }' && finish_only=yes

# The first run that sees the end of the exception near tells the maintainer; the marker keeps
# later runs quiet. Only with a live reading, so that a run without a meter does not use it up.
extra=""
if [ -n "$exception" ]; then
  extra=" reserve=$reserve%"
  if [ -n "$usage_arg" ] && [ "$record" = "yes" ] && awk -v h="${headroom:-100}" 'BEGIN { exit !(h < 3) }' \
    && ! jq -e 'any(.[]; .body | startswith("<!-- auto-redeem-notice "))' <<<"$period" >/dev/null \
    && gh api -X POST "repos/$repo/issues/$issue/comments" -f body="<!-- auto-redeem-notice pct=$usage_arg -->" >/dev/null 2>&1; then
    extra="$extra notice=redeem"
  fi
fi

fire=yes
[ "$fired_hour" -lt "$max_hour" ] || fire=no
[ "$fired_day" -lt "$max_day" ] || fire=no
review_runs=$((review_active + review_starting))
if [ "$kind" = "review" ] && [ "$review_runs" -gt 0 ]; then
  if [ "$review_runs" -ge "$max_review" ]; then
    fire=no
  else
    # A working run only looks for new PRs once its slowest reviewer is back, often after more
    # than an hour, so it does not count as somebody who will take this one.
    waiting=${RUN_BUDGET_WAITING:-$(waiting_prs)} || waiting=0
    [ "$waiting" -gt $((review_starting * 3)) ] || fire=no
  fi
fi
if [ "$kind" = "idea" ] && [ "$finish_only" = "yes" ]; then fire=no; fi
[ "$new_work" = "yes" ] || fire=no
# The maintainer's finish-only switch: open PRs still get finished, reviewed and merged.
if git -C "$(dirname "$0")/.." cat-file -e origin/master:.automation-finish-only 2>/dev/null; then
  finish_only=yes
  new_work=no
  if [ "$kind" = "idea" ]; then fire=no; fi
fi

echo "ledger=${issue:-file} $usage_info$extra max_parallel=$max_parallel new_work=$new_work fired_60m=$fired_hour/$max_hour fired_24h=$fired_day/$max_day review_active=$review_active/$max_review finish_only=$finish_only fire=$fire"
if [ "$fire" = "yes" ]; then exit 0; else exit 1; fi
