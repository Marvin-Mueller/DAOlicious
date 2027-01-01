#!/usr/bin/env bash
# End-to-end tests of the core flows (phone + desktop) against the demo app.
#   scripts/e2e.sh            build, seed demo DB, start app, run Playwright
# Expects a built solution (dotnet build) and ingest/.venv (or python3 with the
# ingest package installed, as in CI). Browser: system Chrome in CI, otherwise
# the Playwright Chromium of this machine.
set -euo pipefail
cd "$(dirname "$0")/.."
root=$(pwd)
port=${E2E_PORT:-5241}
# A second household on the next port that starts without favourite markets, for the
# states the shared demo household never reaches (specs named *.fresh.spec.ts).
fresh_port=$((port + 1))
data=$(mktemp -d)
fresh=$(mktemp -d)
# A third household that came home from shopping 20 minutes ago (trip-goes-home.fresh.spec.ts) and
# has not used the diary for three months (unused-area.spec.ts): its pantry must not be empty, the
# fresh one's has to be. Its big shopping is always tomorrow's weekday (week-proposal.fresh.spec.ts),
# with two more green dinners to propose.
trip_port=$((port + 3))
trip=$(mktemp -d)
# A fourth one with recipes and nothing else: a new household that is still settling in (ADR 0099).
new=$(mktemp -d)
py="$root/ingest/.venv/bin/python"
[ -x "$py" ] || py=python3

# Without the food table (private repo DAOlicious-data, ADR 0016) the seed, edits and imports
# use the demo excerpt; set before seeding, so the demo recipes get nutrition values and scores.
[ -f data/nutrition-cache.json ] || export DAOLICIOUS_NUTRITION_TABLE="$root/data/nutrition-demo.json"

"$py" ingest/seed_demo.py --db "$data/recipes.db" --journey >/dev/null
# One made-up favourite market, so the trip and its walking order can be tapped through.
cp e2e/fixtures/market-favourites.json "$data/market-favourites.json"
# Three made-up nearby markets of two chains, so the chain chips can be tapped through.
cp e2e/fixtures/markets.json "$data/markets.json"
# One made-up menu (wish 14c), rated with the demo excerpt: no vision call in tests.
cp e2e/fixtures/menus.json "$data/menus.json"
# A menu draft as the vision call would leave it, to check and rate in the review (no API key).
mkdir -p "$data/import-drafts/0000000000000000000000000000014c"
cp e2e/fixtures/menu-draft/menu.json "$data/import-drafts/0000000000000000000000000000014c/"
# The same read menu, left behind on the status page: the menu page lists it as still to check.
mkdir -p "$data/import-drafts/0000000000000000000000000000014d"
cp e2e/fixtures/menu-draft/menu.json "$data/import-drafts/0000000000000000000000000000014d/"
"$py" ingest/seed_demo.py --db "$fresh/recipes.db" >/dev/null
cp "$fresh/recipes.db" "$trip/recipes.db"
"$py" -c 'import json, sqlite3, sys
from datetime import UTC, date, datetime, timedelta
from pathlib import Path
from zoneinfo import ZoneInfo
folder = Path(sys.argv[1])
ticked = (datetime.now(UTC) - timedelta(minutes=20)).isoformat()
line = {"amount": None, "unit": None, "replaces": None, "forPeople": [], "noSubstituteKnown": False,
        "recipeId": None, "recipeTitle": None, "done": True, "doneAt": ticked}
(folder / "shopping-list.json").write_text(json.dumps(
    [{"id": f"trip-{name.lower()}", "name": name, **line} for name in ("Kartoffeln", "Reis", "Butter")]))
(folder / "pantry.json").write_text(json.dumps(
    [{"key": "salz", "name": "Salz", "amounts": [], "department": "other", "added": date.today().isoformat()}]))
(folder / "area-use.json").write_text(json.dumps([{"since": (date.today() - timedelta(days=90)).isoformat(),
    "areas": [{"area": area, "kept": True} for area in ("WeekPlan", "Shopping")]}]))
here = datetime.now(ZoneInfo("Europe/Zurich")).replace(hour=12, minute=0, second=0, microsecond=0)
(folder / "market-walks.json").write_text(json.dumps(
    [{"marketId": "", "item": f"item{line}", "department": "other", "at": (here + timedelta(days=1 - 7 * week, minutes=line)).isoformat()}
     for week in (1, 2, 3) for line in range(5)]))
db = sqlite3.connect(folder / "recipes.db")
columns = [row[1] for row in db.execute("PRAGMA table_info(recipes)")]
for number, title in enumerate(("Ofenkartoffeln mit Kräuterquark", "Gemüsereis aus der Pfanne"), 1):
    new = {"id": f"?||{number}", "title": "?"}
    db.execute(f"INSERT INTO recipes SELECT {chr(44).join(new.get(c, c) for c in columns)} FROM recipes WHERE id = ?",
               ["dinner-", title, "green-haehnchen-reis"])
db.commit()' "$trip"
cp "$fresh/recipes.db" "$new/recipes.db"
cp e2e/fixtures/markets.json "$fresh/markets.json"
# The fresh household shows its demo recipes with the CC0 demo photos (as scripts/screenshots.sh),
# so the photo shelves of the recipe list (wish 49h) can be tapped through.
mkdir -p "$fresh/recipe-images"
cp docs/assets/demo-photos/*.jpg "$fresh/recipe-images/"
"$py" -c 'import sqlite3, sys
db = sqlite3.connect(sys.argv[1])
db.execute("UPDATE recipes SET image_path = \x27/recipe-images/\x27 || id || \x27.jpg\x27")
db.commit()' "$fresh/recipes.db"
# Two finds as the nightly search would leave them (ADR 0094), rated like a demo recipe that
# suits everybody. Their addresses do not exist, so a tap starts an import that asks no portal.
"$py" -c 'import json, sys
from datetime import date
from daolicious_ingest import discover_store, write_db
db = write_db.connect(sys.argv[1])
flags, version = db.execute(
    "SELECT flags_json, flags_version FROM recipes WHERE id = \x27green-haehnchen-reis\x27").fetchone()
for number, title in enumerate(("Reispfanne vom Portal", "Kartoffelpfanne vom Portal"), 1):
    discover_store.store(db, "Fooby", {
        "id": f"find-{number}", "source_url": f"https://portal.invalid/rezept/{number}", "title": title,
        "total_time_minutes": 25, "flags": json.loads(flags), "flags_version": version,
    }, date.today().isoformat())
db.commit()' "$fresh/recipes.db"
# Names for "From the web": two addresses that do not exist and one whose picture the test answers itself.
# Today counts as searched, so the nightly search, which has to be on to show them, asks no portal.
"$py" -c 'import sys
from datetime import date
from daolicious_ingest import discover, web_recipes, write_db
db = write_db.connect(sys.argv[1])
web_recipes.store(db, "Fooby", [
    "https://portal.invalid/rezept/paella",
    "https://portal.invalid/rezept/paella-mit-linsen",
    "https://fooby.ch/de/rezepte/1/paella-mit-kartoffeln",
])
for portal in discover.PORTALS:
    discover._set_meta(db, discover._DAY_PREFIX + portal.name, date.today().isoformat())
db.commit()' "$fresh/recipes.db"

# Without the full SIGHI list (private repo DAOlicious-data, ADR 0016) edits and
# imports are scored with the demo excerpt, like the seed.
[ -f data/sighi-cache.json ] || export DAOLICIOUS_SIGHI_CACHE="$root/data/sighi-demo.json"
[ -f data/nutrition-cache.json ] || export DAOLICIOUS_NUTRITION_TABLE="$root/data/nutrition-demo.json"

# Product lookups never leave the machine: a closed local port instead of Open Food Facts, so
# a scan of an unknown barcode always ends "could not look it up" and the stored demo
# products are never replaced by a refresh, with or without a network (CI has one).
export DAOLICIOUS_PRODUCT_API_URL="http://127.0.0.1:9/{code}.json"

# The app runs the ingest for imports and edits with the same Python as the seed.
# The seasonal marks (ADR 0039) test a fixed month, so specs do not depend on the calendar:
# July, when Swiss potatoes and tomatoes are fresh.
# A throwaway push key, so the reminder settings work (no push service is ever called: the
# specs stand in for the browser's push subscription).
VAPID_PRIVATE_KEY="$(openssl ecparam -name prime256v1 -genkey -noout | openssl pkcs8 -topk8 -nocrypt -outform DER | base64 -w0)" \
ASPNETCORE_ENVIRONMENT=Development Daolicious__DbPath="$data/recipes.db" Daolicious__SeasonMonth=7 \
  Daolicious__Ingest__PythonPath="$(command -v "$py")" \
  dotnet run --project src/DAOlicious.Web --no-build --no-launch-profile --urls "http://localhost:$port" \
  > "$data/web.log" 2>&1 &
app=$!
# The fresh household also drafts recipes with a fixed answer instead of Claude (wish 28c):
# the reading job runs for real, only the model's reply comes from the fixture file,
# written piece by piece like a real one (about 3 s; one asked for as a whole takes as long).
ASPNETCORE_ENVIRONMENT=Development Daolicious__DbPath="$fresh/recipes.db" Daolicious__SeasonMonth=7 \
  Daolicious__SpeechPath="$root/e2e/fixtures/speech" \
  Daolicious__Ingest__PythonPath="$(command -v "$py")" DAOLICIOUS_LLM_FIXTURE="$root/e2e/fixtures/generated-draft.json" DAOLICIOUS_LLM_FIXTURE_PAUSE=0.03 \
  Daolicious__Ingest__DiscoverRecipes=true \
  dotnet run --project src/DAOlicious.Web --no-build --no-launch-profile --urls "http://localhost:$fresh_port" \
  > "$fresh/web.log" 2>&1 &
fresh_app=$!
ASPNETCORE_ENVIRONMENT=Development Daolicious__DbPath="$trip/recipes.db" \
  Daolicious__Ingest__PythonPath="$(command -v "$py")" \
  dotnet run --project src/DAOlicious.Web --no-build --no-launch-profile --urls "http://localhost:$trip_port" \
  > "$trip/web.log" 2>&1 &
trip_app=$!
new_port=$((port + 4))
ASPNETCORE_ENVIRONMENT=Development Daolicious__DbPath="$new/recipes.db" Daolicious__SeasonMonth=7 \
  dotnet run --project src/DAOlicious.Web --no-build --no-launch-profile --urls "http://localhost:$new_port" \
  > "$new/web.log" 2>&1 &
new_app=$!
# The native app's content (tests/DAOlicious.AppPages.Host), for app-pages.spec.ts.
app_pages_port=$((port + 2))
dotnet build tests/DAOlicious.AppPages.Host --nologo -v quiet -p:RunAnalyzers=false -p:EnforceCodeStyleInBuild=false
ASPNETCORE_ENVIRONMENT=Development dotnet run --project tests/DAOlicious.AppPages.Host --no-build --no-launch-profile \
  --urls "http://localhost:$app_pages_port" > "$data/app-pages.log" 2>&1 &
app_pages=$!
# Wait for both apps to exit before removing their folders: a dying app can still write a store
# file, and a failing rm in the trap turns a green run red.
trap 'kill $app $fresh_app $trip_app $new_app $app_pages 2>/dev/null || true; wait $app $fresh_app $trip_app $new_app $app_pages 2>/dev/null || true; rm -rf "$data" "$fresh" "$trip" "$new" || true' EXIT

for p in "$port" "$fresh_port" "$trip_port" "$new_port" "$app_pages_port"; do
  for _ in $(seq 60); do curl -sf "localhost:$p/healthz" >/dev/null && break; sleep 1; done
done
curl -sf "localhost:$port/healthz" >/dev/null || { cat "$data/web.log"; echo "App does not start"; exit 1; }
curl -sf "localhost:$fresh_port/healthz" >/dev/null || { cat "$fresh/web.log"; echo "Fresh app does not start"; exit 1; }
curl -sf "localhost:$trip_port/healthz" >/dev/null || { cat "$trip/web.log"; echo "Trip app does not start"; exit 1; }
curl -sf "localhost:$new_port/healthz" >/dev/null || { cat "$new/web.log"; echo "New app does not start"; exit 1; }

curl -sf "localhost:$app_pages_port/healthz" >/dev/null || { cat "$data/app-pages.log"; echo "App pages do not start"; exit 1; }

# Where a spec puts what the ingest would have read (a scanned form, shopping-abroad.fresh.spec.ts).
export E2E_FRESH_DATA="$fresh"

# E2E_RUN_CMD runs another check against the two demo apps instead of Playwright (the weekly
# security scan, .github/workflows/zap.yml); it gets E2E_BASE_URL and E2E_FRESH_URL.
if [ -n "${E2E_RUN_CMD:-}" ]; then
  E2E_BASE_URL="http://localhost:$port" E2E_FRESH_URL="http://localhost:$fresh_port" bash -c "$E2E_RUN_CMD" \
    || { grep -m 10 -A 4 '^fail:' "$data/web.log" || true; tail -50 "$data/web.log"; exit 1; }
  exit 0
fi

cd e2e
[ -d node_modules ] || npm ci --no-audit --no-fund
E2E_BASE_URL="http://localhost:$port" E2E_FRESH_URL="http://localhost:$fresh_port" \
  E2E_TRIP_URL="http://localhost:$trip_port" E2E_NEW_URL="http://localhost:$new_port" E2E_APP_PAGES_URL="http://localhost:$app_pages_port" npx playwright test "$@" \
  || { tail -50 "$data/web.log"; tail -20 "$fresh/web.log"; exit 1; }
