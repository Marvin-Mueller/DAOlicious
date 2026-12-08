# Cost per serving from pack sizes (wish 27c)

Status: in review · 2026-12-08 · origin: automatic (developer agent), wish 27c
(`budget-per-serving`). Design: [ADR 0044](../adr/0044-budget-from-paid-prices.md), point 4
and its 27c addendum. Builds on 27b stage 1 (`budget-week`, #285).

## Problem and benefit
The shopping cost of 27b counts every item as one whole pack. For a recipe that uses 200 ml
of a litre of oat milk this overstates, and for one that needs 1.5 kg of potatoes from 1 kg
bags it understates. Households also want to know what one serving costs. Receipts usually
print the pack size ("Vollmilch UHT 1l") or the weight ("0.512 kg x 2.90"), so the app can
know it without guessing.

## Alternatives considered
- **Guessed or average pack sizes per item:** looks precise, is a guess (principles item 1,
  ADR 0044 rejected alternatives).
- **Pack sizes from scanned products (`ProductQuery.Quantity`):** belongs to the product, not
  to the price paid; linking them needs the household product memory (11c) to carry a
  barcode. Later idea.
- **A pack-size field in "Note prices":** a second input per row on the phone; left for later
  (see "Ideas for later"), receipts cover the common case without any typing.

## Fit (developer.md 4b)
1. **Flow and navigation:** no new place. The pack size is taken silently in the receipt
   check that already notes prices; the result shows in the existing cost line under
   "Auf die Einkaufsliste" (a second line "Pro Portion ca. 2.10").
2. **Concepts:** no second price memory: an optional field on `PaidPrice` in
   `shopping-prices.json`; older entries read as "no pack". Units follow the ingest's units.
3. **Design system:** the existing `hint` line; the serving price is its own second line in
   it (a separate fact, no dangling "·" when it wraps), muted, never traffic-light colours.
4. **Code architecture:** pure `PackSize` in `Shopping/` next to `ShoppingCost`; receipt
   reading stays in `ReceiptText` (pure). Runtime is arithmetic over stored data (ADR 0001).

## Design
- `PackSize(Amount, Unit)` with base units g, ml, stk. `InName(name, count)` reads the last
  size in a receipt name (`1l`, `0,5 L`, `2.5dl`, `4x125g`, `6er`, `3 Stk`); `OfLine` converts
  a recipe line; `Share` divides in the same unit only.
- `ReceiptLine.Pack`: item rows count packs when quantity × unit price equals the total;
  weighed rows give the weight; quantity rows multiply the name's size.
- Receipt check: hidden `pack` per matched row; a picked line carries its pack in the option
  value (`amount|pack|name`, old `amount|name` values still read). `ShoppingPriceStore.Note`
  stores it; tampered or implausible packs are dropped on load.
- `ShoppingCost`: `Sum` (whole packs needed), `Used` (shares), `Shared`, `Portions`;
  `PerServing` only when every priced item knows its pack share. `ForRecipe` sets the portions the lines are scaled to.
- Help "Wie rechnet die App den Einkauf aus?" explains packs and the serving price.

## Test strategy
- `PackSizeTests`: names, units, multipacks, nonsense; line conversion; round trip; receipt
  rows (quantity, weighed, quantity with size); option value old and new.
- `ShoppingCostPackTests`: shares and whole packs, units that do not convert, one item over
  several lines, the all-shared rule and the week, headcount on a recipe.
- Existing receipt, alias page and cost tests updated for the pack.
- UI: phone screenshots light and dark of the recipe page with priced packs. No new control,
  so no new interaction test.

## Risks
- A misread size in a receipt name (a product code like "M-Budget2"): only a number standing
  alone followed by a unit counts; packs above 100 kg/l are dropped.
- A recipe line in grams for an item bought in millilitres (cream) does not convert and
  counts the whole pack, as before.

## Acceptance criteria
- A receipt line with a size stores the pack with the price; hand-typed prices are unchanged.
- The shopping cost counts whole packs needed; the recipe shows a serving price only under
  every priced item has a known pack share; the week shows none.
- `scripts/check.sh` green.

## Out of scope
- Typing a pack size by hand, pack sizes from scanned products, a serving price on the week
  plan or the recipe list, the weekly budget (27b stage 2).
