# Honest trip total

Status: in progress · Date: 2026-12-08 · Origin: automatic (review note on #159, idea from #166)

## Problem and benefit

"Note prices" shows "Together 23.40" for the ticked-off lines, summed from the last paid
prices. With a market chosen, `ShoppingPriceStore.All(market)` prefers that market's prices
but falls back to prices from other markets. The total then silently mixes markets and
reads like what this trip cost here.

## Design

- `ShoppingPriceStore.Total(prices, names, market)` also counts how many known prices come
  from another market (`Elsewhere`), only when a trip market is given.
- `ShopPrices.razor`: when `Elsewhere > 0`, a second short line under the total:
  "{n} of them from another market" (`Shopping.Prices.TotalElsewhere`, plural forms).
- Texts in de, en, es, gsw-zh, gsw-be.

## Architecture

Runtime only, pure function in the web project's price store; no ingest, no contract change.

## Tests

- Unit: totals with a market count other-market prices; without a market nothing counts.
- E2E: the prices spec checks the note only where it can set it up without racing other specs.

## Out of scope

Converting or estimating prices between markets.
