# Plan: department for own entries on the shopping list

Status: done (PR #125) · Date: 2026-12-07 · Origin: automatic (backlog `own-entry-department`, idea from #102)

## Problem and benefit

Since #78 and #102 the shopping list is grouped by store department and follows the
household's walking order per market. Lines typed in by hand ("Batterien", "Erbsen") had no
department and always sat under "Other" at the end, so the walk through the store broke for
exactly the things people add themselves.

## Alternatives considered

- **Client-side preselection while typing** (a JSON map of names to departments in the
  page, script picks the option): up to a few hundred names on every page view, more script,
  and nothing for lines typed offline. Rejected in favour of an "Automatic" option that is
  resolved on the server.
- **Matching against the ingest vocabulary (`departments.json`)**: that is knowledge-base
  work and belongs to the ingest (CLAUDE.md). The runtime only reads departments the ingest
  already stored per ingredient line.
- **Moving a line to another department afterwards**: useful, but a second control per line;
  left for later.

## Design

- `IRecipeQuery.IngredientDepartments()` (default: empty): canonical ingredient name ->
  most frequent stored department, read from `ingredients_json`, cached like
  `IngredientNames` until a recipe is added or removed. No schema change.
- `ShoppingDepartments.Guess(name, known)` (pure, `DAOlicious.Data`): exact name, else a word
  of the entry that starts with a stored name of at least four letters; the longest wins;
  otherwise "other".
- `Web/Shopping/OwnEntryDepartment` (scoped): a picked known key as it is, otherwise the
  guess; an unreadable DB logs a warning and gives "other", so adding never fails.
- `ShoppingListStore.AddOwn`/`AddOwnOffline` take the department; "other" is stored as
  null like before (old files stay valid).
- UI: `Components/UI/ShopAddDepartment.razor`, a select under the field ("Department:
  automatic" first, then the departments in the default order), styles in
  `wwwroot/css/shop-add.css`. Offline lines are guessed when they sync.

## Architecture

Runtime stays read-only and cheap: one read of a column the ingest filled, cached; no
knowledge base, no scoring, no network. Data access behind `IRecipeQuery` (ADR 0004).

## Tests

- Data: `DepartmentGuessTests` (guess rules, most frequent department per name).
- Web: `OwnEntryDepartmentTests` (picked, guessed, unreadable DB, offline sync, picker markup).
- E2E (phone): `own-entry-department.spec.ts` picks "Tiefkühl" and finds the line under it.

## Risks

A wrong guess puts a line in the wrong aisle; the picker overrides it. Short names
("Ei") are only matched exactly, so "Eis" does not land under eggs.

## Out of scope

Changing the department of a line already on the list; guessing for recipe lines (the
ingest does that).
