# Plan: "Where are you shopping?" on the shopping list (`market-trip`)

- Status: built (PR "Shopping list: choose the market for this trip")
- Date: 2026-12-07
- Origin: automatic (developer agent), Marvin's wish 5, stage 3 of
  `docs/plans/markets-in-store.md`
- Stacked on #65 (`markets-open-now`, stage 1); uses the market notes from #67 (stage 2).

## Problem and benefit

The shopping list shows the household's markets by name only. In the shop you want the
market you are in on top, with what the household noted about it ("lactose-free cream:
back left in the fridge") and the own-brand lines that carry the substitutes. Before
leaving you want to see which market is open and near.

## Design

- **Order** (`Shopping/MarketTrip.Order`, pure): open (incl. closing soon, always open)
  first, then unknown hours, then closed; within a group nearest first (markets without
  a distance after the others), then by name. Uses `OpeningStatus.Of` from stage 1 with
  the household's local time (`AudienceResolver.LocalNow`).
- **Choice** stored with the shopping list: `ShoppingListStore.ChooseTrip` /
  `TripMarketId` in `shopping-trip.json` next to `shopping-list.json`. Shared by the
  household, bumps the live version so open lists reload, cleared by "Empty the list".
  Choosing the chosen market again ends the choice ("Not shopping here"). Removing ticked
  lines keeps it. File listed in `DataFiles` and `deploy/restore-data.sh` (backup).
- **Endpoint** `POST /einkauf/markt` (antiforgery via the form parameter): only ids of
  favourites are accepted.
- **UI**: `TripMarketCard` (soft accent card above the open lines: status, notes,
  own-brand lines while substitutes are on the list, route, "Not shopping here") and
  `TripMarkets` (the section below the list; on an empty list the card sits right above it, "Where are you shopping?" or "Somewhere
  else?" once one is chosen, each row with "Shop here"). `MarketRow` gets an `Actions`
  slot next to the route link. Styles in `wwwroot/css/trip.css`.

## Architecture

Runtime only compares stored intervals and distances; no parsing, no network, no LLM
(CLAUDE.md). Store and endpoint live in `DAOlicious.Web/Shopping` like the other shopping
stores; components in `Components/UI`. No schema or ingest change.

## Alternatives considered

- Trip choice per browser (cookie): not shared, but the plan wants the whole household
  to see where the shopping happens; a cookie would also not reach the live list.
- Storing the choice inside `shopping-list.json`: would change the list's file format
  (a JSON array today) and every reader of it.

## Tests

`MarketTripTests`: order by status and distance, choice only among favourites, store
choose/switch/end with version bump, shared via file, ended by "Empty the list", kept by
"Remove ticked". `DataFilesTests` cover the new file in backup and restore.

## Acceptance criteria

- Favourites on `/einkauf` are open and near first.
- "Shop here" moves the market on top for everyone; "Not shopping here" ends it; emptying the
  list ends it.

## Out of scope

Departments and walking order (stage 4, `shopping-aisles`).
