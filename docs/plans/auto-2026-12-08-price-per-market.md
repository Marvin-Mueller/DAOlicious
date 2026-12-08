# Price per market

- Status: implemented (automated)
- Date: 2026-12-08
- Origin: backlog entry `price-per-market` (idea from #139, #141)

## Problem and benefit

The shopping list remembered one "last paid" price per item, whichever market it was
paid at. Households that shop at two chains saw a Migros price while standing in Coop,
and the trip total mixed both. Keeping the last price per item **and market** and showing
the one of the current trip's market makes the note and the total fit the trip.

## Alternatives considered

- **Price matrix (item × market) in the UI**: more typing and a table on the busiest
  page; the line note already names the market, which is enough.
- **Market id instead of the name as key**: prices are already stored with the market
  name (#139); ids would need a migration of existing entries for no visible gain.
  Renaming a favourite market therefore starts a fresh price slot (acceptable).

## Design

- `Shopping/ShoppingPriceStore.cs`: one entry per item **and market** (market name,
  case-insensitive; "no market" is its own slot). `Note` replaces only the entry of the
  same market. `All(market)` returns per item the price paid at `market` if there is one,
  else the newest anywhere; its `Market` says where it was paid, so the existing
  "Last 2.40 at Migros" note stays truthful. Cap raised from 500 to 1000 entries.
- `ShoppingListPage.razor`: `Prices.All(_trip?.Name)`, so the line notes, the prefilled
  amounts and the "together" line use the chosen market's prices.
- Hint text under "Note prices" says "per market" (all five languages).
- Data: the file format is unchanged; existing files (one entry per item) read as before.

## Architecture

Web project, Shopping area, existing JSON store; runtime path stays file reads only.

## Test strategy

`ShoppingPriceTests`: trip market preferred, fallback to the newest elsewhere with its
market, total per market, a new price replaces only the same market (case-insensitive).
Existing E2E `shopping-prices.spec.ts` covers the unchanged UI flow.

## Risks

Low: household data only, backward-compatible file.

## Acceptance criteria

- At a chosen market, lines and total show the price last paid there; otherwise the
  newest price with the market it was paid at.

## Out of scope

Price history, comparison between markets, currency.
