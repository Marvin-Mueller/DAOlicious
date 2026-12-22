#!/bin/bash
# temporary
app="$1"; cd "$(dirname "$0")"; rm -rf /tmp/probe; mkdir -p /tmp/probe
ls "$app/PlugIns" "$app/Frameworks" "$app/timer.wav"; plutil -p "$app/PlugIns/DAOliciousWidgets.appex/Info.plist"; codesign -dv "$app/PlugIns/DAOliciousWidgets.appex" 2>&1 | head -5
udid=$(xcrun simctl list devices available -j | python3 -c '
import json, sys
devices = json.load(sys.stdin)["devices"]
ios = sorted((r for r in devices if "iOS" in r), reverse=True)
print(next(d["udid"] for r in ios for d in devices[r] if d["name"].startswith("iPhone") and not any(w in d["name"] for w in ("Duo", "Fold"))))')
xcrun simctl boot "$udid"; xcrun simctl bootstatus "$udid" -b | tail -1
xcrun simctl install "$udid" "$app"
said() { sed "s/^/PROBE app $1 /" "$(xcrun simctl get_app_container "$udid" dev.daolicious.app data)"/Library/probe.txt || find "$(xcrun simctl get_app_container "$udid" dev.daolicious.app data)" -name probe.txt; }
plutil -p "$app/Info.plist" | grep -iE 'alarm|LiveAct'
SIMCTL_CHILD_DAO_TIMER=150 xcrun simctl launch "$udid" dev.daolicious.app; sleep 40; said ungranted
xcrun simctl io "$udid" screenshot /tmp/probe/0-ungranted.png
xcrun simctl privacy 2>&1 | tail -30
xcrun simctl terminate "$udid" dev.daolicious.app; xcrun simctl privacy "$udid" grant all dev.daolicious.app
xcodebuild test -project Probe.xcodeproj -scheme ProbeTests -destination "id=$udid" -derivedDataPath /tmp/probe-build -parallel-testing-enabled NO 2>&1 | grep -v '^    ' | grep -E 'PROBE|error|Alert|Button|Testing|failed|passed|\*\*' | tail -60
xcrun simctl spawn "$udid" log show --last 8m --style compact --predicate 'eventMessage CONTAINS[c] "cooking timer" OR (process == "DAOlicious.App" AND (eventMessage CONTAINS[c] "alarm" OR subsystem CONTAINS[c] "alarm")) OR (subsystem CONTAINS[c] "alarmkit") OR (eventMessage CONTAINS "dev.daolicious" AND eventMessage CONTAINS[c] "alarm")' | cut -c1-300 | tail -40
said tested
for f in /tmp/probe/*.png; do n=$(basename "$f" .png); sips -s format jpeg -s formatOptions 50 -Z 1000 "$f" --out "/tmp/probe/$n.jpg" >/dev/null; echo "@@screen probe-$n.jpg"; base64 -i "/tmp/probe/$n.jpg" | tr -d '\n' | fold -w 1000; echo; echo "@@end"; done
xcrun simctl shutdown "$udid"; exit 0
