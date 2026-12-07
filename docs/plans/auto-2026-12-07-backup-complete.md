# Plan: complete daily backup from one list of data files

- Status: built (PR #39)
- Date: 2026-12-07
- Origin: automatic (backlog entry `backup-complete`)

## Problem and benefit

The backup bundle (`/ops/backup`, `BackupArchive`) and `deploy/restore-data.sh` each keep
their own hand-written list of the JSON files next to the profiles. `shopping-share.json`
(the shared Bring! link) is missing from both, so after a restore the link people already
use stops working. Every new file store has to be remembered in two places; when it is
forgotten, its data silently drops out of the backup.

## Alternatives considered

- **Add `shopping-share.json` to both lists by hand.** Fixes today's gap, but the next
  store is forgotten the same way. Rejected.
- **Back up the whole data directory.** Would also carry temporary import drafts, the
  error journal and old DB copies under `backups/`, and the restore script would have to
  tell them apart again. Rejected.
- **Let each store register itself in DI and read the list from there.** More machinery
  than a static list plus a test; the backup also runs without the stores. Rejected.

## Design

- `src/DAOlicious.Web/Operations/DataFiles.cs`: `DataFiles.NextToProfiles`, the file names
  next to the profiles (shopping list, shared Bring! link, week plan, markets, favourite
  markets, recipe extras, accounts), each taken from its store's `FileName` constant.
- `ShoppingListStore`, `MarketStore` (`FileName`, `FavouritesFileName`) and
  `ShoppingShareStore` get `FileName` constants; `Program.cs` uses them instead of literals.
- `BackupArchive` writes every listed file that exists.
- `deploy/restore-data.sh` restores `shopping-share.json` too; the cleanup of old copies
  keeps 10 per file instead of 8 (it was already one short).
- No data model change, no UI.

## Architecture

Only `DAOlicious.Web` (`Operations`, where the backup lives) and the deploy script.
Nothing on the rating path; no new dependency (Operations already referenced the stores'
namespaces through `BackupArchive`). No ADR needed.

## Test strategy

- `DataFilesTests`: every class in the web assembly named `*Store` that takes a path
  either has `*FileName` constants that are all listed, or is in an explicit list with the
  reason it is backed up elsewhere (profiles, groups, feedback, photos, drafts). A new
  store without a constant fails the test with a hint.
- The same test reads the `for f in …` loop of `restore-data.sh` and checks every listed
  file is restored.
- `OpsEndpointTests`: the backup bundle contains every listed file.

## Risks

- A restored `shopping-share.json` brings back a link token. It is the same token as
  before the restore, so nothing new is exposed; the bundle already holds accounts.
- Older bundles without the file restore as before (the loop skips missing files).

## Acceptance criteria

- `/ops/backup` contains `shopping-share.json` when it exists.
- Adding a new `*Store` with a file and no entry in `DataFiles` fails CI.
- `restore-data.sh` restores every listed file.

## Out of scope

- Backing up the error journal or import drafts.
- Changing `docs/automation/operations.md` (protected path); it does not list the files.
