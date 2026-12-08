# Prices from a receipt (`receipt-import`, wish 11a, stage 1)

Status: implemented · Date: 2026-12-08 · Origin: automatic (Marvin's wish 11a)
Overall plan: [receipts-prices.md](receipts-prices.md) · Decision: [ADR 0030](../adr/0030-receipts-into-paid-prices.md)

## Problem and benefit

Noting prices after a trip means typing each amount. The text of a digital receipt already
has them. Pasting it and checking the prefilled amounts takes seconds and keeps the prices
honest (the receipt's date, the receipt's market).

## Alternatives considered

- **Photo first, with a vision call:** most convenient, but needs the background job,
  upload handling and the API key path; built as stage 2 on the same check page.
- **A receipt store or a receipt draft type:** a second draft system next to the import
  drafts; rejected (ADR 0030). The check step needs no storage for text.
- **Parsing in Python:** text parsing is cheap and pure; a Python round trip would add a
  job queue for nothing. Photos and PDFs go to Python in stage 2.

## Fit

1. **Flow:** the entry is a quiet button inside "Note prices" (under the ticked-off lines),
   where people already note what they paid. The check page `/einkauf/beleg` is a sub-step
   with a back link, like the draft check of the import; no navigation entry.
2. **Concepts:** no new store. Prices from a receipt are ordinary `PaidPrice` entries; the
   form posts to the existing "Note prices" endpoint. Markets come from the favourites.
3. **Design system:** existing `field`, `input`, `select`, `Notice`, `actions`, the
   `shop-prices__row` rows; a small `receipt.css` for the date/market pair and the
   "matched line" note. A new `receipt` icon in `Icon.razor`.
4. **Architecture:** pure helpers in `Web/Shopping/Receipts` (unit-tested), page reads
   stores through DI like the shopping page. No contract change.

## Design

- `ReceiptText.Read(text)`: rows ending in a price are items (last price = line total,
  optional VAT code); discounts (negative or "Aktion/Rabatt") net into the item above;
  totals, payment, VAT, loyalty, deposit and bag lines are skipped; chain from a header
  word; first printed date.
- `ReceiptMatch.Match(items, lines)`: words of the list item must be words of the receipt
  line or the end of one ("Voll|milch", the compound head), in a second pass also the start
  ("Rahm|quark"); the item with the fewest possible lines picks first; each line used once;
  umlauts folded both ways ("Rüebli" = "RUEBLI").
- `ReceiptCheck`: items = ticked-off lines (else the whole list), market preselection,
  date → `At` (noon UTC of a past date within 400 days, else now).
- `ShoppingPriceStore.Note`: an older price no longer replaces a newer one of the same
  item and market.

## Test strategy

Unit tests for reading, matching, preselection and dates (`ReceiptTests`), store rule
(`ShoppingPriceTests`), page integration (`MarketReceiptPageTests`: read, preselect, save,
line shows the price), Playwright on the phone (`shopping-receipt.spec.ts`).

## Risks

- Receipt layouts vary; the heuristic misses some lines. Mitigation: unmatched lines are
  listed, every amount is editable, nothing saves without the person.
- Matching short words wrongly ("Rahm" in "Rahmquark"): the person sees the matched line
  under each item and can clear the amount.

## Acceptance criteria

- Pasting a receipt prefills the amounts of matching list items, the date and the market.
- Saving notes the prices with that date and market; the list shows them.
- The pasted text is not stored anywhere.

## Out of scope

Photo and PDF upload (stage 2), alias memory (11b), products (11c), shop sites (11d/11e).
