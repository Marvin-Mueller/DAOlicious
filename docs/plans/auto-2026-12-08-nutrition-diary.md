# Plan: track nutrition in the diary (wish 12f)

- Status: built (automatic, developer agent), 2026-12-08
- Origin: Marvin's wish 12f in `docs/automation/ideas.md`; nutrition plan `docs/plans/nutrition.md`,
  design `docs/plans/auto-2026-12-08-nutrition-design.md` (mock-up `tagebuch-tag`), ADR 0031 point 8
- Stacked on #233 (nutrition per serving on the recipe page), which is stacked on #227 (values at import)

## Problem and benefit

People who track what they eat for their intolerance also want to see how much they eat,
without a second app or a second log. The diary already holds every meal; the values per
serving exist since 12d. 12f connects the two: a logged meal keeps the values of the eaten
serving, the day shows its total, the doctor report the average day and the weeks.

## Alternatives considered

- **Compute totals from the recipes when the page is shown**: values would change after a
  re-rating, an edit or a deleted recipe, and the report for a doctor must stay as it was
  logged. ADR 0031 point 8 decides the snapshot.
- **A separate nutrition log or page**: rejected in the design stage (no second log, no new
  navigation entry).
- **Scale by the number of people in "Today for"**: a diary entry belongs to one person; one
  serving is the eaten portion.

## Fit

1. **Flow and navigation**: no new page, sheet or control. The values appear where the diary
   already shows the day and the meal: the total in the day title (like the week plan's
   day extras), the energy at the end of each meal row, the details in the doctor report.
2. **Concepts**: reuses the meal entry (ADR 0025), the per-serving sum of 12d
   (`RecipeEvaluation.NutritionPerServing`, the same substitutes the recipe page shows for the
   person alone, the household's servings correction first) and the reference intake
   (`ReferenceIntake.Adult`). No new store, no new setting.
3. **Design system**: the eight-value table moves out of `RecipeNutrition` into
   `NutritionTable` so the recipe page and the report share it; the day total is a trailing
   value in `.plan-day__title` as the design stage drew it; neutral `--color-text-2`, no
   traffic light colour.
4. **Code architecture**: pure sums in Domain (`DiaryNutrition`), the snapshot is taken in the
   diary endpoint at logging time (runtime only sums stored values, ADR 0001), the report
   section is its own component (hotspot rule, ADR 0023).

## Design

- Domain: `MealNutrition(Nutrients Values, bool Rough)` as an optional field on `DiaryEntry`;
  `DiaryNutrition.Snapshot`, `Total`, `DailyAverage` (over days with counted meals), `Weeks`
  (Monday first), `MondayOf`.
- Web: `DiaryEndpoints.NutritionOf` (recipe meals only; free text and planned fallbacks carry
  none), `DiaryStore` keeps the field on meals only, `DiaryPage` day total
  "{eaten} von 2000 kcal" and the meal's energy, `DiaryNutritionReport` in the report,
  energy per meal in the entry table, `wwwroot/css/diary-nutrition.css`.
- Data: `food-diary.json` entries gain an optional `nutrition` object; older entries have none
  and are counted as meals without values. Export and restore carry it as part of the entry.

## Test strategy

Domain unit tests for snapshot, totals, local day, weekly sums; a Web test that logs a recipe
and a free-text meal, checks the stored snapshot, the day total, the meal energy and the
report's average, the uncounted note and the per-meal energy. No new interactive control,
so no new Playwright interaction test; the existing diary and a11y specs cover the page.

## Risks

- The base PRs (#227, #233) may still change the summary's shape; this PR then follows them.
- The day total counts only meals with values; meals without values are visible as rows
  without energy, and the report says how many were not counted.

## Acceptance criteria

- Logging a recipe stores the values of one serving for that person; free text stores none.
- The diary day title shows "{sum} von 2000 kcal" when at least one meal has values.
- The report shows the average day (eight values, share of the reference intake), the sum
  per week and how many meals were not counted.

## Out of scope

- An own daily energy target per person (ADR 0031 point 9 allows it; the reference intake
  is used until then, see "Ideas for later" in the PR).
- Choosing a different eaten portion than one serving.
- CSV export (12g) and Apple Health (12h).
