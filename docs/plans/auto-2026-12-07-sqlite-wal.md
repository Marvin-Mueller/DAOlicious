# Reads never wait for an import (SQLite WAL + busy timeout)

Status: done (PR) · Date: 2026-12-07 · Origin: automatic (backlog `sqlite-wal`, architecture review 2026-12-07)

## Problem and benefit

The app reads `recipes.db` while the Python ingest writes it (imports from the app, the
re-rating and backfills at every start). In SQLite's default rollback-journal mode a
writer that commits takes an exclusive lock, and every reader either waits or fails
with "database is locked". With a long re-rating after a deploy, the recipe list can
stall exactly when someone opens the app. Write-ahead logging (WAL) lets readers keep
reading the last committed state while one writer works.

## Alternatives considered

- **Busy timeout only:** already there in practice (Microsoft.Data.Sqlite retries a busy
  command up to its 30 s command timeout, Python's default is 5 s), but readers still
  wait for the writer. Rejected as the only change; the ingest now waits 30 s too.
- **Switch the journal mode from C# at app start:** the app would have to write to the DB
  at start, and the ingest opens it anyway. Rejected: one place (the ingest) is enough.
- **Copy-on-write (ingest writes a new file, app swaps):** much bigger, breaks the
  in-place upserts and deletes. Rejected.

## Design

- `ingest/daolicious_ingest/write_db.py`: `connect(db_path)` opens with
  `timeout=30` and sets `PRAGMA journal_mode=WAL`. Every ingest path that opens the
  recipe DB (`pipeline`, `import_recipes`, `import_draft`, `rerate`,
  `translate_recipes`) uses it. The journal mode is stored in the file, so the first
  ingest run after the deploy switches the production DB once (the re-rating at start).
- C#: no change. Read-only connections (`DatabaseSnapshot`, `VACUUM INTO` for backups)
  work on a WAL file, also when `-wal`/`-shm` are missing (new tests).
- `deploy/restore-data.sh`: before copying the old DB into `/data/backups`, fold the
  log into the file (`PRAGMA wal_checkpoint(TRUNCATE)`), otherwise the copy misses the
  latest writes. It already removed `-wal`/`-shm` before moving the restored DB in.
- `scripts/upload-data.sh` uses `sqlite3 .backup` and the app backup uses `VACUUM INTO`:
  both are WAL-safe. The LLM caches are separate files and stay as they are.

## Architecture

Ingest-only change plus an operations script; the runtime stays read-only and free of
network or LLM calls. Data contract and schema are unchanged (no `change-schema` step:
the journal mode is not part of the schema).

## Test strategy

- Python: `connect` switches to WAL, and a reader with `timeout=0` reads the last
  committed state while the writer holds `BEGIN EXCLUSIVE` (fails with "database is
  locked" in rollback mode, checked by hand).
- C#: `WalDatabaseTests`: the backup snapshot counts and copies a WAL DB without side
  files and while a writer holds an exclusive transaction.
- Restore script checked by hand on a WAL DB with an un-checkpointed row: the backup
  copy contains it.

## Risks

- A Fly volume snapshot taken between checkpoints holds the newest rows only in
  `recipes.db-wal`; the snapshot covers the whole volume, so both files are in it.
- WAL needs shared memory on the same host: the DB is only used inside the one machine.

## Acceptance criteria

- After a deploy, `PRAGMA journal_mode` on the production DB is `wal`.
- Lists load while a re-rating runs; backups and restores keep working.

## Out of scope

- Moving the LLM caches to WAL.
