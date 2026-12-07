# Shopping list stage 4: hints per chain

- Status: implemented (automated), own prices split off
- Date: 2026-12-07
- Origin: Marvin's wish no. 3 in `docs/automation/ideas.md`, stage 4 in
  `docs/plans/shopping-list.md`. Stacked on #75 (stage 3, favorite markets).

## Problem and benefit

The shopping list says „Hafermilch statt Milch“ ("oat milk instead of milk"), and in the
store you then look for the right corner. The big chains have their own lines for lactose-
and gluten-free products („aha!“ at Migros, „Free From“ at Coop). Knowing that, you find the
substitute faster. There is no live data from retailers (research in `shopping-list.md`), so
it's hand-maintained knowledge.

## Alternatives considered

- **Hint per ingredient** („laktosefreie Milch: aha! Vollmilch“): would need a mapping
  substitute → product, either as a lookup at runtime (violates the ingest/runtime cut)
  or as a new field in `flags_json` (schema change, old recipes only after „Neu
  bewerten“, re-assess). Too much for the benefit; the line per chain covers the essentials.
- **Hints in the C# code or in the web app**: would be a knowledge base at runtime. Rejected.
- **Own prices ("last paid")**: a topic of its own (input, storage per
  item), split off as a separate item in the feature map.

## Design

- `ingest/daolicious_ingest/chain_hints.json`: hand-maintained, per chain key
  (as in `markets.py`) lines with `line` (proper name) and `kinds` (`lactose`, `gluten`).
  Only lines documented on the chain's pages or product pages (Migros aha!,
  Coop Free From, Aldi Milsani laktosefrei, Lidl Milbona laktosefrei, REWE frei von).
- `markets.py` loads the file (validated: known chain, line not empty, only known
  kinds; a broken file means "no hints", never a failed load) and
  writes them per market as `hints` into `markets.json`.
- C#: `Market.Hints` (optional, old files without the field work), `MarketHint`.
  `MarketStore` normalizes (unknown kinds and empty lines are dropped). Favorites
  are copies; a new snapshot brings the current hints.
- UI: `MarketRow` shows per line „Ersatz im Regal: aha! (laktosefrei, glutenfrei)“
  ("Substitute on the shelf: aha! (lactose-free, gluten-free)").
  On the markets page always, on the shopping list only while an open item is a
  substitute (otherwise noise). Texts in all five languages, the line name is a proper name.

## Architecture

Fits ADR 0014 (markets from OpenStreetMap): knowledge and enrichment in the ingest
(Python, at the push of a button), the runtime only reads `markets.json`. No network, no
knowledge base, no assessment at runtime. No new dependency, no ADR needed.

## Test strategy

- Python: the shipped file is valid and ends up in `parse_markets`; validation
  (unknown chain/kind, empty line, broken and missing file).
- C#: normalization of the hints and null values; integration: hint on the
  shopping list only with a substitute, on the markets page always.
- Phone screenshots light/dark of `/einkauf` and `/einkauf/maerkte`.

## Risks

- Product ranges change; the file is hand-maintained and dated. A wrong
  hint only costs a look at the shelf, no traffic light depends on it.
- Markets loaded before this PR only show hints after „Neu laden“ ("Reload").

## Acceptance criteria

- With a substitute on the list, a favorite Migros market shows „Ersatz im Regal: aha!
  (laktosefrei, glutenfrei)“; without a substitute it doesn't.
- Chains without a maintained line (Denner, Volg, Spar, Edeka) show nothing.
- Old `markets.json` without `hints` keeps working.

## Out of scope

- Own prices ("last paid").
- Hints per ingredient or per product; histamine (no own-brand line known).
