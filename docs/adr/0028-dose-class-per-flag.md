# 0028. Amount class per flag for dose-sensitive traits

- Status: accepted
- Date: 2026-12-08

## Context
Fructose and sorbitol (#28) are flagged for every clearly high source, whatever the amount.
For fructose malabsorption the amount decides: a teaspoon of honey in a dressing for four is
well below the published low-FODMAP cut-off per serving, half a kilo of apples is not. The maintainer's
wish 7b asks for a per-person switch "small amounts are fine". The runtime must stay free of
lookups and arithmetic over the knowledge base (ADR 0001): it only compares stored flags with
the profile.

## Decision
1. **Ingest decides the class.** For every flagged line and every trait with a published
   threshold per serving (`TraitDoseRule.Dosable`: fructose, sorbitol), the scorer stores an
   amount class `small`, `large` or `unknown` in the flag (`flags_json` key `doses`,
   `{"Fructose": "small"}`; left out when the line has no such trait). `flags_version` 5.
2. **Pure rule in the domain** (`TraitDoseRule.Classify`): grams of the food per serving
   (amount × grams per unit ÷ servings) × content per 100 g ÷ 100, compared with the
   threshold; below it is `small`, at or above it `large`. The cut-off is per serving of the
   **dish**, so `TraitDoseRule.ClassifyRecipe` then sums the `small` lines of each trait:
   when together they reach the threshold (two "1 TL Honig" for glaze and dressing), all of
   them become `large`. `unknown` lines stay `unknown`.
3. **Nothing turns small by guessing.** No amount, no servings, a unit without a known weight
   ("Prise", "Dose"), an amount the line leaves open ("1-2 Prisen", "1 große Prise", a second
   amount, a weight in brackets above the usual one; `WrittenAmount`), or no content value for that food and trait: `unknown`, which
   always counts. `g` and `kg` work for every food; spoons and pieces only with a weight per food.
4. **Data in the knowledge base**: `src/DAOlicious.Knowledge/data/trait-doses.json`,
   thresholds and content values only from published sources (`docs/knowledge-base/sources.md`,
   [VA], [FDC]), keys matched against the whole folded canonical name, so "Apfelsaft" never
   takes the apple's values.
5. **Per person**: `IntoleranceSettings.SmallAmountsFine` (traits). `VerdictRule.LoadFor`
   drops a trait from a flag's load only when the line is `small` and the person ticked the
   switch; histamine, lactose and every other trait of the line still count. In a group the
   line counts as soon as one person has no switch. A lifted line stays a reason under
   "Why?" (`IsLiftedBySmallAmount`), never silently dropped.
6. **Servings reach the scorer**: the ingest passes `servings` to the C# scorer on import,
   draft import and re-rating (the column exists since #33).

## Consequences
- Existing rows read as older ratings until the automatic re-rating (ADR 0019) writes
  version 5; until then, and for every row without `doses`, everything counts as before.
- Starter data is small on purpose (honey, apple, pear for fructose); more foods need a
  citable content value each. FODMAP thresholds (wish 8c) reuse the same mechanism:
  since 2026-12-08 fructans are dosable too (0.15 g, half the oligosaccharide cut-off,
  because GOS may come on top), with garlic and wheat flour as the first foods.
- "Small amounts are fine" is guidance, not a promise: the hint asks the person to test
  their own threshold.

## Alternatives
- **Amount class per flag, not per trait**: one class cannot be right for a line that is
  low in one sugar and high in the other.
- **Thresholds in grams of the food per serving**: would need a value per food anyway and
  hides the published cut-off; per-food values from the Monash app are licensed.
- **Computing at runtime**: would move knowledge-base data and unit conversion into the
  runtime path (ADR 0001).
