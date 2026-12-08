# Compare market prices

- Status: implemented (automated)
- Date: 2026-12-08
- Origin: backlog entry `price-other-market` (idea from #159)

## Problem and benefit

Since #159 the shopping list keeps the last paid price per item and market, but a line
shows only one of them (the trip market's, else the newest). Households that shop at two
chains want to see at a glance where an item was cheaper last time, without a separate
screen: "Last 2.80 at Coop · Migros 2.40".

## Alternatives considered

- **Price table per item (sheet)**: an extra tap and a new control on the busiest page
  for a glance-only need.
- **Show only the cheapest other market**: hides the information that two other markets
  are similar; two entries are still short enough for one or two lines on the phone.
- **Live shop prices**: rejected entirely before (docs/product/rejected.md).

## Design

- `Shopping/ShoppingPriceStore.cs`: `Elsewhere(market, max = 2)` returns per item the last
  prices at other **named** markets than the one `All(market)` shows, newest first, one per
  market. Entries without a market are not compared (no place to name).
- `Components/UI/ShopLinePrice.razor`: the price note of an open line (moved out of
  `ShoppingListPage.razor`), plus " · Migros 2.40" per other market. The text is one inline
  run inside the flex note, so it wraps like a sentence; `wwwroot/css/shop-line-price.css`
  keeps a market and its price together.
- New text key `Shopping.Prices.Other` (`{1} {0}`) in all five languages; amounts in the
  culture of the language.
- Data: no change to `shopping-prices.json`.

## Architecture

Web project, Shopping area, existing JSON store; the page gets the data through the store
as before. Runtime path: file reads only, no network.

## Test strategy

`ShoppingPriceTests.Elsewhere_…`: other markets newest first without the shown one, items
with one market left out, `max` cap, fallback case (shown newest price not repeated).
Existing E2E `shopping-prices.spec.ts` keeps covering the single-market note text. Visual
check with seeded prices at three markets, phone light and dark.

## Risks

Low: display only, household data only.

## Acceptance criteria

- An open line whose item has prices at several markets shows the shown price plus up to
  two other markets with their last price; with one market nothing changes.

## Out of scope

Price history, cheapest-market suggestions, currency.
