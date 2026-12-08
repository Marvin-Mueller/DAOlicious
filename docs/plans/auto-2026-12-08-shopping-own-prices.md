# Last paid prices on the shopping list

- Status: implemented (automated)
- Date: 2026-12-08
- Origin: backlog entry `shopping-own-prices` (split off from shopping list stage 4, #76;
  Marvin's original shopping wish named prices)

## Problem and benefit

Live shop prices are rejected (no API, scraping breaks terms, `rejected.md`). Still, the
household wants a feel for what things cost, especially substitutes (lactose-free products
cost more). Noting "last paid" by hand gives that without any outside data.

## Alternatives considered

- **Price field on every open line**: clutters the main task (ticking off) on the busiest
  page; principle 3 (rare things collapsed).
- **Price per market**: more precise, but needs a matrix UI and more typing; the last price
  plus the market name it was paid at says enough for now.
- **Currency handling**: the household knows its currency; amounts are shown as numbers in
  the language's format.

## Design

- `Shopping/ShoppingPriceStore.cs`: `shopping-prices.json` next to the profiles, one
  `PaidPrice` (normalised item, name, amount, market name, time) per item, at most 500 (oldest
  go). `PaidPrice.TryParse` reads "2.40", "2,40", "2.–", "CHF 12.95"; refuses zero, huge or
  ambiguous ("1.234,50") input. Listed in `DataFiles` (backup, export, restore script).
- `Shopping/ShoppingPriceEndpoints.cs`: `POST /einkauf/preise`, pairs of `name`/`price`;
  empty or unreadable amounts are skipped; the market of the current trip is stored with it.
- UI: `Components/UI/ShopPrices.razor` inside the collapsed "Done" section: collapsed block
  "Note prices", one row per ticked-off line (name as label, decimal input prefilled with the
  last price), "Save prices". Afterwards the section stays open with "1 price saved".
  Open lines show a quiet note "Last 2.40 at Migros …".

## Architecture

Web project, Shopping area, one more JSON store like the market notes (atomic write via
`JsonListFile`). Runtime path: file reads and writes only. `docs/architecture.md` lists the
new file.

## Test strategy

`ShoppingPriceTests` (parsing, last price per item with case/space folding, nothing
readable writes nothing, cap). E2E `shopping-prices.spec.ts` (phone): add, tick off, note a
price, see the confirmation, put the item on the list again and see "Zuletzt 2.40", clean up.

## Risks

Little: household data only, nothing leaves the app.

## Acceptance criteria

- After a trip, prices can be noted for the ticked-off lines; next time the line shows them.

## Out of scope

Price history, totals per trip, per-market prices, currency.
