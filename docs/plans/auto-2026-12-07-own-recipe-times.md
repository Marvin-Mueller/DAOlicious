# Plan: times and servings for own recipes

Status: built · Date: 2026-12-07 · Origin: automatic (backlog `own-recipe-times`, idea from #71)

## Problem and benefit

Recipes read from a photo, PDF, text or post, and recipes written down by hand, go through
the check page (`/import/entwurf/<id>`). It only showed title, ingredients and steps. The
reader already extracts prep/cook/total time and servings into `draft.json`, but the
person could neither see nor correct them, and a hand-written recipe had none at all. So
the time filters, the cooking mode timers and the portion scaling ("Heute für") did not
work for own recipes until the person found the edit page (times) and the portions
control on the recipe page (servings).

## Alternatives considered

- Only on the edit page after saving: already possible for times, but a second step that
  people do not find; servings are not on the edit page at all.
- Servings on the edit page too: stored recipes already change servings on the recipe
  page (portions control, `recipe-extras.json`); a second place with different storage
  would confuse. Out of scope.

## Design

- `Components/UI/RecipeTimesFields.razor`: the times fieldset of the edit page, moved into
  a component, plus an optional servings field (number, 1 to `Portions.MaxServings`).
  Used by `EditRecipe.razor` (times only) and `DraftReview.razor` (times and servings).
- `Import/RecipeFormNumbers.cs`: parsing of the number fields (empty = unknown, minutes
  0..2880, servings 1..50), shared by both pages (was private in the edit page).
- `DraftStore`: `RecipeDraft.Numbers` reads `prep_time_minutes`, `cook_time_minutes`,
  `total_time_minutes`, `servings` from `draft.json`; `SaveCorrections` writes them when
  given and keeps the rest time and every other ingest field.
- Ingest: unchanged. `import_draft.py` already stores these fields from the draft.
- Texts: `Draft.Error.Servings`, `Draft.Servings.Hint` in de, en, es, gsw-zh, gsw-be;
  the rest reuses `Recipe.Times`, `Edit.Times.Hint`, `Edit.Error.Time`, `Portions.Label`.
- Styles: `wwwroot/css/recipe-numbers.css` (servings field width).

## Architecture

Web layer only (Razor component + a small form helper next to the draft store). The
runtime path stays read-only: the numbers are written into the draft file and stored by
the Python ingest, as before. No schema or contract change.

## Test strategy

- Unit: `RecipeFormNumbersTests` (ranges, empty), `DraftNumbersTests` (read, write, keep).
- Page: `DraftPageNumbersTests` (fields prefilled; bad servings/time shows an error and
  stores nothing); existing `RecipeEditTests` cover the edit page after the move.
- E2E (phone and desktop): `own-recipe-numbers.spec.ts` writes an own recipe with times
  and servings, a wrong total is rejected with everything kept, then the recipe page
  shows the times and the servings.

## Risks

Low. A draft written before this change has no numbers: the fields are empty, as before.

## Acceptance criteria

- The check page shows the times and servings the reader found, editable.
- Saving stores them; the recipe page shows them; a wrong number keeps the input and
  explains the range.

## Out of scope

Servings on the edit page; rest time on the check page (rarely in own recipes, kept as read).
