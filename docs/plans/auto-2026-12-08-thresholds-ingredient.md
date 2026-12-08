# Small amounts per ingredient (wish 16c)

Status: built · Date: 2026-12-08 · Origin: automatic (developer agent)

Design basis: ADR 0035 (rules 2, 3, 5 to 7, addendum "stage 16c as built") and
`auto-2026-12-08-thresholds-design.md`. Stacked on stage 16b (`auto/thresholds-suggest`).

## Problem and benefit
SIGHI rates foods, not doses, so a person with a histamine or lactose intolerance cannot say
"a little parmesan is fine for me" today: "tolerates it anyway" lifts the whole load at any
amount, or nothing. The diary already knows how much of a food went well. It can offer
"count up to 15 g per serving as fine", and recipes with that little turn green, while the
gratin with 100 g still counts.

## Alternatives considered
- **A separate thresholds list** (ADR 0035, rejected): a third place for "does this person
  tolerate X".
- **Amount as an object in `Tolerated`** (ADR wording): needs a JSON converter for old files
  and touches every place that lists the words; a map next to the words has the same
  meaning (addendum).
- **Largest tolerated amount**: one big portion would set the limit; the median stays below
  half of the good experiences (ADR 0035).

## Fit
1. **Flow:** the offer is a row in the existing "Suggestion" block of the diary hints (16b),
   same buttons, same "Not now"; no new page, tab or setting.
2. **Concepts:** the answer is an amount on the existing "tolerates it anyway" word on the
   person page (`Tolerated` + `ToleratedUpTo`); the chip shows "Parmesan · bis 15 g" and
   removing the chip removes the amount. "Not now" reuses the 16b dismissal entries with a
   `food:` key. The "why?" on the recipe page reuses the own-experience row with the amount.
3. **Design system:** existing `diary-hint`, `diary-offer`, `chip-input` and `why` blocks; no
   new CSS.
4. **Architecture:** grams are computed at ingest (scorer, nutrition) and stored in
   `flags_json` (`flags_version` 6, automatic re-rating, ADR 0019); the runtime only compares
   them with the person's number (`IntoleranceSettings.Tolerates(name, grams)`). Counting is
   pure domain (`ThresholdSuggestions`), writing the settings too (`ToleratedAmounts`).

## Design
- Domain: `FlaggedIngredient.Grams`, `IntoleranceSettings.ToleratedUpTo`, `Tolerates(name,
  grams)`, `UpTo`, `UpToFor`; `VerdictRule` passes the flag's grams and lifts dose-sensitive
  traits of a tolerated line; `DiaryFood.Grams` (sum per food, unknown if any line is);
  `ThresholdSuggestions` ingredient offers (5 tolerated meals with a known amount in 90 days,
  none with complaints, median rounded down to 5 g, whole grams below 10 g); `ToleratedAmounts`.
- Ingest: `RecipeScorer` grams from mass and dose units, `IngestProcessor` prefers the
  nutrition grams; `FlagOutputDto.grams`; `CurrentFlagsVersion` 6.
- Data: `FlaggedIngredientDto.Grams`, read from `flags_json`; non-positive = unknown.
- Web: `/tagebuch/schwelle-zutat` (yes, undo, not now), offers and saved row in
  `DiaryThresholdOffers`, chip text and hidden `toleratedUpTo` fields on the person page,
  `ProfileEndpoints.ParseUpTo`, "why?" text, doctor report, help answer.

## Test strategy
Domain (`ToleratedAmountsTests`, `ThresholdFoodOffersTests`), ingest
(`GramsPerServingTests`), data (`SqliteRecipeQueryGramsTests`), web (`OwnToleranceAmountTests`,
`DiaryThresholdFoodTests`), phone E2E in `diary.spec.ts` (offer, yes, undo, yes, chip on the
person page).

## Risks
- Grams per serving are for the recipe's own servings; a person eating a double portion eats
  more than the stored grams. Same simplification as the dose classes of ADR 0028.
- Lines without a convertible unit ("1 Becher") stay unknown and keep counting: safe side.

## Acceptance criteria
- An offer appears after five tolerated meals with a known amount; one meal with complaints
  blocks it; allergens and diets never get one.
- "Yes" stores the word with the amount, the recipe with less turns green with "bis X g" in
  the "why?", more or unknown amounts still count; "Undo" and the chip remove it.

## Out of scope
Editing the amount in place on the person page; amounts for words typed by hand; scaling
the stored grams to the eaten portion.
