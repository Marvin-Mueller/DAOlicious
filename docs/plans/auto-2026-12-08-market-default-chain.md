# Plan: default market from the chain choice

Status: implemented in this PR · Date: 2026-12-08 · Origin: automatic (backlog
`market-default-chain`, idea from #134)

## Problem and benefit

"Where are you shopping?" on the shopping list only lists the household's favourite
markets. A household that searched nearby markets and picked its chains (#134), but never
tapped a heart, sees only "Mark your favourite markets…" and has to go to the markets page
first. The chain choice already says where they shop.

## Alternatives considered

- **Choose a trip market automatically on page load**: a state change on GET, and a
  wrong guess would quietly reorder the list (walking order). Rejected: suggest, one tap
  chooses.
- **Suggest the nearest markets of all chains** when no chain is chosen: noise for the
  households #134 was built for. Only the chosen chains count; without a choice the hint
  stays as before.
- **Trip at a non-favourite market**: walking order and notes are keyed to favourites
  (#102, #67). Starting a trip at a suggested market makes it a favourite instead, which is
  also what the household means ("we shop here").

## Design

- `MarketTrip.Suggested(favourites, nearby, chosenChains, now)` (pure): without favourites
  and with a search, the markets of the active chosen chains (`MarketChains.Active`, so a
  choice from another area suggests nothing), ordered like favourites (open, near), at most
  3.
- `ShoppingListPage`: reads the chain cookie of the device; shows the suggestions in
  `TripMarkets` with a hint ("From your chains nearby. Shop at one and it joins “Your
  markets”."), rows without favourite notes, heart not pressed.
- `POST /einkauf/markt`: a market from the loaded snapshot that is not a favourite yet is
  marked as favourite, then chosen; ids that were never loaded change nothing.
- Text `Shopping.Trip.Suggested` in de, en, es, gsw-zh, gsw-be; `data-tour="shop-markets"`
  on the section for the News spot.

## Architecture

Web project only; pure helper next to `MarketTrip.Order`; runtime reads the stored
snapshot and a cookie, no network.

## Tests

- `MarketTripTests`: nearest three of the chosen chain, nothing with favourites, without a
  search, without a chosen chain nearby.
- Page/endpoint tests: chain chip → suggestion on `/einkauf` (other chain hidden), "Shop
  here" makes it a favourite and the trip; an unknown id changes nothing.
- E2E: not added. The E2E data seeds one favourite that `walk-order.spec.ts` taps in
  parallel; removing it to reach the suggestion state would race with that spec. The tap
  path (form post from the rendered page) is covered by the integration test.

## Risks

- A device without the chain cookie sees no change (by design).

## Acceptance criteria

- No favourites + chains chosen → up to three markets of those chains with "Shop here".
- One tap starts the trip there and the market becomes one of the household's markets.

## Out of scope

- Suggestions next to existing favourites.
