#!/usr/bin/env bash
# Regenerates the README images in docs/assets/ from the demo app:
# hero (screenshots.png), feature gallery (screens/*.png, light and dark),
# desktop shots and the GitHub social preview. Demo recipes and a made-up household only.
#   scripts/screenshots.sh
# Needs a built solution or the .NET SDK, ingest/.venv (scripts/setup-cloud.sh) and the
# preinstalled Playwright. Run it when a page shown in the README changes visibly.
set -euo pipefail
cd "$(dirname "$0")/.."
root=$(pwd)
port=${SCREENSHOTS_PORT:-5299}
data=$(mktemp -d)
py="$root/ingest/.venv/bin/python"
[ -x "$py" ] || py=python3

"$py" ingest/seed_demo.py --db "$data/recipes.db" >/dev/null
cp e2e/fixtures/market-favourites.json e2e/fixtures/markets.json e2e/fixtures/menus.json "$data/"

# The demo recipes have no photos. For the screenshots only, show them with the CC0
# photos in docs/assets/demo-photos/ (sources in docs/assets/README.md).
mkdir -p "$data/recipe-images"
for photo in docs/assets/demo-photos/*.jpg; do
  [ -e "$photo" ] || continue
  id=$(basename "$photo" .jpg)
  cp "$photo" "$data/recipe-images/"
  "$py" -c 'import sqlite3, sys
db = sqlite3.connect(sys.argv[1])
db.execute("UPDATE recipes SET image_path = ? WHERE id = ?", ("/recipe-images/" + sys.argv[2] + ".jpg", sys.argv[2]))
db.commit()' "$data/recipes.db" "$id"
done
# Never publish a gallery with the drawn placeholder: every demo recipe needs a photo.
missing=$("$py" -c 'import sqlite3, sys
db = sqlite3.connect(sys.argv[1])
print(" ".join(r[0] for r in db.execute("SELECT id FROM recipes WHERE IFNULL(LENGTH(image_path), 0) = 0 ORDER BY id")))' "$data/recipes.db")
[ -z "$missing" ] || { echo "Demo recipes without a photo in docs/assets/demo-photos/: $missing"; exit 1; }

[ -f data/sighi-cache.json ] || export DAOLICIOUS_SIGHI_CACHE="$root/data/sighi-demo.json"

# Always late morning in the household, whenever this runs: greetings and the midnight snack
# follow the clock. Etc/GMT zones count the other way round ("Etc/GMT-9" is UTC+9).
offset=$((10#$(date -u +%H) - 11))
zone=Etc/GMT$([ "$offset" -lt 0 ] || echo +)$offset
export SCREENSHOTS_ZONE="$zone"

ASPNETCORE_ENVIRONMENT=Development Daolicious__TimeZone="$zone" Daolicious__DbPath="$data/recipes.db" \
  Daolicious__Ingest__PythonPath="$(command -v "$py")" \
  dotnet run --project src/DAOlicious.Web --no-launch-profile --urls "http://localhost:$port" \
  > "$data/web.log" 2>&1 &
app=$!
trap 'kill $app 2>/dev/null || true; wait $app 2>/dev/null || true; rm -rf "$data"' EXIT

for _ in $(seq 120); do curl -sf "localhost:$port/healthz" >/dev/null && break; sleep 1; done
curl -sf "localhost:$port/healthz" >/dev/null || { tail -50 "$data/web.log"; echo "App does not start"; exit 1; }

NODE_PATH="${NODE_PATH:-$(npm root -g)}" node scripts/screenshots/capture.cjs "http://localhost:$port" docs/assets

# 256-colour palette keeps the gallery small (about a fifth of the size) with no visible loss.
"$py" -c 'import glob
from PIL import Image
for f in glob.glob("docs/assets/screens/*.png"):
    Image.open(f).quantize(colors=256, method=Image.Quantize.FASTOCTREE).save(f, optimize=True)'
