# Plan: our product learned from receipts (wish 11c)

Status: built · Date: 2026-12-08 · Origin: automatic (developer agent), wish 11c in
`docs/automation/ideas.md`; stacked on 11b (#220, receipt lines to items), which is stacked
on 11a (#204); decision [ADR 0030](../adr/0030-receipts-into-paid-prices.md), overview
[`receipts-prices.md`](receipts-prices.md), hand-set product [#229](auto-2026-12-08-preferred-product.md)

## Problem and benefit

Since #229 the household can note per item which product it buys ("Valflora Vollmilch UHT
1l at Coop"), but only by typing it into the item sheet. A checked receipt already says, line
by line, which product was bought for which item at which market. One switch on the check
page turns that line into the item's product, so the list knows the product without typing.

## Alternatives considered

- **Store every matched line as an unconfirmed suggestion and ask later (in the item sheet or
  on the line):** a second state ("suggested") in the store, a second place to confirm, and
  receipt text kept without anyone choosing it (ADR 0030 keeps only what was confirmed). The
  person is already checking each line on the check page; confirming there is one tap at the
  moment they look at it.
- **Take every matched line as the product automatically:** a word match can be wrong
  (ADR 0030, 11b), and the wish asks for a confirmation and never to overwrite a hand-set
  product.
- **Product from the paid price entry:** a price is a dated event, the product a lasting
  choice (#229 kept them apart); the receipt only feeds both at the same time.

## Fit

1. **Flow:** lives on the existing receipt check (`/einkauf/beleg`), under the item's row,
   right where the matched line is shown. No new page, sheet, button or setting.
2. **Concepts:** writes into the one product store of #229 (`shopping-products.json`, same
   key and market matching); no second "learned products" list. The market is the one the
   person confirmed for the receipt, like the prices.
3. **Design system:** the existing `toggle` + `switch` row (as in the recipe filters), and a
   `hint` paragraph; one small spacing rule in `receipt.css`.
4. **Architecture:** web project only. `ReceiptCheck.Kept` (pure) reads the ticked rows,
   `ShoppingProductStore.Learn` writes only where no product exists for that item at the same
   market or at any market. Runtime: file reads and writes, no network, no LLM. No contract
   change.

Nothing existing moves.

## Design

- Check page: each item without a product (any market) that has a matched line, or could get
  a picked one, shows the switch "Als unser Produkt merken" (accessible name "<item>: diese
  Zeile als unser Produkt merken"), off by default; one hint above the items explains it.
- Every row posts a hidden `line` (the matched line's printed name, empty if none) next to
  `source` (the picked one); switches post `keep=<row index>`.
- Save (`/einkauf/preise`, receipt branch): `ReceiptCheck.Kept(rows, keep)` gives (item,
  product) for ticked rows with a line (matched first, else picked; at most 80 characters);
  `Learn(item, product, market, date)` after noting the prices.

## Test strategy

- Unit: `Kept` (ticked rows only, matched or picked line, repeated, unknown and invalid
  indices, overlong names), `Learn` (not over the same market or an any-market product,
  another market is its own entry, empty product).
- Integration (`MarketEndpointsTests`): read a receipt, the switch shows with its accessible
  name, saving with one ticked row stores that product only; the next receipt offers no
  switch for it and a posted one does not replace it.
- E2E (phone, `shopping-receipt.spec.ts`): tick the switch, save, the next read offers none,
  the open line shows "Unser Produkt …: <line>".

## Risks

- Receipt names are short and in capitals at some chains ("VALFL.VOLLM.UHT"); the product is
  kept as printed, and the household can edit it in the item sheet.
- The switch adds a row per item on long receipts; it shows only for items without a product.

## Acceptance criteria

- A ticked line becomes the item's product at the receipt's market; untouched lines change
  nothing.
- A product set before (by hand or from a receipt) is never replaced from a receipt.

## Out of scope

Suggesting products without a receipt, the market per line (48b), products from the chains'
sites (11e).
