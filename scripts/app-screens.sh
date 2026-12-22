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
recipes /
recipe /recipe/demo-3
why /recipe/demo-3 /recipe/demo-3/why/1
swap /recipe/demo-3 /recipe/demo-3/swap/1
sign-in /sign-in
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

take() {
  mkdir -p "$OUT"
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
    shoot "$file-light.png"
    look dark
    shoot_dark "$file-dark" "$(brightness "$file-light.png")"
    small "$file-light.png" "$file-light.jpg"
    small "$file-dark.png" "$file-dark.jpg"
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

boot() { # api level
  local image="system-images;android-$1;google_apis;x86_64" sdk="$ANDROID_HOME/cmdline-tools/latest/bin"
  adb emu kill >/dev/null 2>&1 || true
  sleep 8
  (yes || true) | "$sdk/sdkmanager" --install "$image" >/dev/null
  echo no | "$sdk/avdmanager" create avd -n "old$1" -k "$image" -d pixel_7 >/dev/null
  emulator -avd "old$1" -no-window -no-audio -no-boot-anim -no-snapshot -gpu swiftshader_indirect >"emulator$1.log" 2>&1 &
  timeout 200 adb wait-for-device shell 'while [ "$(getprop sys.boot_completed)" != 1 ]; do sleep 2; done'
  adb install out/android/*-Signed.apk
  adb shell getprop ro.build.version.release
  sleep 5
}

snap() { # name
  shoot "$OUT/$1.png"
  small "$OUT/$1.png" "$OUT/$1.jpg"
  echo "::group::$1.jpg"
  echo "@@screen $1.jpg"
  base64 <"$OUT/$1.jpg" | tr -d '\n' | fold -w 1000
  echo
  echo "@@end"
  echo "::endgroup::"
}

probe() {
  mkdir -p "$OUT"
  adb shell cmd overlay enable-exclusive --category com.android.internal.systemui.navbar.threebutton
  look light; start "/"; sleep 35
  probe_dark p35
  boot 34
  adb shell cmd overlay enable-exclusive --category com.android.internal.systemui.navbar.threebutton
  look light; start "/"; sleep 35
  probe_dark p34
}

probe_dark() { # name
  adb logcat -c || true
  look dark; sleep 6
  start "/recipe/demo-3"; sleep 20; adb shell pidof "$app" || echo "GONE after dark start"
  snap "$1-recipe-dark"
  adb logcat -b crash -d | tail -60 || true
  adb logcat -d | grep -iE "ActivityManager|ActivityTaskManager|AndroidRuntime|mono" | grep -i daolicious | tail -30 || true
  look light; sleep 6; snap "$1-recipe-to-light"
  adb shell input keyevent BACK; sleep 3; snap "$1-list-after-light"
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
    probe
    ;;
  fetch)
    fetch "$2" "${3:-}"
    ;;
  *)
    sed -n '2,/^set /{/^set /d;s/^# \{0,1\}//;p;}' "$0"
    exit 2
    ;;
esac
