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

# The bundle, its unpacked copy and the kept old version share the volume with the app: check the
# room before anything is unpacked or replaced, a full volume would stop halfway.
KEEP_FREE_KB=20480
bytes=$(tar -tvzf "$BUNDLE" | awk '{ sum += $3 } END { printf "%.0f", sum }')
db_kb=$( [ -f "$DB" ] && du -k "$DB" | cut -f1 || echo 0)
need_kb=$((bytes / 1024 + db_kb + KEEP_FREE_KB))
free_kb=$(df -Pk "$DATA_DIR" | awk 'NR == 2 { print $4 }')
[ "$free_kb" -ge "$need_kb" ] || { echo "Not enough space: $need_kb KB needed, $free_kb KB free" >&2; exit 1; }

# Puts the files of a folder into another, replacing the ones of the same name. Moved, not copied:
# recordings and photos would need their space twice.
move_into() {
    (cd "$1" && find . -type d) | while IFS= read -r sub; do
        mkdir -p "$2/$sub"
        find "$1/$sub" -maxdepth 1 -type f -exec mv -f -t "$2/$sub" {} +
    done
}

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
household=no
areas=no
STAMP="$(date -u +%Y%m%d-%H%M%S)"
for f in profiles.json groups.json shopping-list.json shopping-trip.json shopping-together.json shopping-share.json meal-plan.json dish-votes.json reminders.json plan-settings.json kitchen.json border-trip.json export-slips.json feature-areas.json area-use.json plan-occasions.json saved-menus.json menu-designs.json cookbook.json food-diary.json markets.json market-favourites.json market-notes.json market-walk-orders.json market-walks.json market-aisles.json shopping-prices.json receipt-aliases.json shopping-aisles.json shopping-products.json bought-products.json checked-products.json pantry.json staples.json purchases.json recipe-extras.json substitute-experience.json substitute-picks.json cook-together.json cook-now.json history.json cooked.json menus.json restaurants.json host-guides.json guest-invites.json accounts.json llm-role-cache.sqlite; do
    [ -f "$WORK/$f" ] || continue
    [ -f "$DATA_DIR/$f" ] && cp "$DATA_DIR/$f" "$BACKUP_DIR/$f.$STAMP"
    mv "$WORK/$f" "$DATA_DIR/$f"
    case "$f" in feature-areas.json) areas=yes ;; *.json) household=yes ;; esac
done
# A household in the bundle without the areas file sees everything. The file an empty app wrote
# before the restore would hide parts of it (ADR 0099), so it goes to the backups.
if [ "$household" = yes ] && [ "$areas" = no ] && [ -f "$DATA_DIR/feature-areas.json" ]; then
    mv "$DATA_DIR/feature-areas.json" "$BACKUP_DIR/feature-areas.json.$STAMP"
fi
ls -1t "$BACKUP_DIR"/*.json.* "$BACKUP_DIR"/*.sqlite.* 2>/dev/null | tail -n +$((KEEP_BACKUPS * 10 + 1)) | xargs -r rm -f

# Further households (ADR 0036, decision 9): the same files under households/<id>/, put back
# into the same folder on the volume; the old version is kept next to the others.
if [ -d "$WORK/households" ]; then
    for dir in "$WORK"/households/*/; do
        [ -d "$dir" ] || continue
        id="$(basename "$dir")"
        mkdir -p "$DATA_DIR/households/$id"
        household=no
        areas=no
        for f in "$dir"*.json; do
            [ -f "$f" ] || continue
            name="$(basename "$f")"
            [ -f "$DATA_DIR/households/$id/$name" ] && cp "$DATA_DIR/households/$id/$name" "$BACKUP_DIR/households-$id-$name.$STAMP"
            mv "$f" "$DATA_DIR/households/$id/$name"
            case "$name" in feature-areas.json) areas=yes ;; *) household=yes ;; esac
        done
        if [ "$household" = yes ] && [ "$areas" = no ] && [ -f "$DATA_DIR/households/$id/feature-areas.json" ]; then
            mv "$DATA_DIR/households/$id/feature-areas.json" "$BACKUP_DIR/households-$id-feature-areas.json.$STAMP"
        fi
        for files in person-photos recipe-voices; do
            [ -d "$dir/$files" ] || continue
            move_into "$dir$files" "$DATA_DIR/households/$id/$files"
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
        move_into "$WORK/$photos" "$DATA_DIR/$photos"
    fi
done

if [ -d "$WORK/recipe-images" ]; then
    move_into "$WORK/recipe-images" "$DATA_DIR/recipe-images"
fi

# Same file system: mv replaces the DB atomically.
mv "$WORK/recipes.db" "$DB.new"
rm -f "$DB-wal" "$DB-shm" "$DB-journal"
mv "$DB.new" "$DB"
rm -f "$BUNDLE"

echo "Restored: $(find "$DATA_DIR/recipe-images" -type f 2>/dev/null | wc -l) images, DB $(du -h "$DB" | cut -f1)."
