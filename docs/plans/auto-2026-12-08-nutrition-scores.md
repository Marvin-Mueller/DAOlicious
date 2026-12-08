# Plan: Nutri-Score and balanced plate (wish 12e)

Status: built · Date: 2026-12-08 · Origin: automatic (Marvin's wish 12e, `nutrition-scores`)
· Stacked on 12c (`auto/nutrition-ingest`, #227) · Builds on
[ADR 0031](../adr/0031-nutrition-as-its-own-axis.md), [nutrition design](auto-2026-12-08-nutrition-design.md),
[nutrition plan](nutrition.md)

## Problem and benefit

People who care about more than tolerance want a quick sense of how balanced a dish is,
without reading eight numbers. The nutrition plan settled on two optional scores: the
Nutri-Score letter (2023 method, official and known from packs in CH and DE) and the Swiss
"optimal plate" (vegetables, protein, starch), which says more about a home-cooked meal.
Each person picks one (or none) for the recipe list.

## Alternatives considered

- **Score at runtime from summed values**: forbidden by ADR 0001/0031 ("no scoring at
  runtime"); the runtime only picks between two stored variants.
- **One score for everyone**: the plan and ADR 0031 point 9 make it a per-person choice,
  default none, so nobody who does not care sees more.
- **Coloured Nutri-Score logo**: a registered label, and green/red next to the traffic light
  would read as "tolerable". Neutral outlined badge with the text "Nutri B" instead.
- **Food groups in the ingredient mapping** (per key) instead of the food table: the group
  belongs to the food; the BLS has it in its code, so the converter can fill it.
- **Filter "only A/B" in the list**: the wish names it, but with today's mapping coverage
  most real recipes have no score yet; a filter would hide them. Later, once coverage is known
  (nutrition plan "out of scope").

## Fit (developer.md 4b)

1. **Flow and navigation:** no new page, tab or button. The badge sits in the existing meta
   line of the recipe row (`RecipeRow` child content on Home), next to the traffic light but
   after the time, as the nutrition design fixed. The choice is one more group "Nährwerte"
   inside the existing person form (saved with it), as designed in 12b.
2. **Concepts:** reuses the substitute choice of the evaluation (`VerdictRule.ChooseSubstitution`,
   same as ingredient and shopping list), "Today for" (whose people chose a score), the person
   profile (setting on `PersonProfile`, not in `IntoleranceSettings`: never a verdict input),
   and the nutrition column of 12c. No new store.
3. **Design system:** new building block `.score-badge` / `<ScoreBadges>` as designed in 12b,
   added to `/design` (list example) and `docs/design/README.md`. The choice uses the existing
   `.segmented--radio`.
4. **Code architecture:** as ADR 0031 point 6: `NutriScore2023`, `PlateCheck`, `FoodGroup` are
   pure Domain types; `NutritionScoring` (Knowledge) runs in the ingest only; the read side
   (`RecipeScores` in Data) parses and picks; Web only renders. No new project, no `Program.cs`
   change.

## Design

- **Food table** gains an optional `group` per food (`vegetable`, `fruit`, `legume`, `starch`,
  `protein`, `red-meat`, `dairy`, `cheese`, `fat`, `sugar`; missing = other). Demo excerpt
  filled; the BLS converter derives it from the BLS code.
- **Nutri-Score 2023, general foods**: points per 100 g of the summed raw weight for energy
  (kJ), sugars, saturates, salt (negative) and protein, fibre, fruit/vegetables/legumes share
  (positive); protein not counted from 11 negative points unless the dish is mostly cheese;
  red-meat dishes cap protein at 2; letters A ≤ 0, B 1–2, C 3–10, D 11–18, E ≥ 19.
- **Plate**: a part counts from 10 % of the counted weight (vegetables/fruit; meat, fish, egg,
  tofu, legumes, dairy, cheese; starch).
- **Two variants**: original and default substitution (candidate picked for
  `IntoleranceSettings.Default` per flag; a swap without table values leaves that line out of
  the variant). Stored as `nutrition_json.scores = {original, default, picks}`; none as soon as
  one line that is not negligible was not counted (review round 1: a skipped line, often a
  vegetable in pieces, would silently drop out of the plate and the Nutri-Score; values on the
  recipe page may still show as a rough estimate from 80 %, scores need every line).
- **Runtime**: list rows carry `RecipeScore` for the party: the default variant when the
  party picks the same candidates per flag, otherwise the original, marked "*" with the hidden
  text "ohne Ersatz berechnet" when the party substitutes differently.
- **Person page**: group "Nährwerte" with Nichts · Nutri-Score · Teller, shown only once some
  recipe has stored scores (or the person already chose one, to turn it off).

## Test strategy

Domain `NutritionScoresTests` (letter boundaries, worked points, protein cut-off and cheese,
red-meat cap, plate parts and garnish); Knowledge `NutritionScoringTests` (both variants, default
picks, no scores with a skipped line, groups from the table, unknown group fails); Ingest.Cli JSON shape;
Data `RecipeScoresTests` (parse, broken input, variant pick); E2E `nutrition-score.spec.ts`
(phone: choose Nutri-Score, badge in the list, switch to plate, back to none); a11y spec.

## Risks

- Mapping coverage is still small; most real recipes show no badge until the BLS import grows
  it (intended failure mode: nothing instead of a guess).
- Raw weight per 100 g ignores cooking loss (ADR 0031 point 6).
- The 2023 thresholds were taken from the published update (sugars and salt scales from the
  2022 algorithm report; protein and fibre steps of 3.75 % of their reference values).

## Acceptance criteria

- Ingest with a food table stores scores for both variants where every line that is not negligible was counted.
- A person who picks Nutri-Score or plate sees the badge on list rows with stored scores;
  "Nichts" shows none; the verdict never changes.

## Out of scope

The score line on the recipe page (lands with or after 12d's nutrition summary), the list
filter, beverages and the fats category of the Nutri-Score.
