# Move a shopping list line to another department

Status: built (PR #149) · Date: 2026-12-08 · Origin: automatic (idea for later from #125)

## Problem and benefit

The shopping list groups lines by store department (ADR 0024) and follows the household's
walking order at the chosen market. The department comes from the ingest (recipe lines) or
is picked or guessed when adding an own line. When it is wrong for the household's store
(cream in "chilled" instead of "dairy", candles guessed as "other"), the line sits in the
wrong place on the walk and there was no way to fix it without deleting and re-adding.

## Alternatives considered

- **Long press on a line**: hidden gesture, no keyboard or screen reader path, and the line
  itself is already the tick-off button. Rejected.
- **Per-line `<select>`**: ten options on every line, heavy and noisy at 390 px. Rejected.
- **Link that re-renders the page with the sheet open (`?gang=<key>`)**: works without
  script, but navigates and loses the scroll position on a long list. Rejected in favour of
  one shared sheet filled in by a few lines of script.
- **Remember the choice for the next time the same own item is added**: needs a tenth
  household store (name -> department); left for later (see PR "Ideas for later").

## Design

- `ShoppingListStore.Move(key, department)`: every entry of the merged line gets the
  department ("other" is stored as null, like own entries). Unknown keys or departments
  change nothing, an unchanged department does not write.
- `POST /einkauf/gang` (`ShoppingEndpoints.MovePath`, antiforgery like the others).
- `Components/UI/ShopMoveAisle.razor`: one sheet with the departments in the walking order
  of the chosen market; each is a submit button. The form carries `data-close-sheet`, so
  the sheet closes after the in-place re-render.
- Shopping list page: open lines get a quiet signpost button (`Icon` "signpost", 44 px tap
  area) next to the tick-off button; `js/shop-move.js` fills the line's key and name into
  the sheet and marks its current department (`aria-current`).
- Styles in `wwwroot/css/shop-move.css`; hidden in print.
- Texts: `Shopping.Move.*` in de, en, es, gsw-zh, gsw-be.

## Architecture

Runtime only, no ingest change; the department field already exists on `ShoppingEntry`
(no contract change). Pure store logic in the web project like the other list changes.

## Tests

- `ShoppingMoveTests`: moves every entry of a merged line, "other" stored as null,
  unknown key/department and same department change nothing.
- E2E `shopping-move-aisle.spec.ts` (phone): open the sheet from a line, current department
  marked, tap "Tiefkühl", sheet closes, line under the new heading, no horizontal scroll,
  no console error. `sheets.spec.ts` already covers `/einkauf`.

## Risks

- A recipe added again (`SetRecipe`) gets the ingest's departments back. Acceptable for a
  first step.
- Moving needs a connection (the offline queue only covers ticking off and adding).

## Acceptance criteria

- Every open line can be moved to any department in two taps; the list re-renders in place.
- Ticked-off lines and print show no move button.

## Out of scope

Remembering the department per own item; moving several lines at once; offline moves.
