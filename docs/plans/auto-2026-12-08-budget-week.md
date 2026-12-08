# Week within budget, stage 1: shopping cost (wish 27b)

Status: in review · 2026-12-08 · origin: automatic (developer agent), wish 27b
(`budget-week`). Design: [ADR 0044](../adr/0044-budget-from-paid-prices.md) and
[auto-2026-12-08-budget-design.md](auto-2026-12-08-budget-design.md).

## Problem and benefit
Cooking around intolerances costs more, and households want to see what a recipe or the
rest of the week will cost before shopping. The app already keeps what the household paid
per item (`shopping-prices.json`, noted by hand or from receipts) but never turns it into a
cost per recipe or week.

## Scope of this PR (stage 1 of 27b)
27b as written (ADR 0044) bundles four things: the `basic` stamp at ingest, the cost
line, the weekly budget with its sheet and store, and the cheaper preference in "Fill the
week". This PR builds the first two; they are useful on their own and every later step
reads them. The rest is stage 2 (`budget-limit`, see "Ideas for later" in the PR):
`plan-settings.json` with `PlanSettingsStore`, the budget sheet on `/woche` ("Budget
festlegen" / "von 120" / "über dem Budget") and the `WeekFill` preference.

## Alternatives considered
- **Build all of 27b at once:** one large PR with an ingest change, a new household store,
  a sheet and a `WeekFill` change; slower to review and to merge with the other open PRs
  around `/woche` (pantry, guests, meal prep). Split instead.
- **Cost from the current trip's market (as on the list):** the trip market belongs to the
  shopping list page (favourites, opening hours, chosen trip); a recipe or week is planned
  before a market is chosen. The cost takes the last price paid anywhere
  (`ShoppingPriceStore.All()`), the same price the list shows without a trip. Deviation from
  ADR 0044 point 1, noted here.
- **Basics by name at runtime:** forbidden by ADR 0001; stamped at ingest instead.

## Fit (developer.md 4b)
1. **Flow and navigation:** the cost is one quiet hint under the two shopping buttons it
   describes: "Auf die Einkaufsliste" on the recipe page and "Woche auf die Einkaufsliste" on
   `/woche`. No new page, tab, button or setting.
2. **Concepts:** no second price memory: `ShoppingPriceStore` and its `Total` are reused;
   the items are exactly the ones the two buttons add (`ShoppingList.FromRecipe`,
   `MealPlan.ShoppingEntries` over the same meals, now one helper
   `MealPlanEndpoints.Upcoming` for the button and the line). "Basic" is one stamp at
   ingest next to the department, later shared with the pantry's staples.
3. **Design system:** existing `hint` text with tabular numbers (`shop-cost.css`), muted,
   never traffic-light colours. One small component `ShoppingCostLine` used twice.
4. **Code architecture:** pure `ShoppingCost` next to `ShoppingPriceStore` in `Shopping/`;
   stamp in the ingest (`basics.py`, `basics.json` next to `departments.json`), read into
   `RecipeIngredientDto.Basic` and `ShoppingEntry.Basic`. Runtime is arithmetic over stored
   data (ADR 0001).

## Design
- **Ingest:** `basics.json` (stems matching at the end of a word like `departments.json`,
  whole words for "Wasser", fresh markers "frisch", "Bund", "Zweig" cancel), `basics.py`
  `is_basic(name, raw)`; `departments.annotate` stamps `basic` on every ingredient line.
  Substitutes are never basics (bought on purpose). No new column, no contract version:
  the field lives in `ingredients_json`; the rules fingerprint covers the package's
  `*.json`, so re-rating on the first start stamps existing rows (ADR 0019).
- **Read:** `RecipeIngredientDto.Basic` (false on older rows), `ShoppingEntry.Basic`
  (false for substitutes).
- **Rule:** `ShoppingCost.Of(entries, prices)`: distinct items by price key; an item is a
  basic only if every entry of it is; sum and count via `ShoppingPriceStore.Total`.
  `Estimable` = at least one price and at least half of the counted items priced.
- **UI:** "Einkauf ca. 14.30" / "Einkauf ca. 14.30 · 2 Zutaten ohne Preis" / "Noch zu wenig
  Preise für eine Schätzung"; nothing without any price. Help: "Wie rechnet die App den
  Einkauf aus?".

## Test strategy
- Python: `test_basics.py` (basics, counterexamples Ölsardinen, Zuckerschoten,
  Pfefferminze, Kokoswasser; fresh herbs; canonical name before raw text; annotate).
- C#: `ShoppingCostTests` (each item once, basics, mixed basic, unpriced, coverage below
  half, no prices, recipe with substitute and basic).
- UI: screenshots light and dark on the phone with demo data and noted prices. No new
  interactive control, so no new interaction test.

## Risks
- Whole packs overstate a single recipe: the label says "Einkauf" (what you buy), not a
  price per serving (27c).
- Few prices: the half rule and the "ohne Preis" count keep it honest.

## Acceptance criteria
- Recipe page and `/woche` show the line when prices exist, nothing otherwise.
- Salt, oil and spices never count; substitutes are priced as what is bought.
- `scripts/check.sh` green.

## Out of scope
- Weekly budget, budget sheet, `WeekFill` preference (stage 2).
- Cost per serving and pack sizes (27c).
