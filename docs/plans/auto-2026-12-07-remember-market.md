# Same market again (remember-market)

Status: built · 2026-12-07 · origin: automatic (idea backlog, idea from #74)

## Problem and benefit

People mostly shop at the same market. After a trip ends (list emptied or "Nicht mehr
hier"), the next shop shows the markets ordered only by opening state and distance, so the
usual market can sit further down and has to be found again. Suggesting the last one first
saves a search on every trip.

## Alternatives considered

- **Browser only (localStorage)**, as the backlog entry said: rejected. The trip is shared
  household state on the server (`shopping-trip.json`), and the list is shared too; a
  per-browser memory would disagree between phones and needs JavaScript. Storing one more
  field next to the trip costs nothing and stays deterministic.
- **Keep the last market chosen automatically**: rejected, a trip should start only when
  someone says where they shop (the market card changes the list order).
- **Put the last market first even when it is closed**: rejected, an open market is the
  more useful suggestion right now; the last one leads its opening group instead.

## Design

- `ShoppingTrip` gets an optional `LastMarketId`. Ending a trip (emptying the list or
  tapping the chosen market again) writes `{ marketId: "", lastMarketId: <ended> }`
  instead of an empty file. Old files (`[{ "marketId": "…" }]`) read as before.
- `ShoppingListStore.LastTripMarketId()`: the current trip's market, else the remembered one.
- `MarketTrip.Order(markets, now, lastMarketId)`: after the opening rank, the last market
  comes first in its group, then distance and name as before. Pure, unit-tested.
- `TripMarkets`: the last market's button says "Wieder hier einkaufen" (new key
  `Shopping.Trip.Again` in all five locales); its accessible name stays "Heute bei … einkaufen".

## Architecture

Runtime only, plain comparison of stored data in `DAOlicious.Web/Shopping`; no ingest, no
network, no new store or file (one optional field in an existing household file, backward
compatible). Fits `docs/architecture.md`; no ADR needed.

## Tests

- Unit: order with a last market (open, closed, unknown id), store remembers after `Clear`
  and after ending the choice, old trip file still read.
- E2E (phone): after "Nicht mehr hier" the market's button reads "Wieder hier einkaufen".

## Risks

Low. A market removed from the favourites is simply not in the list (`Order` only sorts).

## Acceptance criteria

- After a trip ends, the market of that trip is the first open market on the shopping list
  and its button says "Wieder hier einkaufen".
- Nothing changes while a trip is running.

## Out of scope

Remembering more than one market, per-person habits, suggesting by weekday.
