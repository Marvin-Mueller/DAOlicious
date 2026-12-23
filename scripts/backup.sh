#!/usr/bin/env bash
# Fetches a backup from the live app, restores it into a throwaway folder as a test and stores it
# in the private data repo (.github/workflows/backup.yml, ADR 0009).
#
# The log is public: never print the content, file names or counts of a backup.
#
# SITE_PASSWORD reads the backup, GH_TOKEN (DATA_REPO_TOKEN, contents: write) stores it.
set -euo pipefail

APP_URL="${APP_URL:-https://daolicious.fly.dev}"
DATA_REPO=Marvin-Mueller/DAOlicious-data
RELEASE=backups
KEEP=14

fail() { echo "::error::$1"; exit 1; }

[ -n "${SITE_PASSWORD:-}" ] || fail "SITE_PASSWORD missing"
[ -n "${GH_TOKEN:-}" ] || fail "DATA_REPO_TOKEN missing"
# Whoever can read that repo can read the household's data.
[ "$(gh api "repos/$DATA_REPO" --jq .private)" = true ] || fail "The data repo is not private"

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
file="$work/backup-$(date -u +%Y%m%d-%H%M).tar.gz"

# Wakes the suspended machine first.
curl --fail --silent --show-error --retry 6 --retry-delay 10 --retry-all-errors --max-time 30 \
  --output /dev/null "$APP_URL/healthz"
curl --fail --silent --show-error --retry 3 --retry-delay 10 --max-time 300 \
  --user "dao:$SITE_PASSWORD" --dump-header "$work/headers" --output "$file" "$APP_URL/ops/backup"
expected=$(tr -d '\r' < "$work/headers" | awk -F': ' 'tolower($1) == "x-recipe-count" { print $2 }')

# The same way as in production, only into a throwaway folder.
mkdir "$work/drill"
cp "$file" "$work/bundle.tar.gz"
Daolicious__DbPath="$work/drill/recipes.db" sh deploy/restore-data.sh "$work/bundle.tar.gz" \
  > "$work/restore.log" 2>&1 || fail "The backup cannot be restored"
db="$work/drill/recipes.db"
[ "$(sqlite3 "$db" 'PRAGMA integrity_check')" = ok ] || fail "The database in the backup is damaged"
count=$(sqlite3 "$db" 'SELECT COUNT(*) FROM recipes')
{ [ "$count" -gt 0 ] && [ "$count" = "$expected" ]; } || fail "The backup does not hold all recipes"
echo "Restore tested."

gh release view "$RELEASE" --repo "$DATA_REPO" --json id > /dev/null 2>&1 \
  || gh release create "$RELEASE" --repo "$DATA_REPO" --prerelease --title "Backups" \
       --notes "Daily backups of the live app, the last $KEEP. Written by backup.yml of the code repo." > /dev/null
gh release upload "$RELEASE" "$file" --repo "$DATA_REPO" --clobber > /dev/null
echo "Stored."

# By count, not by age: when backups stop, the last ones must not disappear.
gh release view "$RELEASE" --repo "$DATA_REPO" --json assets --jq '.assets[].name' \
  | grep '^backup-' | sort -r | tail -n +$((KEEP + 1)) \
  | while read -r old; do gh release delete-asset "$RELEASE" "$old" --repo "$DATA_REPO" --yes; done
