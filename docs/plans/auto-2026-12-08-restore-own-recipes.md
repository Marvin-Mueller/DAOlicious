# Restore own recipes from the ZIP

Status: built · Date: 2026-12-08 · Origin: automatic (backlog `restore-own-recipes`, idea from #136)

## Problem and benefit

"Restore from a ZIP file" (#136) puts the household files back and re-imports recipes
that have a link. Own recipes (written by hand, from a photo or text) have no link, so
they stayed missing and the person had to type them in again, although `recipes.json` in
the ZIP holds their full text. Benefit: a move to a fresh instance brings everything back.

## Alternatives considered

- **Drafts the person checks one by one** (the backlog wording): with many own recipes
  that is a long chore, drafts expire after 3 days and there is no page that lists open
  drafts. The text was checked when the recipe was first saved, and saving runs through
  the same ingest (validation, rating anew), so it is stored right away like the linked
  recipes are re-imported right away. The person can still edit any recipe afterwards.
- **Write the rows into SQLite directly**: would skip the ingest (rating, roles,
  translation) and break the ingest/runtime split.
- **New ids** (`eigen-<draft>`): favourites, notes and categories in the restored
  `recipe-extras.json` would no longer belong to the recipe.

## Design

- `RestoreRecipe` reads the text fields of `RecipeExport` (title, ingredients, steps,
  times, servings). `CanBeStoredFromText`: title, at least one ingredient, and an id the
  ingest accepts (`[A-Za-z0-9_-]{1,80}`, same as `_ID_RE`).
- `DraftStore.CreateRestored`: a ready draft like `CreateEdit` but with `source_kind`
  `text`, carrying the old id. `CreateEdit` and it share one private writer.
- `DataRestoreEndpoints.QueueMissing`: per missing recipe, link → normal import (as
  before), else usable text → `CreateRestored` + `EnqueueSaveDraft`, else missing.
  Returns `(Queued, Own, Missing)`; the redirect carries `eigene=<n>`.
- `DataRestoreForm`: one more sentence ("3 of your own recipes are being saved again");
  the "missing" sentence now means "could not be brought back". Texts in de, en, es,
  gsw-zh, gsw-be.

## Architecture

Web (`Operations/`, `Import/DraftStore`) and the existing Python draft import; no new
store, no contract change. Rating stays in the ingest; the runtime only writes a draft
file and queues a job, as "edit a recipe" does.

## Test strategy

- `DataRestoreOwnRecipesTests`: real export → restore → ready draft under the old id with
  title, lines, steps, servings, times and a queued save job; a recipe still in the DB is
  left alone; empty title/ingredients or an id the ingest refuses stay missing and write
  nothing.
- `DataRestoreTests` updated for the new counts.
- `ingest/tests/test_drafts.py`: the restored draft shape is stored under its old id with
  origin `text`.
- Visual check of the result notice (phone, light de / dark en).

## Risks

- Many own recipes queue many save jobs; the queue runs them one by one (same as links).
- Each save may translate the recipe (Claude key set): same cost as saving it by hand once.

## Acceptance criteria

- After a restore, own recipes from the ZIP appear again under their old id, rated anew,
  with their favourite mark and note.
- The privacy page says how many own recipes are being saved again.

## Out of scope

- Own photos (the ZIP holds no images).
- A page that lists open drafts.
