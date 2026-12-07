#!/usr/bin/env bash
# Uploads the local recipe DB including images to the Fly.io volume of DAOlicious.
#
#   scripts/upload-data.sh            # data/recipes.db + data/recipe-images
#   scripts/upload-data.sh --yes      # without confirmation
#
# Requirements: flyctl (logged in via `fly auth login`), sqlite3, tar.
# The DB on the server is replaced; the old version stays in /data/backups.
set -euo pipefail

APP="${FLY_APP:-daolicious}"
REPO_ROOT="$(cd "$(dirname "$0")/.." && pwd)"
DB="$REPO_ROOT/data/recipes.db"
IMAGES="$REPO_ROOT/data/recipe-images"
REMOTE_BUNDLE="/data/upload-bundle.tar.gz"

for tool in fly sqlite3 tar; do
    command -v "$tool" >/dev/null || { echo "$tool missing (flyctl: brew install flyctl)" >&2; exit 1; }
done
[ -f "$DB" ] || { echo "No DB at $DB" >&2; exit 1; }

RECIPES="$(sqlite3 "$DB" 'select count(*) from recipes')"
echo "Uploading $RECIPES recipes to $APP. The DB on the server will be replaced (backup is kept)."
if [ "${1:-}" != "--yes" ]; then
    read -r -p "Continue? [y/N] " answer
    [[ "$answer" =~ ^[jJyY]$ ]] || exit 1
fi

STAGE="$(mktemp -d)"
trap 'rm -rf "$STAGE"' EXIT
# .backup yields a consistent state, even while a local import is running.
sqlite3 "$DB" ".backup '$STAGE/recipes.db'"
if [ -d "$IMAGES" ]; then
    cp -R "$IMAGES" "$STAGE/recipe-images"
fi
COPYFILE_DISABLE=1 tar -czf "$STAGE/bundle.tar.gz" -C "$STAGE" recipes.db $( [ -d "$STAGE/recipe-images" ] && echo recipe-images )

MACHINE="$(fly machine list --app "$APP" --json | python3 -c 'import json,sys; ms=json.load(sys.stdin); assert len(ms)==1, f"expected exactly 1 machine, found {len(ms)}"; print(ms[0]["id"])')"
fly machine start "$MACHINE" --app "$APP" >/dev/null 2>&1 || true
fly machine wait "$MACHINE" --app "$APP" --state started >/dev/null

fly ssh console --app "$APP" -C "rm -f $REMOTE_BUNDLE"
fly ssh sftp put --app "$APP" "$STAGE/bundle.tar.gz" "$REMOTE_BUNDLE"
fly ssh console --app "$APP" -C "/app/restore-data.sh $REMOTE_BUNDLE"

# The restart discards pooled SQLite connections to the old DB file.
fly machine restart "$MACHINE" --app "$APP"
echo "Done: https://$APP.fly.dev"
