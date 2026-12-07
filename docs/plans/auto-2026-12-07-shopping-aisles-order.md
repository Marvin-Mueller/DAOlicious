# Plan: your own walking order per market (`shopping-aisles-order`)

- Status: built (PR "Your own walking order per market on the shopping list")
- Date: 2026-12-07
- Origin: automatic (Marvin's wish 6b in `docs/automation/ideas.md`; last part of stage 4
  in `markets-in-store.md`)

## Problem and benefit

Since ADR 0024 the shopping list groups open items by store department in one default
walking order (produce, bakery, meat and fish, dairy, …). Real stores differ: in one the
bakery is at the exit, in another the chilled shelf comes first. The household knows its
markets; letting it set the order once per market makes the list match the walk through
that store, which is the whole point of grouping.

## Alternatives considered

- **Order per chain from the retailers**: no source; a guessed order would mislead
  (already rejected in `markets-in-store.md`).
- **Drag and drop**: nicer on desktop, fiddly with a thumb, needs a script and does not
  work without one. Up/down buttons are 44 px targets, work as plain form posts and patch
  the page in place.
- **Store the order inside `market-notes.json`**: that file is a list of notes; mixing a
  second record type in it would break its shape and every reader. A small file of its
  own next to it keeps both simple ("stored with the market notes" in the sense of: the
  same household knowledge per market, same place, same backup).
- **Per person**: the walk is a property of the store, not of a person; shared like notes.

## Design

- Domain (`DAOlicious.Data/ShoppingDepartments.cs`, pure): `Complete` (stored order made
  whole: unknown keys dropped, new departments appended), `Move` (one place up or down),
  `IsDefault`, `Rank(key, order)`. `ShoppingList.ByDepartment(lines, order)` and
  `ShoppingList.InWalkingOrder(lines, order)` take the order as an optional argument.
- Store (`Web/Shopping/MarketWalkOrderStore.cs`): `market-walk-orders.json` next to the
  profiles, `[{ marketId, departments: [...] }]`; an order equal to the default is removed
  so later changes to the default reach that market again. Listed in `DataFiles` and
  `deploy/restore-data.sh` (backup and restore).
- Endpoints: `POST /einkauf/laufweg` (id, department, direction) and
  `POST /einkauf/laufweg/zuruecksetzen` (id); only for the household's markets, like
  choosing the trip.
- UI: on the chosen market's card ("You're shopping here") a quiet "Walking order" button
  opens a bottom sheet with the numbered departments, each with up and down; "Usual order"
  appears once the order differs. Forms inside the open sheet keep it open (js/app.js).
  With a market chosen, the grouped list and the shared text follow its order.

## Architecture

Runtime only compares stored keys with a stored list: no knowledge base, no network. The
department per line still comes from the ingest (ADR 0024); nothing new crosses the data
contract. Household state goes to one more JSON store, as in `docs/architecture.md`.

## Test strategy

- Unit tests (`ShoppingWalkOrderTests`): complete, move at the edges, unknown keys,
  grouping and ordering with an own order.
- Store tests (`MarketWalkOrderStoreTests`): persistence, back to default removes the
  entry, hand-edited file, no market id.
- Endpoint tests: list order changes at the chosen market and goes back after ending the
  trip; no order for markets that are not favourites.
- Playwright on the phone (`e2e/tests/walk-order.spec.ts`): choose the market, open the
  sheet, move a department to the top, the sheet stays open, the list follows, reset.
  `scripts/e2e.sh` seeds one made-up favourite market for this.

## Risks

- Live refresh: another device sees a changed order on its next load, not instantly (the
  live stream follows the list version only). Acceptable: the order changes rarely.

## Acceptance criteria

- With a market chosen, "Walking order" moves departments; the list follows right away.
- Ending the trip shows the default order; choosing the market again brings its order back.
- Backup and restore carry the file.

## Out of scope

- Choosing a department for own entries (still `other`).
- Orders for markets that are not favourites.
