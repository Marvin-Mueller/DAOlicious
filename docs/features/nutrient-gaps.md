# Nutrient gaps: compare the person with their own weeks before the phase

> How the feature works and why. Formerly ADR 0063 (2026-12-08), then the plan
> `docs/plans/nutrient-gaps.md`; kept as a feature description since the feature is live
> (fibre, calcium and the low FODMAP start line, wish 44b). Mock-up:
> `docs/design/mockups/nutrient-gaps.js`.

## Context
Wish 44 ([big-directions.md](../plans/big-directions.md#44-nutrient-gaps-during-elimination)):
during an elimination phase a removed food group can leave a gap (dairy: calcium; wheat,
rye and legumes: fibre). The diary shows a calm hint with household recipes that
cover it and suit the person.

What exists today:
- **Elimination phases** (ADR 0025 stage 4, wish 8b): histamine and low FODMAP, three
  phases (avoid, test, long term), shown in the phase card on `/tagebuch`
  (`DiaryPhaseCard`, `DiaryPhases.Current`). Low FODMAP avoids fructans and GOS (wheat,
  rye, onion, legumes) and switches lactose on.
- **Nutrition** (ADR 0031): eight values per line at ingest (energy, fat, saturates,
  carbohydrate, sugars, fibre, protein, salt), summed at runtime for the party's chosen
  substitute. A logged meal from the collection keeps a snapshot (`MealNutrition`); meals
  typed as free text carry no values. Calcium is not stored anywhere.
- **Reference intake** (`ReferenceIntake.Adult`): the EU 1169/2011 annex XIII part B values
  for the declaration; no minerals, no fibre reference.


## Design
1. **Two nutrients: fibre and calcium.** They are the gaps the wish names, both follow
   directly from what the two diets in the app remove (low FODMAP: wheat, rye, legumes,
   lactose; histamine: aged cheese), and the BLS 4.0 has both. Iron, iodine, vitamin D and
   B12 are left out: they depend more on food the app never sees (supplements, iodised
   salt, sunlight, meat outside recipes). A third nutrient later is one table row and one
   stored value, not a new design.
2. **Calcium becomes the ninth stored value.** `nutrition_json` goes to version 2: every
   vector gets calcium in mg as its ninth number (BLS calcium column, the same food match
   as the other eight). Version 1 rows and older diary snapshots read calcium as unknown
   (`null`), never as 0, so a meal without it does not drag the average down. Contract
   change through the `change-schema` skill (ADR 0026), `nutrition_version` bumped so the
   re-rating at startup (ADR 0019) fills existing recipes. The recipe page and the diary
   day totals do not show calcium in this stage (one new value would change the table for
   everyone; an idea for later).
3. **A gap compares the person with their own weeks before the phase, not with a daily
   target.** Most people log dinners from the collection and type breakfast or snacks as
   text, so a daily sum against 800 mg would call almost everyone "low". Instead,
   `NutrientGaps.For` (pure, `DAOlicious.Domain`) takes the person's entries and the
   current phase and compares the **average per counted meal**:
   - *before*: meals with values in the 28 days before the phase started (at least 6);
   - *last week*: meals with values in the last completed Monday-to-Sunday week inside the
     phase (at least 4), so the hint is the same all week and does not flicker daily;
   - a gap when *last week* is below 75 % of *before* (fibre in g, calcium in mg, meals
     whose snapshot lacks the value are not counted for it).
   Without enough meals on either side there is no hint, and no guess.
4. **The phase card holds it, as one quiet block.** On `/tagebuch` the running phase card
   (`DiaryPhaseCard`) gets a small block below the phase text (`DiaryNutrientGap`), only
   when decision 3 finds a gap. No banner, no notice colour, no new tab, page, setting or
   push. It goes away by itself once a week is back above 75 %, and it ends with the phase.
5. **Recipes that cover it come from the household and suit the person.** Up to three
   recipes from the collection, ranked by the amount per serving of that nutrient, for the
   person alone with their current settings (during low FODMAP those avoid the groups):
   verdict Green first, then Yellow with the person's substitute, then "Ungeprüft" (ADR 0074,
   the only one of them that carries its verdict badge in the list) (the same
   `NutritionSummary.For` with the candidate the evaluation picks); Red never; certainty
   at least "rough estimate"; at least 15 % of the reference per serving (calcium 120 mg of
   the EU nutrient reference value of 800 mg, 1169/2011 annex XIII part A; fibre 3.75 g of
   the EFSA adequate intake of 25 g a day, EFSA Journal 2010;8(3):1462). Ties by title, so
   the same week shows the same three. Fewer than one: the block says so and links nothing.
   Runtime only reads stored values and sums lines, as ADR 0031 point 5 already does.
6. **Words without a medical claim.** The block says what was counted and compares
   numbers: "Deine Mahlzeiten mit Nährwerten hatten im Schnitt 4 g pro Mahlzeit, vor dem
   Start 7 g." under the heading "Ballaststoffe letzte Woche". Never
   "Mangel", "zu wenig", "gesund" or a red tone. Every block ends with one line: only meals
   with values count, and gaps belong with the dietitian or doctor who accompanies the
   phase. The glossary words stay ("Mahlzeit", "Nährwerte", "Phase").
7. **One sourced reminder at the start of low FODMAP.** In the low FODMAP avoidance phase
   the card shows one line before any counting is possible (`Diary.Fodmap.Watch`): fibre
   and calcium are worth watching, because wheat, rye, legumes and milk products with
   lactose are left out; lactose-free ones still count. The wording follows the Monash
   University FODMAP guidance on fibre and calcium (source `MON-N` in
   [sources.md](../knowledge-base/sources.md)): many restricted high FODMAP foods are high in
   fibre, and people cut dairy to lower lactose. The primary study named in the design
   (Staudacher et al., J Nutr 2012) was not used: its abstract does not state the calcium
   or fibre finding. Histamine gets no such line unless a source is found.

## Consequences
- A household that logs few recipe meals never sees a hint: honest, and the help answer
  says why.
- The ingest needs calcium per food from the BLS (the demo excerpt `data/nutrition-demo.json`
  gains it too); recipes ingested before 44b get it through the re-rating.
- The doctor report ([features/doctor-report.md](doctor-report.md)) and the month card ([features/monthly-review.md](monthly-review.md)) do not show gaps in this
  stage; both read the same pure function if that is wanted later.
- An architecture test that `NutrientGaps` stays free of I/O is wanted; the automation
  cannot change `tests/DAOlicious.Architecture.Tests`, so it is a known limit.

## Rejected alternatives
- **Daily totals against the reference intake:** wrong for anyone who logs only some
  meals, which is nearly everyone; it would cry "low" all the time.
- **A fixed gap per diet, without counting:** says "calcium" to someone who drinks
  lactose-free milk every day; the counting sees the substitute (ADR 0031 point 2).
- **A nutrition page or a weekly push:** principle 3 and the reminders design (ADR 0049)
  keep it in the diary, where the phase is.
- **Iron, iodine, vitamin D, B12 now:** mostly from sources the app cannot see; a hint on
  them would be a guess.
- **An LLM that writes the hint:** runtime stays without network and LLM (ADR 0001).

## Ideas for later
- **Calcium on the recipe page:** once stored, one more row in the nutrition table for
  people who want it (a person setting).
- **Gaps for people avoiding milk for good:** the same comparison for a person whose milk
  allergy or vegan diet started on a known date.
- **Gap line in the doctor report:** the report ([doctor-report.md](doctor-report.md)) could
  list the counted averages.
