# Forget a remembered aisle

Status: built (PR #183) · Date: 2026-12-08 · Origin: automatic (idea for later from #155)

## Problem and benefit

Since #155 the shopping list remembers the department a household picked or moved an item to
(`shopping-aisles.json`, `ShoppingAisleMemory`) and uses it the next time the same item is
added on "automatic". A wrong tap is remembered too, and the only way out was to move the
item again to some department, which pins it there instead of going back to the guess.

## Design

- `ShoppingAisleMemory.Forget(name)` removes the entry (true when one was there) and
  `ShoppingAisleMemory.Snapshot()` returns item key -> department for one page render.
- `POST /einkauf/gang-vergessen` (`ShoppingEndpoints.ForgetAislePath`, antiforgery).
- Move sheet (`ShopMoveAisle.razor`): below the departments, a quiet line
  "Remembered: next time it goes to {department}" with a "Forget" button, shown only when
  the opened line's item has a remembered department (`data-move-remembered` on the line
  button, filled in by `js/shop-move.js`). The line itself stays where it is.
- Texts `Shopping.Move.Remembered`, `Shopping.Move.Forget` in de, en, es, gsw-zh, gsw-be.

## Architecture

Runtime only, file store of the web project like the rest of the shopping list; no ingest,
no contract change.

## Tests

- Unit: `Forget` removes only that item, unknown items return false.
- Endpoint: forgetting via the form, the next automatic add falls back to the guess.
- E2E (phone): move an own item, reopen the sheet, the remembered line is shown, tap
  "Forget", sheet closes, reopen: line hidden.

## Out of scope

A list of all remembered aisles in the settings.
