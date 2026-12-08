# Plan: products at import (wish 13b)

Status: built · Date: 2026-12-08 · Origin: automatic (developer agent), wish 13b in
`docs/automation/ideas.md`. Builds on [ADR 0032](../adr/0032-products-as-one-line-per-ingredient-recipes.md)
and the design plan [`auto-2026-12-08-scanner-design.md`](auto-2026-12-08-scanner-design.md).

## Problem and benefit

The scanner (13c) needs a rated product for a barcode before it can answer anything. This
stage is the ingest half: fetch one product, turn its label into lines, rate them with the
same knowledge base and scorer as recipe lines, store the result. No UI yet.

## Alternatives considered

- **Open Food Facts' parsed `ingredients` tree for the structure:** the tree is built from
  the product's main language, which for Swiss products is often French; the German text
  would then have to be matched back to it. The German text is split directly instead
  (commas and semicolons at bracket depth 0, bracket contents as nested lines, decimal commas
  kept), and only the percentage printed right after a name counts. `percent_estimate` is
  never read (ADR 0032, item 5).
- **Telling the C# scorer "no substitutes" with a new input field:** the Python side drops
  the substitution candidates of each flag instead; the scorer stays one code path.
- **Deriving "unknown" in Python:** the knowledge base lives in C#; the CLI reports the
  canonical names it has no entry for when the input asks (`report_unknown`), so recipe
  output stays byte-identical.

## Fit

1. **Flow and navigation:** none in this stage; the scan sheet on `/einkauf` is 13c.
2. **Concepts:** reuses the recipe line model (`raw`, `canonical_name`, role `defining`),
   the scorer, `flags_json` (flags version 4), `rules_stamp` and `parse_ingredients`. The
   lactose-free claim reuses the `laktosefrei` qualifier of `traits.json`. The only new store
   is the `products` table that ADR 0032 decided.
3. **Design system:** n/a (no UI).
4. **Code architecture:** Python ingest only fetches, parses and writes (`products.py` pure,
   `product_import.py` with injectable network and scorer); rating stays in C#
   (`IngestProcessor` reports unknown lines). Contract version 3 on both sides (version 2 went to nutrition, #227).

## Design

- `products.py` (pure): `normalise_barcode` (EAN-8, UPC-A, EAN-13, GTIN-14, GS1 check digit,
  stored as GTIN-13/14), `lookup_code`, `parse_product` (states `ok`, `no-ingredients`,
  `other-language`, `not-found`), `split_label`, `traces_of` (Open Food Facts trace tags to
  our trait names), `lactose_free_claim` (label tag, name, or lactase in the list).
- `product_import.py`: one GET of `/api/v2/product/<code>.json?fields=…` with a naming
  User-Agent, 10 s timeout, one retry on 5xx or no answer, 404 = not found; `rate_product`
  scores the lines with role `defining`, drops substitutes, computes coverage (recognised
  lines ÷ all lines); `upsert_product`; CLI `python -m daolicious_ingest.product_import`.
- Table `products` (contract v3): barcode, name, brand, quantity, state, lines_json,
  flags_json, unknown_json, traces_json, coverage, lactose_free, flags_version, rules_stamp,
  source_modified, fetched_at. No images.

## Test strategy

`ingest/tests/test_products.py` (barcodes, label splitting, percentages, states, traces,
claim, fetch retry and 404, storage with a fake scorer), contract tests on both sides, and
`UnknownIngredientsTests` for the CLI field. Manually: the real CLI with the demo excerpt
rates a lactose-free yoghurt fixture with lactose `None` and `Milk` kept.

## Risks and limits

- **Coverage:** with the demo excerpt basics such as water, salt and sugar are unknown, so
  most demo products would be "unknown". The full SIGHI list knows more; the knowledge base
  entries for neutral basics and the additives (E numbers) the list rates are their own
  knowledge-base stage (`maintain-knowledge-base`), before 13c shows answers. The measured
  demo coverage is reported in the PR.
- **Compound parent lines** (`Gewürze`, `Schokolade`, `Füllung`) are scored as lines of
  their own and will mostly be unknown, which drags coverage down even when every
  sub-ingredient is known. 13c can skip a compound parent whose nested lines are all
  recognised when it computes the answer; `split_label` keeps the nesting (at any depth)
  for that.
- **UPC-E:** an 8-digit code alone cannot tell UPC-E from EAN-8, so `normalise_barcode`
  reads 8 digits as EAN-8. The scanner (13c) knows the format and expands a UPC-E with
  `upce_to_upca` before it calls the import.
- Re-rating stored products after a rules update (ADR 0032, item 7) and the 30-day refresh
  come with 13c, where the import queue starts the job.
- Schema version races: #227 (nutrition) also raises the schema to 2. Whichever merges
  second takes version 3 when it merges master in.

## Acceptance criteria

- A valid barcode is fetched once, rated and stored; an invalid one writes nothing.
- A product without a German list is stored with its state and never scored.
- Every line is load-bearing and carries no substitute; unknown lines are listed.
- A lactose-free milk or yoghurt has lactose `None`; `Milk` and histamine flags stay.

## Out of scope

UI, import queue (`ImportJobKind.Product`), C# read side (`IProductQuery`, `ProductAnswer`),
additive knowledge base entries, re-rating of products.

**Departure from ADR 0032:** its Consequences put "the E numbers the list rates" into
stage 13b. This PR moves them, together with neutral basics, into a knowledge-base stage of
their own (slug `product-basics-kb`, listed under "Ideas for later" in the PR), which has to
land before 13c shows answers. The ADR line is updated when that stage is built, since the
ADR itself still sits in the open base PR #217.
