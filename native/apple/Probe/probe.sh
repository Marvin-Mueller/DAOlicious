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
xcodebuild test -project Probe.xcodeproj -scheme ProbeTests -destination "id=$udid" -derivedDataPath /tmp/probe-build -parallel-testing-enabled NO 2>&1 | grep -v '^    ' | grep -E 'PROBE|error|Alert|Button|Testing|failed|passed|\*\*' | tail -60
xcrun simctl spawn "$udid" log show --last 5m --style compact --predicate 'eventMessage CONTAINS[c] "cooking timer" OR (process == "DAOlicious.App" AND (eventMessage CONTAINS[c] "alarm" OR subsystem CONTAINS[c] "alarm")) OR (subsystem CONTAINS[c] "alarmkit") OR (eventMessage CONTAINS "dev.daolicious" AND eventMessage CONTAINS[c] "alarm")' | cut -c1-300 | tail -40
cat /tmp/probe/app.txt | sed 's/^/PROBE app /'; echo
for f in /tmp/probe/*.png; do n=$(basename "$f" .png); sips -s format jpeg -s formatOptions 50 -Z 1000 "$f" --out "/tmp/probe/$n.jpg" >/dev/null; echo "@@screen probe-$n.jpg"; base64 -i "/tmp/probe/$n.jpg" | tr -d '\n' | fold -w 1000; echo; echo "@@end"; done
xcrun simctl shutdown "$udid"; exit 0
