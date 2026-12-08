# Plan: nutrition per serving on the recipe page (wish 12d)

Status: built · Date: 2026-12-08 · Origin: automatic (Marvin's wish 12d,
`nutrition-recipe-page`) · Stacked on #227 (`nutrition-ingest`) · Builds on:
[ADR 0031](../adr/0031-nutrition-as-its-own-axis.md),
[nutrition design](auto-2026-12-08-nutrition-design.md)

## Problem and benefit

Stage 12c stores nutrient values per ingredient line, but nothing shows them. People who
cook for intolerances often also watch energy, fat or salt; they want to see a serving's
values on the recipe, counted with the substitute they will actually use.

## Alternatives considered

- **Sum in the Web project**: would put domain logic in a page; ADR 0031 puts the pure sum
  in `DAOlicious.Domain` (`NutritionSummary`).
- **Reuse `RecipeNutrition`/`NutritionLine` of `DAOlicious.Knowledge`**: the runtime must
  not reference the knowledge base (ADR 0001); the Domain gets its own small read types
  (`StoredNutrition`, `StoredNutritionLine`).
- **Recompute the chosen substitute in the page**: the evaluation already chooses it;
  `EvaluatedFor` now also returns the chosen candidate per stored flag
  (`ChosenCandidates`), with the same rule as the ingredient list and the shopping list.
- **Scale values with "Today for"**: rejected in ADR 0031 (values are per person).
- **Show values when servings are unknown** ("for the whole recipe"): would break "always
  per person" (glossary); the row stays hidden until the household sets the portions.

## Fit (developer.md 4b)

1. **Flow and navigation:** the row sits at the end of the ingredient list
   (`RecipeIngredients`), as fixed by 12b. No new page, tab, button or setting.
2. **Concepts:** reuses the substitute choice of the evaluation, the servings of the
   portions feature (household correction first), the glossary terms "Nährwerte pro
   Person" and "vom Tag", `ShoppingList.NameOf` for the names of not-counted lines and
   `FlagText.ShortAction` for the counted substitute's name.
3. **Design system:** new building block "Nutrition row" (`details.nutri`,
   `css/nutrition.css`) as specified by 12b, added to `docs/design/README.md` and the
   `/design` catalogue. No traffic-light colours, the "vom Tag" column never coloured.
4. **Code architecture:** `NutritionSummary` + `ReferenceIntake` (pure) in Domain;
   `nutrition_json` reader in Data (`SqliteRecipeQuery.Nutrition.cs`), `RecipeDetail`
   gains `Nutrition` and `ChosenCandidates`; the component only formats. Runtime only sums
   and divides; no knowledge base, no network.

Nothing existing moves or disappears.

## Design

- Values: stored line values (or the chosen candidate's swap vector) summed, divided by
  the servings. A chosen substitute whose food is not in the table is "not counted",
  never replaced by the original's values.
- Certainty: every relevant line counted → "≈" values and "Geschätzt aus öffentlichen
  Tabellen"; from 80 % → "Grobe Schätzung …, nicht gezählt: …"; below → no row.
- Reference intakes: EU 1169/2011 annex XIII (2000 kcal, 70 g fat, 20 g saturates, 260 g
  carbohydrate, 90 g sugars, 50 g protein, 6 g salt); fibre has none.
- Text change against the 12b draft: "Mit {Ersatz} gerechnet" became
  "Ersatz eingerechnet: {Ersatz}." because substitute names cannot be declined in German.
- Help: a new question "Woher kommen die Nährwerte?".

## Test strategy

Domain `NutritionSummaryTests` (sum, swap, null swap, identical swap, servings halving,
certainty thresholds, reference percent); Data `NutritionReadTests` (reader, malformed and
newer shapes, chosen candidate per audience incl. a milk allergy that picks a candidate
missing from the table); E2E `nutrition.spec.ts` (open/close on phone and desktop, rows,
no row below 80 %, axe on the opened table light and dark).

## Risks

- Real recipes stay without values until the BLS table is imported (12c); the demo shows
  values from the demo excerpt only.
- Rounding: grams whole from 10 g, one decimal below; energy whole.

## Acceptance criteria

- The recipe page shows "Nährwerte pro Person" collapsed at the end of the ingredients
  for recipes with enough counted lines and known servings; opened, eight values with
  "vom Tag" and the note; light and dark; no horizontal scroll at 390 px.
- Changing "Today for" to someone who needs a substitute changes the values.

## Out of scope

Scores (12e), diary totals (12f), filters or sorting by nutrition, values for drinks.
