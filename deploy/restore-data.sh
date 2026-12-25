#!/bin/sh
# Restores a data bundle onto the Fly volume: one uploaded with scripts/upload-data.sh
# or a backup from /ops/backup (workflow "Backup", scripts/backup.sh).
# Runs on the machine, called via `fly ssh console`; the CI uses it to check
# every backup against a throwaway directory (Daolicious__DbPath).
#
# The DB is replaced (the old version ends up in /data/backups), as are people,
# groups and the LLM cache if they are in the bundle. Recipe images are added or
# overwritten, never deleted.
set -eu

BUNDLE="${1:?Path to the data bundle missing}"
DB="${Daolicious__DbPath:-/data/recipes.db}"
DATA_DIR="$(dirname "$DB")"
BACKUP_DIR="$DATA_DIR/backups"
KEEP_BACKUPS=5

WORK="$(mktemp -d "$DATA_DIR/restore.XXXXXX")"
trap 'rm -rf "$WORK"' EXIT

tar -xzf "$BUNDLE" -C "$WORK"
[ -f "$WORK/recipes.db" ] || { echo "Bundle contains no recipes.db" >&2; exit 1; }

mkdir -p "$BACKUP_DIR"
if [ -f "$DB" ]; then
    BACKUP="$BACKUP_DIR/recipes-$(date -u +%Y%m%d-%H%M%S).db"
    # The ingest keeps the DB in WAL mode: fold the log into the file first, otherwise
    # the copy misses the latest writes. Best effort (python3 is in the image).
    if [ -s "$DB-wal" ] && command -v python3 >/dev/null 2>&1; then
        python3 -c 'import sqlite3, sys; sqlite3.connect(sys.argv[1], timeout=30).execute("PRAGMA wal_checkpoint(TRUNCATE)")' "$DB" \
            || echo "WAL checkpoint failed, the backup copy may miss the latest writes" >&2
    fi
    cp "$DB" "$BACKUP"
    echo "Previous DB backed up: $BACKUP"
fi
# Remove the oldest backups so that the 1 GB volume does not fill up.
ls -1t "$BACKUP_DIR"/recipes-*.db 2>/dev/null | tail -n +$((KEEP_BACKUPS + 1)) | xargs -r rm -f

# People, groups, the files of DataFiles.NextToProfiles (shopping list and its shared link,
# week plan, markets and favourites, own recipe notes, accounts) and the LLM cache:
# only when in the package; keep the old version next to it. A test checks that this
# list names every file of DataFiles.NextToProfiles.
STAMP="$(date -u +%Y%m%d-%H%M%S)"
for f in profiles.json groups.json shopping-list.json shopping-trip.json shopping-together.json shopping-share.json meal-plan.json dish-votes.json reminders.json plan-settings.json feature-areas.json plan-occasions.json saved-menus.json menu-designs.json cookbook.json food-diary.json markets.json market-favourites.json market-notes.json market-walk-orders.json market-walks.json market-aisles.json shopping-prices.json receipt-aliases.json shopping-aisles.json shopping-products.json checked-products.json pantry.json staples.json recipe-extras.json substitute-experience.json substitute-picks.json cook-together.json menus.json restaurants.json guest-invites.json accounts.json llm-role-cache.sqlite; do
    [ -f "$WORK/$f" ] || continue
    [ -f "$DATA_DIR/$f" ] && cp "$DATA_DIR/$f" "$BACKUP_DIR/$f.$STAMP"
    mv "$WORK/$f" "$DATA_DIR/$f"
done
ls -1t "$BACKUP_DIR"/*.json.* "$BACKUP_DIR"/*.sqlite.* 2>/dev/null | tail -n +$((KEEP_BACKUPS * 10 + 1)) | xargs -r rm -f

# Further households (ADR 0036, decision 9): the same files under households/<id>/, put back
# into the same folder on the volume; the old version is kept next to the others.
if [ -d "$WORK/households" ]; then
    for dir in "$WORK"/households/*/; do
        [ -d "$dir" ] || continue
        id="$(basename "$dir")"
        mkdir -p "$DATA_DIR/households/$id"
        for f in "$dir"*.json; do
            [ -f "$f" ] || continue
            name="$(basename "$f")"
            [ -f "$DATA_DIR/households/$id/$name" ] && cp "$DATA_DIR/households/$id/$name" "$BACKUP_DIR/households-$id-$name.$STAMP"
            mv "$f" "$DATA_DIR/households/$id/$name"
        done
        for files in person-photos recipe-voices; do
            [ -d "$dir/$files" ] || continue
            mkdir -p "$DATA_DIR/households/$id/$files"
            cp -R "$dir/$files/." "$DATA_DIR/households/$id/$files/"
        done
    done
fi

# Add open feedback (no issue yet) only if there is none on the volume.
if [ -f "$WORK/ops/feedback.jsonl" ] && [ ! -s "$DATA_DIR/ops/feedback.jsonl" ]; then
    mkdir -p "$DATA_DIR/ops"
    mv "$WORK/ops/feedback.jsonl" "$DATA_DIR/ops/feedback.jsonl"
fi

# Own photos and voice recordings cannot be fetched again: always restore them (add missing ones).
for photos in recipe-photos person-photos recipe-voices; do
    if [ -d "$WORK/$photos" ]; then
        mkdir -p "$DATA_DIR/$photos"
        cp -R "$WORK/$photos/." "$DATA_DIR/$photos/"
    fi
done

if [ -d "$WORK/recipe-images" ]; then
    mkdir -p "$DATA_DIR/recipe-images"
    cp -R "$WORK/recipe-images/." "$DATA_DIR/recipe-images/"
fi

# Same file system: mv replaces the DB atomically.
mv "$WORK/recipes.db" "$DB.new"
rm -f "$DB-wal" "$DB-shm" "$DB-journal"
mv "$DB.new" "$DB"
rm -f "$BUNDLE"

echo "Restored: $(find "$DATA_DIR/recipe-images" -type f 2>/dev/null | wc -l) images, DB $(du -h "$DB" | cut -f1)."
