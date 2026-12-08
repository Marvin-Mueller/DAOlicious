# Nutrition: design and architecture

Status: done (design only, no code) · Date: 2026-12-08 · Origin: automatic, Marvin's wish 12b
(`docs/automation/ideas.md`), shared scope in [nutrition.md](nutrition.md)

## Problem and benefit

Marvin wants nutrition values per recipe and serving, a score and tracking in the diary
(wishes 12c–12h). They touch the recipe page, the list, the diary, the person settings and the
data contract. If each stage decided its own place, nutrition would arrive as blocks glued
onto five pages. This stage fixes the places, the building blocks and the architecture
first, so 12c–12h only fill them in.

Result: [ADR 0031](../adr/0031-nutrition-as-its-own-axis.md) (architecture), this plan
(places, building blocks, texts, stage order) and phone mock-ups light and dark (in the
project thread, not in the repo: no images in the repo).

## Alternatives considered

- **A nutrition page or tab** ("Nährwerte" in the navigation): rejected, principle 3; nothing
  is decided on a page of numbers, the decision happens on the recipe and in the diary.
- **A card under the traffic light panel**: competes with the rating, which stays first
  (principle 1); and nutrition belongs to amounts and servings, which live in the
  ingredients.
- **Score as a coloured letter (Nutri-Score colours)**: green/red would read as "passt / passt
  nicht" next to the traffic light; and the logo is a registered label. Neutral badge
  instead.
- **Per-recipe totals instead of per person**: people compare servings; "Für 4 Personen"
  is already on the shopping side.

## Fit (developer.md 4b)

1. **Flow and navigation.** No new page, tab, header button or settings section beyond one
   small group on the person page. Nutrition lives in four existing places:
   - **Recipe page, ingredients section** (`RecipeIngredients`): one collapsed row
     "Nährwerte pro Person" at the end of the ingredient list, short value in the row
     ("≈ 610 kcal · 19 g Eiweiß"). It sits next to "Für 1 Person / Rezept: 4 Portionen",
     because amounts and servings are what the values come from. Opened: a table of the
     eight values with "vom Tag" (share of the reference intake), the score line if the
     person chose one, and one note: which substitute was counted, "estimated from public
     tables", what was not counted. Collapsed by default: anyone who does not care sees one
     quiet line.
   - **Recipe list row** (`RecipeRow`, meta line): a neutral score badge ("Nutri B" with
     the accessible name "Nutri-Score-Methode: B", or the plate), only if a person in "Today for" chose a score. Default: nothing.
   - **Diary** (`/tagebuch`, its own tab from 12a): the day heading carries the day total
     ("1 840 von 2 000 kcal"), each meal row its own energy; the full eight values sit in
     the doctor report (12f). No second log.
   - **Person page**: one group "Nährwerte" after "Isst": a segmented control "In der
     Liste zeigen: Nichts · Nutri-Score · Teller"; with 12f an optional daily energy
     target below it (dependent option, only visible once tracking exists). Not a trait,
     so it stays outside the intolerance picker the fit stage `intolerance-settings-fit`
     designs.
2. **Concepts.** Reuses "pro Person" and the servings of the portions feature
   (`PortionsEditor`, servings column), the substitute choice of the evaluation (the same one the ingredient list
   and shopping list show), the diary entries (ADR 0025) instead of a second log, and the
   person settings instead of a nutrition profile. New terms go into the glossary first
   (done in this PR): Nährwerte, vom Tag, Nutri-Score-Methode, Teller.
3. **Design system.** Existing: `details` disclosure (like "Weitere" and the FAQ), `.list`
   rows, `.segmented--radio`, `.plan-day__title` with a trailing value (as on the week
   plan). New, to add to `/design` and `docs/design/README.md` in the stage that first
   ships them:
   - `<RecipeNutrition>` / `details.nutri`: disclosure row with label left, short value
     right (`--color-text-2`, tabular numbers), table with hairlines, sub-rows ("davon …")
     indented in `--color-text-2`, the "vom Tag" column without colour.
   - `.score-badge`: outlined pill, `--color-line-strong` border, text `--color-text-2`,
     the letter in `--color-text`; never a traffic light colour, never a filled colour.
     Same badge on the recipe page and in the list.
   - Day total in `.plan-day__title`: value right-aligned, regular weight, number in
     `--color-text`.
4. **Code architecture.** ADR 0031: own axis, per-line values and coverage at ingest in a
   new `nutrition_json` column, pure `NutritionSummary` in Domain, scores at ingest for two
   variants, snapshot on the diary entry, per-person choice on `PersonProfile`. Nothing
   bends an existing layer; `Program.cs` gains no logic (a `Nutrition/` folder in the Web
   project only if a feature needs endpoints, which none of 12c–12h does except the CSV
   export in 12g).

Nothing existing moves or disappears.

## Design

Mock-ups (phone 390 px, light and dark, built on the real pages with demo data and the
real tokens):

| Mock-up | Shows |
|---|---|
| `rezept-zu` | recipe page, ingredients, nutrition row collapsed |
| `rezept-offen` | same, opened: eight values, "vom Tag", score line, note |
| `liste-score` | recipe list with the neutral score badge in the meta line |
| `person-naehrwerte` | person page, group "Nährwerte" after "Isst" |
| `tagebuch-tag` | diary days with day total in the heading and energy per meal |

Self-critique while drawing: the first table header had a hairline of its own and the
"vom Tag" label sat over the wrong column (fixed); the diary total first sat as an own line
under the heading and collided with its hairline, now it is part of the heading like the
week plan's day extras; the list badge wraps onto a second meta line on long rows, which
the meta line already does for flags, accepted. Saturates above 100 % "vom Tag" look
alarming: the column stays uncoloured on purpose, no red, no warning icon.

Texts (de; keys come with the stages):

| Where | Text |
|---|---|
| Row label | Nährwerte pro Person |
| Row value | ≈ {kcal} kcal · {protein} g Eiweiß |
| Column | vom Tag |
| Rows | Energie, Fett, davon gesättigte, Kohlenhydrate, davon Zucker, Ballaststoffe, Eiweiß, Salz |
| Score line | Nutri-Score-Methode / Teller; when the party's substitute differs from the default: „ohne Ersatz berechnet“ |
| Note | Mit {Ersatz} gerechnet. Geschätzt aus öffentlichen Tabellen; nicht gezählt: {Zutaten}. |
| Not every line counted (from 80 %) | Grobe Schätzung, nicht gezählt: {Zutaten}. |
| Person group | Nährwerte · "Beim Rezept stehen sie immer. In der Liste zeigen:" · Nichts / Nutri-Score / Teller |
| Diary heading | {eaten} von {target} kcal (without a target: {eaten} kcal) |

## Architecture

See [ADR 0031](../adr/0031-nutrition-as-its-own-axis.md). Per stage:

| Stage | Project | Ingest or runtime |
|---|---|---|
| 12c values at import | Knowledge (foods excerpt, mapping, densities), Ingest.Cli (grams, vectors, coverage), Python (hand-over of amount and unit, `write_db` column), Data (read `nutrition_json`) | ingest; runtime only reads |
| 12d recipe page | Domain `NutritionSummary`, Web `RecipeNutrition` | runtime sums |
| 12e scores | Domain `NutriScore2023`, `PlateCheck` (called by the ingest only), Web badge + person setting | ingest computes, runtime picks |
| 12f diary | Domain `DiaryEntry` snapshot, Web diary totals and report | snapshot when logging |
| 12g CSV export | Web endpoint in the diary feature folder | runtime |
| 12h Apple Health | Web button + help page | runtime |

## Test strategy (for the stages)

- Knowledge: golden set of real ingredient lines with expected food code and grams, as for
  the traits; every unmapped line is a test failure in the golden set, not a silent zero.
- Domain: `NutritionSummary` sums, swaps and divides (property tests: swap of an identical
  vector changes nothing, doubling servings halves values); Nutri-Score against the
  published worked examples of the 2023 method.
- Contract: `nutrition_json` in `data/recipes-db-contract.json`, both sides tested (ADR 0026).
- UI: Playwright on the phone profile opens the nutrition row and checks the table, the
  person setting changes the list badge, a11y scan light and dark.

## Risks

- Mapping quality decides everything; mitigated by coverage, "not counted" and the golden set.
- Grams from "1 Zwiebel" or "1 Becher" are estimates; the piece-weight table needs sources.
- Saturates and salt often exceed reference shares in home cooking; neutral presentation
  avoids a judging tone, no "healthy" wording anywhere.
- The parallel fit stage `intolerance-settings-fit` reorganises the person page; the
  "Nährwerte" group follows whatever order it sets (it is not part of the picker).

## Acceptance criteria (this stage)

- ADR 0031 accepted and listed; this plan names the place, building block and text of
  every nutrition surface; mock-ups light and dark for recipe page (closed and open), list,
  person page and diary; glossary has the new terms; no code changed.

## Out of scope

All code; the BLS import itself; Nutri-Score for drinks; nutrition filters or sorting
("under 600 kcal") — an idea for later, only after coverage is known.
