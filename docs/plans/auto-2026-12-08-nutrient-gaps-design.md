# Nutrient gaps during elimination (design, wish 44a)

Status: designed · 2026-12-08 · origin: automatic (developer agent, wish 44a)
Decision: [ADR 0063](../adr/0063-nutrient-gaps-compare-the-person-with-themselves.md).
Mock-up: [`docs/design/mockups/nutrient-gaps.js`](../design/mockups/nutrient-gaps.js). Builds:
44b `nutrient-gaps` ([ideas.md](../automation/ideas.md)).

## Problem and benefit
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

## Alternatives considered
- **Daily totals against the reference intake:** almost nobody logs every meal from the
  collection; free-text meals have no values, so daily sums would say "low" all the time.
- **A fixed "watch out for calcium" per diet, no counting:** wrong for the many who switch
  to lactose-free milk (same calcium, ADR 0031 counts the substitute); kept only as one
  sourced reminder line at the start of low FODMAP (ADR 0063 point 7).
- **More nutrients (iron, iodine, vitamin D, B12):** they come mostly from food and
  supplements the app never sees; a hint would be a guess.
- **A nutrition page, a weekly push, a notice banner:** principle 3; the phase card is where
  the phase is followed.
- **Comparing with other people or norms per age:** not what the wish asks, and kids
  (ADR 0045) would need different references; the person against themselves needs none.

## Fit (developer.md 4b)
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

## Design

### UI (`/tagebuch`, running phase card)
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
  weiter." Shown only if 44b confirms a source (ADR 0063 point 7).
- Numbers formatted with the culture of the UI language; texts in de, en, es, gsw-zh,
  gsw-be. A help answer in the diary questions: "Warum sehe ich keinen Hinweis zu
  Nährstoffen?" (only meals with values count, at least six before the phase and four last
  week). Changelog fragment `kind: new` with `spot: /tagebuch diary-phase`.

### Logic (`NutrientGaps`, pure)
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

### Recipes (`NutrientGapRecipes`)
- Candidates: household recipes evaluated for the person alone (`?profile=<id>` path, the
  same evaluation the recipe list uses); Green first, then Yellow; Red and deleted never.
- Value: `NutritionSummary.For` with the candidate the evaluation picked, certainty at least
  `Rough`; keep those with at least 15 % of the reference per serving (calcium ≥ 120 mg,
  fibre ≥ 3.75 g; constants next to `ReferenceIntake` with their sources); order by
  verdict, then amount descending, then title; take three.

### Data (44b, through `change-schema`)
- `Nutrients` gets `Calcium` (mg, nullable on read): `nutrition_json` v2 with nine values
  per vector; v1 rows and older diary snapshots read calcium as `null`.
- Ingest: calcium per food from the BLS 4.0 column (44b names the exact column code), the
  demo excerpt `data/nutrition-demo.json` with calcium for its foods, `nutrition_version`
  up so the re-rating fills stored recipes; `docs/data-contract.md` and
  `docs/architecture.md` updated in the same PR.

## Architecture
- Runtime: read-only, deterministic, pure counting over stored snapshots and stored
  per-line values (ADR 0001, ADR 0031 point 5). No LLM, no knowledge-base lookup.
- Ingest: one more value per food from the same table and match; no new source.
- Stores: none new. Diary snapshots written after 44b carry calcium; older ones stay as
  they are (no migration of the diary, ADR 0031 point 8).
- The reference constants and their sources live in `DAOlicious.Domain` next to
  `ReferenceIntake`, the sources also in `docs/knowledge-base/sources.md`.

## Test strategy (44b)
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

## Risks
- **Few logged meals:** no hint for most people at first. Accepted: silence is better than
  a false alarm; the help answer explains it.
- **Portions:** a snapshot is one serving; a person who eats half a portion looks lower.
  The comparison is with themselves, so a steady habit cancels out.
- **Source for the start line:** if the reminder cannot be sourced, it is dropped (point 7).
- **Calcium coverage:** foods without a calcium value in the table make that recipe
  "not counted" for calcium only; the certainty rule of ADR 0031 applies per nutrient.

## Acceptance criteria
- With a running phase, at least six meals with values in the 28 days before its start and
  at least four last week, and last week's average fibre or calcium below 75 % of before,
  the phase card shows the block with up to three suitable recipes; otherwise nothing.
- The recipes are Green or Yellow for the person, never Red, each with its amount per
  serving, and the same all week.
- No verdict, list order, recipe page or diary total changes because of this.

## Out of scope
- Showing calcium on the recipe page or in the diary totals.
- Gap hints outside a phase, for diets (vegan) or allergies (milk) set in the person's
  settings.
- Doctor report and month card.

## Ideas for later
- **Calcium on the recipe page:** once stored, one more row in the nutrition table for
  people who want it (a person setting).
- **Gaps for people avoiding milk for good:** the same comparison for a person whose milk
  allergy or vegan diet started on a known date.
- **Gap line in the doctor report:** the report (ADR 0051) could list the counted averages.
