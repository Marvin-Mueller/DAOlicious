# Trip total from noted prices

- Status: implemented (automated)
- Date: 2026-12-08
- Origin: quick idea run (backlog empty), "Ideas for later" of #139. Score: N 2, U 0,
  A 1, R 0 = 2.0. Stacked on #139.

## Problem and benefit

After noting prices, the household wants to know what the trip came to, without adding up
in their head.

## Alternatives considered

- **A running total on the open list**: would mix old prices into the shopping itself and
  suggest a budget feature; the ticked-off lines are what was bought.
- **Storing trips with totals (history)**: more data and UI for little gain now.

## Design

`ShoppingPriceStore.Total(prices, names)`: sum of the last paid prices of the ticked-off
lines (each item once), how many have a price and how many there are. `ShopPrices.razor`
shows "Together 14.30" or "Together 2.40, for 1 of 3 items" under the hint, only when at
least one price is known. Texts in all five languages.

## Architecture

Pure helper on the existing store, runtime only reads the JSON file. No new data.

## Test strategy

`ShoppingPriceTests.Total_SumsTheKnownPrices_EachItemOnce`; E2E `shopping-prices.spec.ts`
checks the line appears (made robust against lines other specs tick off in parallel).

## Risks, acceptance, out of scope

No risk. Accepted when the total appears with the noted prices. History and budgets are
out of scope.
