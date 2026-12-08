# Receipts, paid prices and products (wishes 11a to 11e)

Status: stage 1 built (11a, pasted text), 11b built ([plan](auto-2026-12-08-receipt-match.md)), 11c built ([by hand](auto-2026-12-08-preferred-product.md), [from receipts](auto-2026-12-08-preferred-product-receipts.md)) · Date: 2026-12-08 · Decision: [ADR 0030](../adr/0030-receipts-into-paid-prices.md)

Where receipts, paid prices and products live, so later stages fit in instead of being
glued onto `/einkauf`.

## Information architecture

| Thing | Lives in | Seen where |
|---|---|---|
| Paid price (item, market, amount, date) | `shopping-prices.json` (`PaidPrice`), one entry per item and market | line note "Last 2.40 at Coop", "Note prices" form, trip total |
| Receipt | nowhere: read, checked, gone | `/einkauf/beleg` (sub-step of "Note prices") |
| Receipt upload (photo/PDF, stage 2) | `import-drafts/<id>/` (`DraftStore`, kind "receipt") until read | import progress, then the same check page |
| Alias receipt text → item (11b) | `receipt-aliases.json` next to the prices | check page ("remember this") |
| Product per item and market (11c) | `shopping-products.json`, keyed by item and market (#229); a receipt line becomes one only when ticked on the check page | list line, item sheet, check page ("keep as our product") |
| Shop-site product data (11e) | stored next to the paid prices, marked "from the shop's site" | same places, with its date |

No new tab, no header button: the entry is the "Note prices" section under the ticked-off
lines, which is where people already note what they paid.

## Stages

1. **11a, text (this PR):** paste the receipt's text (loyalty apps and text PDFs let you
   copy it), heuristic reading in C# (`Shopping/Receipts`), match to the list, check, save
   through the "Note prices" endpoint with the receipt's date and market.
2. **11a, photo and PDF:** upload on the same page; Python job (ADR 0011 pipeline) reads
   text PDFs locally and photos with one vision call when `ANTHROPIC_API_KEY` is set;
   result lines into the draft folder, upload deleted, same check page.
3. **11b:** alias memory and better normalisation (brand prefixes, sizes, abbreviations).
4. **11c:** product per ingredient and market, learned from receipts.
5. **11d/11e:** research on the chains' sites, then data only from cleared chains.
