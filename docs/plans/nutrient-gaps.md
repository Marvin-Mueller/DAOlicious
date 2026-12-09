# Nutrient gaps: compare the person with their own weeks before the phase

> Feature design, formerly ADR 0063 (2026-12-08). Open stages are in [`ideas.md`](../automation/ideas.md); once the feature is live, this plan is deleted and what lasts moves to `docs/features/`.

## Stages
| Stage | What | State |
|---|---|---|
| 44a | Design (this plan, mock-up) | done (#356) |
| 44b stage 1 | Fibre: `NutrientGaps` and `GapRecipes` (Domain), `NutrientGapRecipes` and the `DiaryNutrientGap` block in the phase card, help answer | built (`auto/nutrient-gaps`) |
| 44b stage 2 | Calcium: `nutrition_json` v2 with calcium as the ninth value (point 2, `change-schema`), then `GapNutrient.Calcium` with its reference (120 mg) in the same block | built (`auto/nutrient-gaps-calcium`; BLS column `CA` added by the data repo's converter) |
| 44b stage 3 | The sourced reminder at the start of low FODMAP (point 7), only once the wording is checked against a source | in progress (`auto/nutrient-gaps-fodmap-start`) |

Stage 1 ships fibre alone because fibre is already stored per line (ADR 0031): it needs no
contract change and no schema version, and calcium adds one `GapNutrient` value and one
reference without changing the logic or the block.

## Context
Wish 44 ([big-directions.md](../plans/big-directions.md#44-nutrient-gaps-during-elimination)):
during an elimination phase a removed food group can leave a gap (dairy: calcium; wheat,
rye and legumes: fibre). The diary should show a calm hint with household recipes that
cover it and suit the person. Plan:
[nutrient-gaps.md](nutrient-gaps.md).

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

Open questions: which nutrients, what counts as a "gap" when most people log only some
meals, which reference, where the hint lives, how recipes are picked, and how to say it
without a medical claim.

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
   verdict Green first, then Yellow with the person's substitute (the same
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
   the card shows one line before any counting is possible: fibre and calcium are worth
   watching, because wheat, rye, legumes and milk products are left out. The 44b stage
   checks the wording against a published source (candidate: Staudacher et al., J Nutr
   2012, and Monash University guidance) and records it in
   `docs/knowledge-base/sources.md`; without a confirmed source the line is dropped and
   the counting stays. Histamine gets no such line unless a source is found.

## Consequences
- A household that logs few recipe meals never sees a hint: honest, and the help answer
  says why.
- The ingest needs calcium per food from the BLS (the demo excerpt `data/nutrition-demo.json`
  gains it too); recipes ingested before 44b get it through the re-rating.
- The doctor report ([features/doctor-report.md](../features/doctor-report.md)) and the month card ([features/monthly-review.md](../features/monthly-review.md)) do not show gaps in this
  stage; both read the same pure function if that is wanted later.
- An architecture test that `NutrientGaps` stays free of I/O is wanted; the automation
  cannot change `tests/DAOlicious.Architecture.Tests`, so 44b lists it as a known limit.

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

## Design stage plan

From the design stage (Nutrient gaps during elimination (design, wish 44a)).

Status: designed · 2026-12-08 · origin: automatic (developer agent, wish 44a)
Decision: [plans/nutrient-gaps.md](#design).
Mock-up: [`docs/design/mockups/nutrient-gaps.js`](../design/mockups/nutrient-gaps.js). Builds:
44b `nutrient-gaps` ([ideas.md](../automation/ideas.md)).

### Problem and benefit
An elimination phase is weeks of leaving out whole food groups. Low FODMAP drops wheat, rye,
onion, legumes and (lactose-containing) milk products; the histamine phase drops aged
cheese and more. Without noticing, a person can end up eating much less fibre or calcium
than before, and the advice to have the phase accompanied by a dietitian exists exactly for
that. The diary already knows the phase and, for meals from the collection, what they
contained. It can point out calmly when last week's meals carried clearly less of either
than the person's own meals before the phase, and name two or three recipes from the
household that suit the person and bring more of it.

Benefit: the phase stays safer without a new screen, the nutrition values (12c) get a use
beyond numbers, and the hint leads to cooking, not to worry.

### Alternatives considered
- **Daily totals against the reference intake:** almost nobody logs every meal from the
  collection; free-text meals have no values, so daily sums would say "low" all the time.
- **A fixed "watch out for calcium" per diet, no counting:** wrong for the many who switch
  to lactose-free milk (same calcium, ADR 0031 counts the substitute); kept only as one
  sourced reminder line at the start of low FODMAP ([plans/nutrient-gaps.md](#design) point 7).
- **More nutrients (iron, iodine, vitamin D, B12):** they come mostly from food and
  supplements the app never sees; a hint would be a guess.
- **A nutrition page, a weekly push, a notice banner:** principle 3; the phase card is where
  the phase is followed.
- **Comparing with other people or norms per age:** not what the wish asks, and kids
  ([plans/kids.md](kids.md)) would need different references; the person against themselves needs none.

### Fit (developer.md 4b)
- **Flow and navigation:** lives inside the running phase card on `/tagebuch`
  (`DiaryPhaseCard`), below the phase text and the day counter, above tests and actions.
  The diary is where the phase is started, followed and ended; the hint appears and goes
  with it. No new page, tab, header button, setting or notification.
- **Concepts:** reuses the phase (`DiaryPhases.Current`), the meal snapshots
  (`MealNutrition`, ADR 0031 point 8), the per-person evaluation and its substitute choice
  (`NutritionSummary.For`), the recipe list links, and the wording of the diary hints
  ("Mahlzeit", "Nährwerte", the dietitian sentence of `Diary.Phase.Intro`). New is only one
  stored value (calcium) and the word "Ballaststoffe"/"Calcium" the recipe page will use
  anyway once it shows them.
- **Design system:** the phase card's existing parts carry it: `diary-hints__title` (small
  heading), `diary-hints__list` with `diary-hint`, `diary-hint__name` and
  `diary-hint__count` (the same row as the test results right below), and `.hint` for the
  closing line. Recipe names are plain links like elsewhere in the diary. No notice colour,
  no icon in warning colours, no new token. If the build needs a wrapper class, it goes into
  `wwwroot/css/diary.css` as `.diary-gap` with spacing tokens only. The mock-up showed the
  recipe rows at text height: in a `.diary-gap` row the recipe link fills the row with a
  44 px tap height (the test rows below are not links and stay as they are).
- **Code architecture:** pure logic in `DAOlicious.Domain/NutrientGaps.cs` (no I/O, like
  `DiaryPhases` and `DiaryPatterns`); recipe ranking for the person in a small
  `Web/Diary/NutrientGapRecipes.cs` that reads stored nutrition through the existing recipe
  query interface (ADR 0004), so `DiaryPage` gets one line and the card one parameter. The
  calcium value is an ingest and contract change (ADR 0031 extended, `change-schema` skill).
  Nothing runs an LLM, a knowledge-base lookup or the network at runtime.

### Design

#### UI (`/tagebuch`, running phase card)
Mock-up states: `gap` (fibre gap with three recipes), `none-fit` (gap, no recipe passes the
threshold), `fodmap-start` (avoidance phase of low FODMAP, the sourced reminder line).

- `gap`:
  - small heading `Diary.Gap.Title`: "Ballaststoffe letzte Woche" / "Calcium letzte Woche";
  - one line `Diary.Gap.Compare.Fibre` / `.Calcium`: "Deine Mahlzeiten mit Nährwerten
    hatten im Schnitt {0} g pro Mahlzeit, vor dem Start {1} g." (calcium in mg);
  - `Diary.Gap.Recipes`: "Passt zu dir und bringt mehr davon:", then up to three rows
    `diary-hint`: recipe title as a link to the recipe page (`diary-hint__name`) and the
    amount per serving (`diary-hint__count`, "8 g pro Portion", "310 mg pro Portion");
  - closing `.hint` `Diary.Gap.Note`: "Gezählt sind nur Mahlzeiten mit Nährwerten.
    Besprich Lücken mit deiner Ärztin, deinem Arzt oder deiner Ernährungsberatung."
  - Both nutrients in a gap: two blocks, fibre first (the more common one in low FODMAP).
- `none-fit`: heading and comparison as above, then `Diary.Gap.NoRecipe`: "In deiner
  Sammlung passt gerade kein Rezept, das viel davon hat." plus the closing note.
- `fodmap-start`: in the low FODMAP avoidance phase, one `.hint` line under the weeks
  hint, `Diary.Fodmap.Watch`: "Achte in dieser Phase auf Ballaststoffe und Calcium: Weizen,
  Roggen, Hülsenfrüchte und Milchprodukte fallen weg. Laktosefreie Milchprodukte zählen
  weiter." Shown only if 44b confirms a source ([plans/nutrient-gaps.md](#design) point 7).
- Numbers formatted with the culture of the UI language; texts in de, en, es, gsw-zh,
  gsw-be. A help answer in the diary questions: "Warum sehe ich keinen Hinweis zu
  Nährstoffen?" (only meals with values count, at least six before the phase and four last
  week). Changelog fragment `kind: new` with `spot: /tagebuch diary-phase`.

#### Logic (`NutrientGaps`, pure)
- Input: the person's entries, today, the household zone (`Func<DateTimeOffset, DateOnly>`),
  the current phase.
- Phase start = `Since` of the first phase entry of the running diet (the avoidance start,
  not the start of testing), so testing and long term compare with the time before the
  whole diet.
- Before window: 28 days before the phase start; last week: the last completed Monday to
  Sunday inside the phase (the phase must have started on or before that Monday).
- Per nutrient: average over meals whose snapshot has that value (calcium `null` = not
  counted); minimum 6 meals before and 4 last week; gap when last week < 0.75 × before.
- Output: `NutrientGap(Nutrient, decimal Before, decimal LastWeek, int MealsBefore, int
  MealsLastWeek)` per nutrient with a gap, fibre before calcium.

#### Recipes (`NutrientGapRecipes`)
- Candidates: household recipes evaluated for the person alone (`?profile=<id>` path, the
  same evaluation the recipe list uses); Green first, then Yellow; Red and deleted never.
- Value: `NutritionSummary.For` with the candidate the evaluation picked, certainty at least
  `Rough`; keep those with at least 15 % of the reference per serving (calcium ≥ 120 mg,
  fibre ≥ 3.75 g; constants next to `ReferenceIntake` with their sources); order by
  verdict, then amount descending, then title; take three.

#### Data (44b, through `change-schema`)
- `Nutrients` gets `Calcium` (mg, nullable on read): `nutrition_json` v2 with nine values
  per vector; v1 rows and older diary snapshots read calcium as `null`.
- Ingest: calcium per food from the BLS 4.0 column (44b names the exact column code), the
  demo excerpt `data/nutrition-demo.json` with calcium for its foods, `nutrition_version`
  up so the re-rating fills stored recipes; `docs/data-contract.md` and
  `docs/architecture.md` updated in the same PR.

### Architecture
- Runtime: read-only, deterministic, pure counting over stored snapshots and stored
  per-line values (ADR 0001, ADR 0031 point 5). No LLM, no knowledge-base lookup.
- Ingest: one more value per food from the same table and match; no new source.
- Stores: none new. Diary snapshots written after 44b carry calcium; older ones stay as
  they are (no migration of the diary, ADR 0031 point 8).
- The reference constants and their sources live in `DAOlicious.Domain` next to
  `ReferenceIntake`, the sources also in `docs/knowledge-base/sources.md`.

### Test strategy (44b)
- Unit (`NutrientGapsTests`): no phase, no gap; fewer than 6 meals before or 4 last week, no
  gap; a drop to 70 % is a gap, 80 % is not; meals without calcium do not count for calcium
  but do for fibre; the week window is Monday to Sunday in the household zone and does not
  change during the current week; testing and long term compare with the time before
  avoidance; same input, same output.
- Unit (`NutrientGapRecipesTests`): Red never; Green before Yellow; the person's substitute
  values are used (lactose-free milk keeps the calcium); below the threshold excluded; ties
  by title; at most three.
- Ingest: calcium read from the demo table, v1 rows still readable, golden values for two
  demo recipes.
- E2E (`diary-gap.fresh.spec.ts`, phone, fresh household): seed meals with values before a
  phase and fewer last week, open `/tagebuch`, see the block with a recipe link, tap it and
  land on the recipe page; no console error. Accessibility gate covers `/tagebuch`.

### Risks
- **Few logged meals:** no hint for most people at first. Accepted: silence is better than
  a false alarm; the help answer explains it.
- **Portions:** a snapshot is one serving; a person who eats half a portion looks lower.
  The comparison is with themselves, so a steady habit cancels out.
- **Source for the start line:** if the reminder cannot be sourced, it is dropped (point 7).
- **Calcium coverage:** foods without a calcium value in the table make that recipe
  "not counted" for calcium only; the certainty rule of ADR 0031 applies per nutrient.

### Acceptance criteria
- With a running phase, at least six meals with values in the 28 days before its start and
  at least four last week, and last week's average fibre or calcium below 75 % of before,
  the phase card shows the block with up to three suitable recipes; otherwise nothing.
- The recipes are Green or Yellow for the person, never Red, each with its amount per
  serving, and the same all week.
- No verdict, list order, recipe page or diary total changes because of this.

### Out of scope
- Showing calcium on the recipe page or in the diary totals.
- Gap hints outside a phase, for diets (vegan) or allergies (milk) set in the person's
  settings.
- Doctor report and month card.

### Ideas for later
- **Calcium on the recipe page:** once stored, one more row in the nutrition table for
  people who want it (a person setting).
- **Gaps for people avoiding milk for good:** the same comparison for a person whose milk
  allergy or vegan diet started on a known date.
- **Gap line in the doctor report:** the report ([features/doctor-report.md](../features/doctor-report.md)) could list the counted averages.
