#!/usr/bin/env bash
# Pictures of the native app's main pages, light and dark, for the visual review (18c-3g).
#
#   scripts/app-screens.sh ios <simulator udid> <bundle id>   app already installed
#   scripts/app-screens.sh android <app id>                   app already installed
#   scripts/app-screens.sh fetch <run id> [folder]            pictures of an app.yml run
#
# ios and android run in .github/workflows/app.yml, write out/screens/<platform>-<page>-
# <light|dark>.png and fail when the app is gone after a page or a dark picture is still light.
# Small copies also go into the
# job log, because a cloud session can read logs but not download artifacts; fetch gets them
# from there.
#
# Needs a build with the constant APP_SCREENS (Debug, or -p:AppScreens=true), which opens the
# addresses it is started with. Runs with the bash 3.2 of macOS.
set -euo pipefail

# Name, then the addresses to open one after the other (a sheet lies over its page). Add a
# page when it gets real content in the app. The sheets of the list (/for, /filter, /sort) are
# empty without a signed-in household, so they wait for a made-up one.
PAGES="
ask /
second /
"
OUT=out/screens

start() { # addresses
  if [ "$platform" = ios ]; then
    SIMCTL_CHILD_DAO_OPEN="$1" xcrun simctl launch --terminate-running-process "$device" "$app" >/dev/null
  else
    # One string: adb hands it to the device's shell, which splits it again.
    adb shell "am start -W -S -n '$activity' --es dao.open '$1'" >/dev/null
  fi
}

look() { # light|dark
  if [ "$platform" = ios ]; then
    xcrun simctl ui "$device" appearance "$1"
  else
    adb shell cmd uimode night "$([ "$1" = dark ] && echo yes || echo no)" >/dev/null
  fi
}

shoot() { # file
  if [ "$platform" = ios ]; then
    xcrun simctl io "$device" screenshot "$1" 2>/dev/null
  else
    adb exec-out screencap -p >"$1"
  fi
}

small() { # png, jpg
  if [ "$platform" = ios ]; then
    sips -s format jpeg -s formatOptions 50 -Z 1000 "$1" --out "$2" >/dev/null
  else
    convert "$1" -resize x1000 -quality 50 "$2"
  fi
}

brightness() { # png; mean from 0 to 255, measured on a tiny uncompressed copy
  if [ "$platform" = ios ]; then
    sips -s format bmp -z 32 16 "$1" --out "$OUT/tiny.bmp" >/dev/null
  else
    convert "$1" -resize '16x32!' -type truecolor "BMP3:$OUT/tiny.bmp"
  fi
  python3 -c '
import sys
data = open(sys.argv[1], "rb").read()
start, bits = int.from_bytes(data[10:14], "little"), int.from_bytes(data[28:30], "little")
step = bits // 8
colours = [b for i, b in enumerate(data[start:]) if step == 3 or i % step != step - 1]
print(sum(colours) // len(colours))' "$OUT/tiny.bmp"
  rm "$OUT/tiny.bmp"
}

# The switch reaches the app after anything from a moment to several seconds. A page that did
# not change at all differs by 1 or 2; a sheet over a dimmed page still changes by far more than 20.
shoot_dark() { # file without ending, brightness of the light picture
  local try now
  for try in 1 2 3 4 5; do
    sleep 2
    shoot "$1.png"
    now=$(brightness "$1.png")
    [ "$now" -lt "$(($2 - 20))" ] && return
    echo "Try $try: $(basename "$1") is still light ($now, light picture $2)."
    look dark
  done
  echo "::error::$(basename "$1") is still light 10 s after the switch to dark."
  failed=true
}

running() {
  if [ "$platform" = ios ]; then
    xcrun simctl spawn "$device" launchctl list | grep -F "$app" >/dev/null
  else
    adb shell pidof "$app" >/dev/null
  fi
}

crash_log() {
  if [ "$platform" = ios ]; then
    xcrun simctl spawn "$device" log show --last 2m --style compact \
      --predicate 'process CONTAINS "DAOlicious"' | tail -200 || true
  else
    adb logcat -d -t 400 '*:E' || true
  fi
}

tap() { # text on the screen
  local spot
  adb shell uiautomator dump /sdcard/w.xml >/dev/null 2>&1 || true
  spot=$(adb shell cat /sdcard/w.xml | python3 -c '
import re, sys
for node in re.findall("<node[^>]*>", sys.stdin.read()):
    if "text=\"" + sys.argv[1] + "\"" in node:
        x, y, X, Y = map(int, re.search(r"bounds=.\[(\d+),(\d+)\]\[(\d+),(\d+)\]", node).groups())
        print((x + X) // 2, (y + Y) // 2)
        break' "$1")
  echo "@@tap $1: ${spot:-not there}"
  [ -z "$spot" ] || adb shell input tap $spot
}

take() {
  mkdir -p "$OUT"
  if [ "$platform" = ios ]; then
    local bin; bin=$(xcrun simctl get_app_container "$device" "$app" app)
    echo "@@info signed:"; codesign -d --entitlements - --xml "$bin" 2>&1 | tail -c 2000; echo
    echo "@@info section:"; otool -X -s __TEXT __entitlements "$bin/$(basename "$bin" .app)" | head -20
  fi
  # The first start is the slowest: the system is still busy after booting. A sheet has been
  # seen without its content after 12 s.
  local wait=30 failed=false name addresses file
  # Through descriptor 3: adb would swallow the list from standard input.
  while read -r name addresses <&3; do
    [ -n "$name" ] || continue
    look light
    start "$addresses"
    sleep "$wait"
    wait=20
    file="$OUT/$platform-$name"
    if [ "$platform" = android ]; then adb shell getprop ro.build.version.sdk; adb logcat -d | grep -F '@@probe' || true; fi
    shoot "$file-light.png"
    look dark
    shoot_dark "$file-dark" "$(brightness "$file-light.png")"
    small "$file-light.png" "$file-light.jpg"
    small "$file-dark.png" "$file-dark.jpg"
    if [ "$platform" = android ]; then
      for label in "Get started" "Allow all" "Allow"; do
        tap "$label"; sleep 4
        shoot "$file-$(echo "$label" | tr -d ' ' | tr 'A-Z' 'a-z').png"
        small "$file-$(echo "$label" | tr -d ' ' | tr 'A-Z' 'a-z').png" "$file-$(echo "$label" | tr -d ' ' | tr 'A-Z' 'a-z').jpg"
      done
      sleep 6; shoot "$file-end.png"; small "$file-end.png" "$file-end.jpg"
      echo "@@info"; adb logcat -d | grep -F '@@probe' || true
      adb logcat -b crash -d | tail -60 || true
      adb shell dumpsys activity exit-info "$app" | head -40 || true
      adb shell dumpsys package "$app" | grep -F WRITE_NUTRITION || true
    fi
    if ! running; then
      echo "::error::The app is no longer running after opening: $addresses"
      crash_log
      failed=true
    fi
  done 3<<<"$PAGES"
  for file in "$OUT/$platform"-*.jpg; do
    echo "::group::$(basename "$file")"
    echo "@@screen $(basename "$file")"
    base64 <"$file" | tr -d '\n' | fold -w 1000
    echo
    echo "@@end"
    echo "::endgroup::"
    rm "$file"
  done
  # Only now, so that the pictures of a failed run can be looked at too.
  [ "$failed" = false ]
}

fetch() { # run id, folder
  local run=$1 folder=${2:-$OUT} repo job
  repo=repos/Marvin-Mueller/DAOlicious
  mkdir -p "$folder"
  for job in $(gh api "$repo/actions/runs/$run/jobs?per_page=100" --jq '.jobs[].id'); do
    gh api "$repo/actions/jobs/$job/logs" 2>/dev/null | tr -d '\r' | awk -v folder="$folder" '
      # Every log line starts with a time stamp.
      { sub(/^[^ ]+ /, "") }
      $1 == "@@screen" && $2 ~ /^[a-z0-9-]+\.jpg$/ { file = folder "/" $2 ".b64"; printf "" > file; next }
      $1 == "@@end" { if (file) close(file); file = ""; next }
      file { print > file }' || true
  done
  for file in "$folder"/*.b64; do
    [ -e "$file" ] || { echo "No pictures in the log of run $run." >&2; exit 1; }
    base64 -d "$file" >"${file%.b64}"
    rm "$file"
    echo "${file%.b64}"
  done
}

case "${1:-}" in
  ios)
    platform=ios device=$2 app=$3
    xcrun simctl status_bar "$device" override --time 9:41 --batteryState charged --batteryLevel 100
    take
    ;;
  android)
    platform=android app=$2
    activity=$(adb shell cmd package resolve-activity --brief "$app" | tail -1 | tr -d '\r')
    take
    ;;
  fetch)
    fetch "$2" "${3:-}"
    ;;
  *)
    sed -n '2,/^set /{/^set /d;s/^# \{0,1\}//;p;}' "$0"
    exit 2
    ;;
esac
