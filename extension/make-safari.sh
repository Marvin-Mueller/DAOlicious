#!/usr/bin/env bash
#
# make-safari.sh — builds the DAOlicious extension and installs it as a
# signed Safari app in /Applications. All in one go:
#
#   1. npm run build            → dist/ (incl. icons/)
#   2. safari-web-extension-converter → safari/ (Xcode project)
#   3. Team patch              → DEVELOPMENT_TEAM on ALL targets (otherwise
#                                the converter sets it only on the app, not
#                                on the extension target → signing error)
#   4. xcodebuild              → signed DAOlicious.app
#   5. Copy to /Applications + launch (registers the extension with Safari)
#
# Requires: the full Xcode app and a valid development identity.
# After the run: re-enable it under Safari → Settings → Extensions if needed,
# and allow access for `localhost` (Edit Websites …).

set -euo pipefail

# --- Configuration ----------------------------------------------------------
TEAM_ID="${DAOLICIOUS_TEAM_ID:-AYT83AHXCU}"   # can be overridden via environment variable
APP_NAME="DAOlicious"
BUNDLE_ID="dev.daolicious.extension"
SCHEME="DAOlicious (macOS)"

# Directory of this script (= extension/)
cd "$(dirname "$0")"
EXT_DIR="$PWD"
SAFARI_DIR="$EXT_DIR/safari"
PROJ_DIR="$SAFARI_DIR/$APP_NAME"
PBXPROJ="$PROJ_DIR/$APP_NAME.xcodeproj/project.pbxproj"

echo "==> 1/5  Build extension (esbuild)"
npm run build

echo "==> 2/5  Create Safari wrapper"
rm -rf "$SAFARI_DIR"
xcrun safari-web-extension-converter "$EXT_DIR/dist" \
  --project-location "$SAFARI_DIR" \
  --app-name "$APP_NAME" \
  --bundle-identifier "$BUNDLE_ID" \
  --no-open --no-prompt

echo "==> 3/5  Patch DEVELOPMENT_TEAM ($TEAM_ID) onto all targets"
python3 - "$PBXPROJ" "$TEAM_ID" <<'PY'
import re, sys
path, team = sys.argv[1], sys.argv[2]
lines = open(path).read().split("\n")
out = []
for ln in lines:
    out.append(ln)
    m = re.match(r'(\s*)PRODUCT_BUNDLE_IDENTIFIER = ([^;]+);', ln)
    if m and "DEVELOPMENT_TEAM" not in "".join(out[-3:]):
        out.append(f"{m.group(1)}DEVELOPMENT_TEAM = {team};")
open(path, "w").write("\n".join(out))
print("   DEVELOPMENT_TEAM lines:", "\n".join(out).count(f"DEVELOPMENT_TEAM = {team};"))
PY

echo "==> 4/5  Signed build (xcodebuild)"
rm -rf ~/Library/Developer/Xcode/DerivedData/DAOlicious-* 2>/dev/null || true
cd "$PROJ_DIR"
xcodebuild -project "$APP_NAME.xcodeproj" -scheme "$SCHEME" -configuration Debug \
  -derivedDataPath build \
  -allowProvisioningUpdates \
  DEVELOPMENT_TEAM="$TEAM_ID" CODE_SIGN_STYLE=Automatic \
  build

APP="$PROJ_DIR/build/Build/Products/Debug/$APP_NAME.app"
codesign --verify --deep --strict "$APP" && echo "   Signature consistent."

echo "==> 5/5  Install to /Applications and launch"
rm -rf "/Applications/$APP_NAME.app"
cp -R "$APP" /Applications/
open "/Applications/$APP_NAME.app"

echo ""
echo "Done. In Safari:"
echo "  • Settings → Extensions → enable $APP_NAME"
echo "  • open https://localhost:7061 once, then allow 'localhost'"
echo "  • Options: backend URL https://localhost:7061 + API token"
