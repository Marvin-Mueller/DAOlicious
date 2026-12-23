#!/bin/sh
# Starts DAOlicious in the container. /data is the persistent Fly volume.
set -eu

DB="${Daolicious__DbPath:-/data/recipes.db}"
mkdir -p "$(dirname "$DB")"

# Empty volume (first start): load demo recipes so that the DB has a
# schema. Recipes imported later stay on the volume.
if [ ! -f "$DB" ]; then
    echo "No database found at $DB, creating demo data."
    /app/ingest/.venv/bin/python /app/ingest/seed_demo.py --db "$DB"
fi

# The folder is named after the target framework of Directory.Build.props (e.g. net11.0);
# the image holds exactly one, so no version is written here.
set -- /app/src/DAOlicious.Web/bin/Release/*/DAOlicious.Web.dll
[ -f "$1" ] || { echo "DAOlicious.Web.dll not found under /app/src/DAOlicious.Web/bin/Release" >&2; exit 1; }
cd "$(dirname "$1")"
# exec keeps the process id, so the watchdog's parent is the app.
/app/watchdog.sh "$(dirname "$DB")" &
exec dotnet DAOlicious.Web.dll
