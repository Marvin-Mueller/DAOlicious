# Plan: our product per item (wish 11c)

Status: built · Date: 2026-12-08 · Origin: automatic (developer agent), wish 11c in
`docs/automation/ideas.md`; overview of receipts, prices and products in
`docs/plans/receipts-prices.md` (#204, open) and ADR 0030 (open)

## Problem and benefit

The list says "Laktosefreie Milch", but the household buys one particular product for it
(a lactose-free brand at Coop, an oat drink that foams). Whoever shops today has to know or
ask. A lasting household memory "for this item we buy this product, at this market" makes the
list say it, for everyone in the household, and lets later stages (receipts 11b, the market per
line 48b) build on one store.

## Alternatives considered

- **Learn it from receipts first (stacked on 11b, #220):** the wish as reworded on 2026-12-08
  (#216) asks for "set by hand first, receipts later"; hand entry needs no receipt and works
  today. Receipts can write into the same store later.
- **Product as part of the paid price entry (`shopping-prices.json`):** a price is a dated
  event per trip, a product is a lasting choice; tying them means a product disappears or
  changes when someone notes a price. Separate store, same key logic and the same market
  matching as prices (`ShoppingPriceStore.SameMarket`).
- **Per person:** the household shops together; one product per item and market for all.
- **Free text market:** only the household's own markets (favourites) or "any market", so
  the market name matches the trip like prices do.

## Fit

1. **Flow:** the product is set where the item is: the small signpost next to an open line
   already opened a per-item sheet ("move to another aisle", with the remembered aisle). That
   sheet becomes the **item sheet**: title = the item, "Our product" on top (one short form),
   "Department" below. No new page, button, tab or setting. The line shows the product as one
   more quiet note, like the last paid price.
2. **Concepts:** one household memory per item, next to the aisle memory
   (`shopping-aisles.json`) and keyed the same way (`ShoppingList.KeyOf`); market matching
   reuses `ShoppingPriceStore.SameMarket`. No second market list: the select offers the
   household's favourite markets.
3. **Design system:** existing sheet, `field`/`input`/`select`, `btn--secondary`,
   `shop-item__note`; only a section label and hairline inside the sheet (`shop-move.css`).
4. **Architecture:** web project only (`Shopping/ShoppingProductStore`), household folder and
   gate (ADR 0027), in `DataFiles` (backup, export) and the restore script. Runtime path is
   file reads and writes, no network, no LLM. No verdict touches it: a product never changes
   a traffic light (no medical promise).

Restructured: the opener's name changes from "Move X to another department" to
"X: department and product", the sheet title from "Move X to" to the item's name, with a
"Department" heading above the list (named in the changelog).

## Design

- `ItemProduct(Item, Product, Market?, At)`; `ShoppingProductStore.Set(name, product, market,
  at)` replaces the entry of that item and market, empty removes it, at most 80 characters,
  1000 entries.
- `All(market)`: without a trip the newest entry (it says the usual market); at a trip market
  that market's product, else the one for any market, else the newest.
- `POST /einkauf/produkt` (antiforgery): `name`, `product`, `market` (a favourite's id or empty);
  an unknown market id changes nothing.
- Line: "Unser Produkt: X" or "Unser Produkt bei Coop: X". Sheet: js/shop-move.js fills the
  line's name, its current product and market.
- Screenshots (390 px, light and dark): project files `produkt/`.

## Test strategy

- Unit (`ShoppingProductStoreTests`): spelling, reload, newest = usual, trip market first,
  any-market fallback, replace per market, empty removes, invalid input.
- Integration (`ShoppingProductEndpointsTests`): set through the endpoint, shown on the page and
  in the opener's data; unknown market ignored.
- E2E (phone, `shopping-product.spec.ts`): open the sheet, type, save, line shows it, reopen
  shows it, save empty removes it. `shopping-move-aisle.spec.ts` follows the new names.

## Risks

- The sheet grows; the product form is short and on top, the department list scrolls below.
- A product name saying "lactose-free" might be read as a rating: it is shown only as the
  household's note, never next to the traffic light.

## Out of scope

Learning products from receipts (after 11b), the market per line (48b), product hints from
the product name, Open Food Facts lookups (13).
