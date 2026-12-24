#!/bin/bash
# Ends the app when it stops answering, so that Fly starts the machine afresh ([[restart]] in
# fly.toml): Fly itself never restarts a machine for a failed health check (ADR 0009).
#
# entrypoint.sh starts it just before it becomes the app, so the parent process is the app.
#   watchdog.sh <data folder>
#
# Bash builtins only: when memory runs out, starting even a small program can take minutes.
# It counts failed tries, not time, because the clock jumps when the suspended machine wakes.
#
# WATCHDOG_TRIES and WATCHDOG_START_TRIES shorten the wait in tests.
set -u
trap '' PIPE

app=$PPID
log="$1/ops/restarts.log"
tries=${WATCHDOG_TRIES:-4}              # up to 15 s each: about a minute without an answer
start_tries=${WATCHDOG_START_TRIES:-60} # 5 s each until it listens: five minutes to start
mkdir -p "$1/ops"
exec {never}<> <(:)

pause() { read -r -t "$1" -u "$never" || true; }

# 0: the app answered, 1: nothing listens (yet), 2: it listens but stays silent.
probe() {
  local web line=""
  { exec {web}<> /dev/tcp/127.0.0.1/8080; } 2>/dev/null || return 1
  printf 'GET /alive HTTP/1.0\r\n\r\n' >&"$web" 2>/dev/null
  read -r -t 10 -u "$web" line
  exec {web}>&-
  [[ $line == HTTP/* ]] || return 2
}

# Every restart in the last hour doubles the patience: an app that is only slow for a while
# must not be restarted over and over.
printf -v now '%(%s)T' -1
history=()
[ -f "$log" ] && mapfile -t history < "$log"
patience=1
for line in "${history[@]}"; do
  at=${line%% *}
  if [[ $at =~ ^[0-9]+$ ]] && ((now - at < 3600 && patience < 16)); then patience=$((patience * 2)); fi
done

failed=0
limit=$((start_tries * patience))
starting=1
while kill -0 "$app" 2>/dev/null; do
  probe
  result=$?
  if ((starting && result != 1)); then
    starting=0
    failed=0
    limit=$((tries * patience))
  fi
  if ((result == 0)); then
    failed=0
    pause 15
    continue
  fi
  failed=$((failed + 1))
  if ((failed >= limit)); then
    available=0
    while read -r name value _; do
      [ "$name" = MemAvailable: ] && available=$value
    done < /proc/meminfo
    echo "Watchdog: no answer $failed times in a row, $available kB memory available. Restarting." >&2
    printf -v now '%(%s)T' -1
    history+=("$now $available")
    kept=$((${#history[@]} > 20 ? ${#history[@]} - 20 : 0))
    printf '%s\n' "${history[@]:kept}" > "$log"
    # Not SIGTERM: the app would then end with code 0, which Fly takes as meant to be. Stores
    # are replaced in one step and SQLite rolls back, so they stay whole; only
    # what is written in place right now can end up cut off (list in ADR 0009).
    kill -KILL "$app"
    exit 0
  fi
  pause 5
done
