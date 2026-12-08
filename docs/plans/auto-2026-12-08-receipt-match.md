# Plan: receipt lines to items, with an alias memory (wish 11b)

Status: built · Date: 2026-12-08 · Origin: automatic (developer agent), wish 11b in
`docs/automation/ideas.md`; stacked on wish 11a (#204), decision [ADR 0030](../adr/0030-receipts-into-paid-prices.md),
overview [`receipts-prices.md`](receipts-prices.md)

## Problem and benefit

Receipts print their own names ("M-Budget Drink UHT 1l", "LF Vollm.") for what the list calls
"Milch" or "Laktosefreie Milch". Stage 11a matches by words only, so such lines stay unmatched
and the household types the price by hand every time. Teaching the app a line once, and
spelling out common abbreviations, makes the next receipt from the same chain go through
without typing.

## Alternatives considered

- **Match receipt lines against the knowledge base (canonical ingredients):** list items are
  free text ("Haferflocken fein"), receipt lines are product names; the list is what prices
  attach to (ADR 0030), so the alias goes from receipt text to list item.
- **Fuzzy matching (edit distance):** finds "Milch" in "Mlich" but also "Reis" in "Preis";
  wrong prices are worse than a missing one.
- **Remember every automatic match too:** would freeze a heuristic mistake; only lines a person
  picked are remembered.
- **Keep the receipt as a draft between the steps:** the receipt is not stored (ADR 0030); the
  pick carries the line's amount and text in the form instead.

## Fit

The pick lives where the problem shows: on the existing check page (`/einkauf/beleg`), under
the price field of an item that found no line, as a plain select of the lines no item took
(the same lines the "lines without an item" disclosure already lists). No new page, sheet or
setting. The memory is one more file in the household folder next to the paid prices
(`receipt-aliases.json`, ADR 0027), listed in `DataFiles`, the backup and the restore script,
like every store. Matching stays one pure class (`ReceiptMatch`), which now takes the aliases
first. The 11c "my product" store can later read the same aliases. Nothing existing moves.

## Design

- `ReceiptMatch.AliasKey`: the line's words as matching reads them (folded, no sizes, prices or
  short tokens), so "Drink UHT 1l" and "DRINK UHT 0.5L" share a key.
- `ReceiptMatch.Match(items, lines, aliases)`: taught lines go to their item first (only when
  the item is on the list), then the word heuristic of 11a.
- Words: receipt abbreviations spelled out (`LF`, `Laktosefr.`, `Vollm.`, `Magerm.`, `Jog(h).`,
  `Kart.`, `Karott.`, `Zwieb.`); adjective and plural endings dropped from words of six letters
  or more, keeping at least five ("laktosefreie" = "laktosefrei", "Zwiebeln" = "Zwiebel";
  "Butter" stays "Butter").
- Check page: an item without a line gets a select ("Keine Zeile gewählt" or one of the
  unmatched lines with its amount) and one hint line above the items. Every item row posts a
  `source` field so the arrays stay aligned.
- Save (`/einkauf/preise`, receipt branch): `ReceiptCheck.Picked` fills an empty price from the
  picked line and returns the aliases; `ReceiptAliasStore.Remember` stores them (newest wins,
  at most 500). The picked value is `amount|text`; a tampered value is ignored.

## Architecture

Web project only (`Shopping/Receipts`), runtime path: file reads and writes, no network, no
LLM. No contract change, no ingest change.

## Test strategy

- Unit: alias key, alias match first and only for items on the list, abbreviations and endings
  (with a "Butter" counterexample), source value round trip and tampering, `Picked`, the store.
- Integration (`MarketEndpointsTests`): read a receipt with an unmatched line, save with a pick
  and an empty price, the price is noted, the next reading matches by itself.
- E2E (phone): pick a line, save, read the same receipt again, the line is matched.
- The market test host now keeps paid prices and aliases in its own temp folder (it wrote into
  the repository's `data/` before, which is why #204 carried a stray `data/shopping-prices.json`;
  removed here).

## Risks

- A wrong pick teaches a wrong alias; picking another line for the item next time replaces it
  only for that line's text. A way to see and delete aliases is listed under ideas.
- Endings: stemming could merge two different list items ("Tomaten" and "Tomate" become one,
  which is intended); the five-letter floor keeps short words intact.

## Acceptance criteria

- A line picked once is matched to its item on the next receipt, also with another size or price.
- An empty price field with a picked line saves the line's amount; a typed amount wins.
- No receipt text other than the folded words of picked lines is stored.

## Out of scope

Photo and PDF receipts (11a stage 2), product per ingredient (11c), editing the alias list.
