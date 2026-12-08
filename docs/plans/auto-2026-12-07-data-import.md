# Restore from the export ZIP

- Status: implemented (automated)
- Date: 2026-12-07
- Origin: backlog entry `data-import` in `docs/automation/ideas.md` (idea from #86, builds on
  `data-export`)

## Problem and benefit

"Download everything" (#86) gives the household a ZIP of its data, but nothing reads it
back. Moving to a fresh instance (new volume, later a second household or a self-hosted
copy of the public repo) or undoing a bad state means an admin restore with
`deploy/restore-data.sh` from the ops backup. A person who kept their own ZIP cannot use it.

## Alternatives considered

- **Admin-only restore via the ops backup**: exists, but needs the ops token and a shell;
  the person's own ZIP is useless there.
- **Merge instead of replace**: merging people, groups, lists and plans by id needs rules
  per store (which shopping line wins, which plan day) and can silently duplicate. A
  restore is a snapshot; the replaced files are kept in a backup folder instead.
- **Only on an empty instance**: safer, but a fresh instance already has the default
  person, and "undo a bad state" would be impossible. Replace with an explicit
  confirmation plus a server-side copy of the old files keeps it reversible.
- **Write recipes from `recipes.json` straight into the DB**: the runtime must not score
  (CLAUDE.md); recipes go through the normal import instead.

## Design

- `Operations/DataRestore.cs`: reads the ZIP, accepts it only if it has `export.json` and
  `profiles.json`, takes exactly the files the export writes (`profiles.json`,
  `groups.json`, `DataFiles.NextToProfiles` minus `DataExport.Excluded`: never accounts, the
  shared-link token or the diary), each at most 10 MB and valid JSON. Everything is checked
  before anything is written. Then the current files are copied into
  `restore-backup/<yyyyMMdd-HHmmss>/` next to the data, the ZIP's files are written
  atomically (temp file + move; the `JsonListFile` caches notice the new write time), and
  restorable files the ZIP does not have are removed (they are in the backup).
- `Operations/DataRestoreEndpoints.cs`: `POST /daten/import`, multipart form with the file
  and a confirmation switch, antiforgery (form parameters), request limit 31 MB. Recipes
  from `recipes.json` that are not in the DB and have a link the import accepts are queued
  as normal imports (`IImportJobScheduler.EnqueueRecipe`, same stable ids from the URL);
  own recipes without a link are counted as missing. Redirect to
  `/datenschutz?wiederherstellen=<code>`.
- UI: `Components/UI/DataRestoreForm.razor` under "Take it with you" on the privacy page:
  heading "Bring it back", collapsed block "Restore from a ZIP file" with an explanation,
  file picker, switch "Replace the current data" (required) and the button. Success and
  error notices explain the outcome; on an error the block stays open. Texts in de, en, es,
  gsw-zh, gsw-be.

## Architecture

Web project, Operations area next to export and backup. No new store or contract: it
writes the same JSON files the stores own, through the same atomic replace the stores use.
Runtime stays without scoring and LLM: recipes are re-imported by the existing background
import (ingest), which is where fetching belongs. No ADR needed.

## Test strategy

`DataRestoreTests`: export-then-restore round trip read by a store, a running store sees
the restored file, backup and snapshot removal, excluded and foreign entries never written,
non-export ZIP / broken JSON / no ZIP change nothing, oversized entry refused, queueing of
missing recipes. E2E `data-restore.spec.ts` (phone and desktop): open the block, pick a
file, tap the switch, submit a file that is not an export, see the explanation, no console
error. The successful path is not run in E2E because it would replace the shared demo data
other specs use in parallel.

## Risks

- Replaces the data of everyone in the household: explicit switch, explanation, and the
  old files stay on the server.
- ZIP bombs: entry size checked by header and by bytes actually read.
- Profiles linked to accounts on another instance: accounts are never restored; people
  link their passkeys again as on any fresh instance.

## Acceptance criteria

- A ZIP from "Download everything" restores people, groups, lists, plans, markets and
  notes; missing linked recipes are re-imported.
- Anything else is refused with an understandable message and nothing changes.

## Out of scope

- The food diary (export format differs from the store and is per account), own recipes
  without a link (text only in the ZIP), images and photos.
