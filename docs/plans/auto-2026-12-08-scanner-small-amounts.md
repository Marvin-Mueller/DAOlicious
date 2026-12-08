# Products with small amounts (wish 13d)

Status: built · Date: 2026-12-08 · Origin: automatic (developer agent), Marvin's wish 13d ·
Decision: [ADR 0032](../adr/0032-products-as-one-line-per-ingredient-recipes.md), item 5 and
addendum 13d; [ADR 0028](../adr/0028-trait-doses.md) for the dose rule

## Problem and benefit

The scanner (13c) answers Red for every product with an ingredient a person avoids, even when
the person marked "small amounts are fine" for fructose or sorbitol and the label shows that a
serving has only a trace of it (a cereal bar with "Honig (2 %)"). Recipes already honour that
switch (wish 7b). Products should too, so the switch means the same everywhere, without ever
turning a product green by guessing.

## Alternatives considered

- **Open Food Facts' estimated percentages** (`percent_estimate`): rejected by ADR 0028/0032,
  "nothing turns small by guessing".
- **A product-only dose rule in C#:** a second rule that could drift from `TraitDoseRule`.
  Instead the ingest passes grams per serving as recipe amounts, and the existing rule decides.
- **Green like a recipe:** a recipe's amount is what the party eats; a product's serving is the
  producer's, and people often eat more. Yellow with the reason is honest (ADR 0032 item 2).
- **Computing the bound at runtime:** would put label parsing into the runtime path (CLAUDE.md).

## Fit

- **Flow:** nothing new to find. The answer card of "Check a product" on the shopping list
  shows a Yellow panel with the same "why" row as a recipe's small amount
  (`RecipeSmallAmounts`, reused); the switch lives where it already is (person settings).
- **Concepts:** reuses `SmallAmountsFine`, the dose classes in `flags_json` (`doses`) and
  `VerdictRule.IsLiftedBySmallAmount`. No new setting, store or column.
- **Design system:** the existing verdict panel in its warn tone and the existing why row; no
  new pattern.
- **Architecture:** ingest-only bound in Python (`product_doses.py`), the unchanged C# scorer
  classes it, the runtime only compares stored classes with the settings (pure
  `ProductAnswer`). No contract change: `doses` already exists in `flags_json`, the serving
  size is not stored.

## Design

- `ingest/daolicious_ingest/product_doses.py` (pure): `serving_grams(product)`,
  `share_bounds(lines)`, `grams_per_serving(lines, serving)`.
- `products.py`: a bracket that holds nothing but a percentage is the parent's share
  ("Tomaten (90 %)"); `ParsedProduct.serving_grams`.
- `product_import.py`: asks Open Food Facts for `serving_size`, `serving_quantity`,
  `serving_quantity_unit`; sends `servings: 1` and the grams as `g` amounts to the scorer.
- `ProductAnswer.Lifted` and the Yellow branch; `ProductEvaluation` returns the lifted flags as
  reasons; `ProductScanAnswer.razor` shows `Scan.Small` and the rows.
- Demo product "Haferriegel Demo" (`2000000000046`): honey at 2 %, 25 g serving.

## Test strategy

- Python: serving size only in grams, bounds (printed share, smallest before, nested, bracket
  share, `mind.` stays a qualifier), grams into the scorer, no serving → no amount.
- Domain: Yellow with the switch, Red without, large/unknown Red, group, unknown lines win.
- Data: a stored row with `doses` reads Yellow with honey as the reason.
- E2E (phone): person avoids fructose → Red; switch on → Yellow with honey; cleaned up.

## Risks

- Labels with inconsistent percentages: the bound uses the smallest printed share before a
  line, so a later larger share never raises it.
- Stored products keep no classes until their next fetch (ADR 0032 item 7 not built).

## Acceptance criteria

- Same product: Red without the switch, Yellow with it, honey named as the reason.
- Never Green through small amounts; unknown lines still "not sure".

## Out of scope

- Re-rating stored products (ADR 0032 item 7), traces as an option per trait, millilitre
  servings (drinks need a density per product).
