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

cd /app/src/DAOlicious.Web/bin/Release/net11.0
exec dotnet DAOlicious.Web.dll
