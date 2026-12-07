# Write your own recipes

- Status: built (PR #71)
- Date: 2026-12-07
- Origin: automatic (backlog entry `own-recipes`)

## Problem and benefit

Family recipes, things you cook from memory or a recipe from a friend's message have no
source to import from. Today the only way in is "Paste text", which needs a text to paste
and a reading step on the server (Claude), which may not be set up at all. People with
intolerances often cook their own adapted classics; those should get the same traffic
light and substitutes as imported recipes.

## Alternatives considered

- **A separate "new recipe" page with its own form:** duplicates the draft check page
  (`DraftReview`, `RecipeDraftFields`) and its save path. Rejected.
- **Reuse the edit page (`/rezept/{id}/bearbeiten`):** it edits a stored row; a new
  recipe has no row yet. Rejected.
- **Chosen:** an empty draft. "Write your own" on the import page creates a draft folder
  with an empty `draft.json` (no reading step, no LLM) and opens the existing check page.
  Saving runs the same ingest path as every draft (`import_draft`, id `eigen-<folder>`).

## Design

- `DraftStore.CreateBlank()` writes `draft.json` with empty title, ingredients and steps,
  `source_kind` `text`, no source URL (the ingest stores `manual`).
- `POST /import/eigenes` (antiforgery) creates it and redirects to
  `/import/entwurf/{id}`.
- Import page: a row "Write your own" next to "Photo or PDF" and "Paste text".
- Check page: for a blank draft the subtitle says "Write the recipe down" instead of
  "This is how we read it".
- Texts in all locales.

## Architecture

Web project only (`Import/`, `Components/Pages`). Ingest stays the rating path; runtime
gains no network or LLM call. No schema change, no new origin.

## Tests

- `DraftStore.CreateBlank` writes a readable, empty draft.
- Endpoint: POST with antiforgery redirects to the draft page.
- Existing `import_draft` tests cover saving a draft without a source URL.

## Risks

Low. An abandoned blank draft is pruned after three days like every draft.

## Acceptance criteria

- On "Import", "Write your own" opens an empty check page.
- Saving with a title and one ingredient stores and rates the recipe.

## Out of scope

Photos for own recipes, servings and times on the check page.
