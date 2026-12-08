# ADR 0030: Receipts feed the paid prices, through the "Note prices" form

Status: accepted · Date: 2026-12-08 · Origin: wish 11a (`receipt-import`)

## Context

The household notes what it paid per item and market by hand (`shopping-prices.json`,
`PaidPrice`). Typing every price after a trip is tedious; the chains' loyalty apps hand out
digital receipts whose text can be copied, and paper receipts can be photographed. Wish 11a
asks for prices from a receipt, checked by the household before saving, without a second
draft system, without a new tab and without keeping more than needed.

## Decision

1. **One price store.** A receipt does not get its own store. Its checked lines become
   ordinary `PaidPrice` entries (per item and market), with the **receipt's date** as `At`.
   `ShoppingPriceStore.Note` keeps a newer price of the same item and market instead of
   replacing it with an older receipt's price. Products (11c) and aliases (11b) will grow
   next to it, not in a parallel price list.
2. **The check step is the "Note prices" form.** `/einkauf/beleg` is a sub-step of the
   shopping list (reached from "Note prices", back link to the list, no navigation entry).
   It shows the same item rows as "Note prices", prefilled from the receipt, plus the date
   and a market picker (favourites, preselected from the chain in the receipt header or the
   trip's market), and posts to the same endpoint (`/einkauf/preise`) with a marker field.
   Nothing is saved before the person confirms.
3. **Text receipts are read at request time, in C#.** Reading pasted text
   (`Shopping/Receipts/ReceiptText`, `ReceiptMatch`) is a pure, deterministic heuristic over
   a few kilobytes: no network, no LLM, no recipe scoring. It touches household data only,
   so it does not break the ingest/runtime split of ADR 0001.
4. **Photos and PDFs go through the import pipeline (next stage).** Reading an image or a
   PDF is expensive and may call Claude; it runs as a background job in the Python ingest
   like the photo import (ADR 0011), writes its text or lines into a `DraftStore` folder
   (`import-drafts/`, kind "receipt"), deletes the upload once read, and lands on the same
   check page. No second draft system.
5. **Privacy.** The pasted text is never stored or logged; it lives only for the request
   that reads it. Only the checked item name, amount, market name and date are saved, so
   loyalty card numbers, payment card digits and cashier names never reach the household
   folder, the backup or the export.

## Consequences

- No contract change, no new data file, no backup change.
- Matching is a plain heuristic (words, compound parts, umlaut folding); receipt lines it
  misses are listed under the form so a price can still be typed. 11b adds an alias memory.
- Receipts without a list (nothing on the shopping list) cannot be noted yet; the page says so.
