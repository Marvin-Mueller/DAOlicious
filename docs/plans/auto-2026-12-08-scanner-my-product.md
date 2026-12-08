# Plan: scan to tick off (wish 13e)

- Status: built (automatic, developer agent), 2026-12-08
- Origin: Marvin's wish 13e in `docs/automation/ideas.md`; scanner design
  `docs/plans/auto-2026-12-08-scanner-design.md` (fit point 1: "from 13e, ticks the matching
  line off"; point 2: "Mein Produkt shares the store of wish 11c"), ADR 0032
- Stacked on #240 (wish 13c, scan in the shop)

## Problem and benefit

In the shop the product is in the hand and the list is on the phone. After checking a
product, ticking its line off means closing the sheet, finding the line and tapping it. And
the product the household settled on is typed again by hand in the item sheet (11c). The
scan already knows both: it offers the matching line and can keep the product.

## Alternatives considered

- **Tick automatically on scan**: a wrong match would silently tick a line off, and checking
  a product is not buying it (the design keeps "check" separate from "add"). Rejected: one tap.
- **A second product memory with barcodes**: the design says 13e shares 11c's store; the
  barcode becomes an optional field on `ItemProduct` instead.
- **Matching through the knowledge base (product ingredients to canonical line names)**: a
  product's ingredient list says what is in it, not what it is ("Tomatensauce" lists tomato,
  oil, salt). The product name is the better signal; the kept barcode beats both.

## Fit

1. **Flow and navigation**: lives in the existing scan answer sheet on `/einkauf`, between the
   source line and "Next product"; no new page, button or setting. The sheet stays open after
   ticking (forms in a sheet keep it open), with a short confirmation, so scanning goes on.
2. **Concepts**: ticking uses the list's idempotent `SetDone`; "our product" is wish 11c's
   `ShoppingProductStore` (per item and trip market), now with the barcode when kept from a
   scan. No new store, no new term ("Als unser Produkt merken" matches "Unser Produkt").
3. **Design system**: `btn--secondary` with the check icon (like "Auf die Liste"), a plain
   checkbox row with a 44 px target, a `role=status` line for the confirmation; styles in
   `css/scanner.css`.
4. **Code architecture**: the matching is pure Domain (`ScannedProductLines`); the endpoint
   joins `ProductEndpoints` (`/einkauf/produkt-abhaken`); the section is its own component
   (`ProductScanLines`) so `ShoppingListPage` does not grow. Runtime reads stored rows only.

## Design

- `ScannedProductLines.Suggest(productName, barcode, openLines)`: lines whose kept product has
  this barcode first, then lines whose every word (3+ letters) appears inside a word of the
  product name ("Milch" in "Vollmilch"; "ß" = "ss", case ignored), longer names first, at most 3.
- `POST /einkauf/produkt-abhaken` (`code`, `key`, `keep=1`): ticks the line; with `keep` stores
  the product name from the products table (never from the form) for the line's item at the
  trip's market (a favourite, else any market) with the barcode; redirects to
  `/einkauf?scan=<code>&abgehakt=<key>`. Unknown code or line: back to the list, nothing changes.
- `ItemProduct.Barcode` (optional, JSON stays compatible); "keep" is pre-ticked when the line's
  kept product already has this barcode.

## Test strategy

Domain tests for matching (compounds, all words, barcode first, ß, limit); Web tests for the
endpoint (ticks only that line, idempotent, keeps name and barcode, ignores wrong code or line);
Playwright on the phone: add a line, scan by number, keep, tick, sheet stays with the
confirmation, line ticked, product shown, cleanup.

## Risks

- Name matching misses lines named differently from the product ("Rahm" vs "Sahne"); then the
  person ticks by hand as before, and once kept, the barcode matches next time.
- The base PR #240 may still change the answer component; this PR follows it.

## Acceptance criteria

- A scanned product shows the open lines it probably is, with a tick button each.
- Tapping ticks that line off and keeps the sheet on the answer with "X abgehakt."
- "Als unser Produkt merken" stores the product with its barcode for that item.

## Out of scope

- Suggesting products from receipts (11c learning) and ticking by scanning without the sheet.
- Pantry (20c).
