# Export everything as a ZIP

- Status: implemented (automated)
- Date: 2026-12-07
- Origin: backlog entry `data-export` in `docs/automation/ideas.md` (feature map: "Data
  backup and export (JSON/ZIP) to download")

## Problem and benefit

Everything the household enters (people, groups, shopping list, week plan, markets and
their notes, favourites, notes and "tolerated it?" answers per recipe) lives only on the
Fly volume. Its snapshots last a few days, and the daily ops backup is a tar.gz for a
restore, readable only for an admin. A person cannot take their data along, keep a copy
of their own, or look at what the app stores about them. That is also expected of a
privacy-friendly app (data portability) once the app is public.

## Alternatives considered

- **Reuse the ops backup (`/ops/backup`)**: built for a restore (SQLite file, LLM cache,
  accounts with passkey public keys), behind the ops token. Wrong audience and contents.
- **One JSON file**: one would have to invent a combined format for every store; the
  stores' own files are already plain JSON and documented by their records. A ZIP keeps
  them as they are and adds one readable file for the recipes.
- **CSV per store**: nested data (settings, tried answers) does not fit rows.
- **Including images and own photos**: can be hundreds of MB, and a download that large
  on a phone fails easily. Left out (known limit); the ops backup carries them.

## Design

- `Operations/DataExport.cs` writes the ZIP: `profiles.json`, `groups.json`, every file of
  `DataFiles.NextToProfiles` that exists **except** `accounts.json` (sign-in data) and
  `shopping-share.json` (the token of the public Bring! link), plus `recipes.json` (every
  recipe in its German original: title, source, origin, servings, times, tags, ingredient
  lines, steps, stored default verdict) and `export.json` (time, app version, count).
  Recipes in the trash are left out, as on the list. Red recipes are included.
- `Operations/DataExportEndpoints.cs`: `GET /daten/export`, built in a temp file first (a
  failure is a clean 500 with a log entry, not a cut download), `Cache-Control: no-store`,
  file name `daolicious-YYYY-MM-DD.zip`.
- UI: on the privacy page a section "Mitnehmen" with a short text and the button "Alles
  herunterladen" (only for people who can open the app; anonymous visitors of the page see
  nothing new). Texts in de, en, es, gsw-zh, gsw-be.

## Architecture

Fits `docs/architecture.md`: Web project, Operations area next to the backup; reads
recipes only through `IRecipeQuery` (no SQLite in the web layer), the extras through
`RecipeExtrasStore`. Runtime stays read-only, no network, no scoring. No new dependency
(`System.IO.Compression`), no ADR needed.

## Test strategy

`DataExportTests`: entries present, excluded files absent, missing files skipped, recipes
readable with red included and trashed excluded, `recipes.json` content, and the endpoint
returns a ZIP that the privacy page links to. Phone screenshots light and dark.

## Risks

- Data of every person in the household ends up in one file: the same people can already
  see all of it in the app, and the route sits behind the site password and sign-in.
- Large households with many recipes: the recipe JSON is small (text only).

## Acceptance criteria

- A signed-in person downloads a ZIP from the privacy page containing the files above.
- No passkey data and no share token in the ZIP.

## Out of scope

- Import of such a ZIP (restore stays an admin task via `deploy/restore-data.sh`).
- Images and own photos.
