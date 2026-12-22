#!/bin/bash
# temporary
app="$1"; bundle=dev.daolicious.app.watchkitapp
plutil -p "$app/Info.plist"; ls -R "$app" | head -40
udid=$(xcrun simctl list devices available -j | python3 -c '
import json,sys
d=json.load(sys.stdin)["devices"]
print(next(x["udid"] for r in sorted((r for r in d if "watchOS" in r),reverse=True) for x in d[r]))')
echo "watch $udid"; xcrun simctl boot "$udid"; xcrun simctl bootstatus "$udid" -b | tail -1
xcrun simctl install "$udid" "$app" || echo install failed
shot(){ xcrun simctl io "$udid" screenshot /tmp/w.png 2>/dev/null; sips -s format jpeg -s formatOptions 60 /tmp/w.png --out /tmp/w.jpg >/dev/null; echo "PIC-$1-BEGIN"; base64 -i /tmp/w.jpg | fold -w 900 | sed "s/^/PIC-$1:/"; echo "PIC-$1-END"; }
for s in 0 1 2; do SIMCTL_CHILD_DAO_SAMPLE=$s xcrun simctl launch --terminate-running-process "$udid" $bundle; sleep 12; shot step$s; done
SIMCTL_CHILD_DAO_TIMERS=1 SIMCTL_CHILD_DAO_SAMPLE=1 xcrun simctl launch --terminate-running-process "$udid" $bundle; sleep 10; shot timers
xcrun simctl launch --terminate-running-process "$udid" $bundle -AppleLanguages '(de)'; sleep 10; shot emptyde
exit 1
