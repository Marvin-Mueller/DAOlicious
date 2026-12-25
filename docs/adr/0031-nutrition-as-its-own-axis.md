# 0031. Nutrition as its own axis: per-line values at ingest, sums at runtime

- Status: accepted
- Date: 2026-12-08

## Context

The maintainer wants nutrition values per recipe and serving, a score (Nutri-Score or similar) and
tracking in the food diary (wishes 12b–12h, [nutrition plan](../knowledge-base/nutrition.md)). This
touches the recipe page, the list, the diary, the person settings and the data contract.
Three forces shape it:

- **Ingest is expensive, runtime is cheap** ([ADR 0001](0001-ingest-and-runtime.md)): mapping
  "200 g Kartoffeln" to a food in a composition table and to grams is a lookup with
  heuristics, exactly the kind of work that must not run per request.
- **The substitute changes the values**: the recipe page shows lactose-free cream instead of
  cream, and the shopping list buys it. Nutrition must follow the same substitute, or the
  page contradicts itself. Which substitute is shown depends on "Today for" (ADR 0007: the
  runtime picks the first candidate that suits everyone).
- **The traffic light stays first** (principle 1): nutrition is information next to the
  rating, never part of it.

## Decision

1. **Own axis.** Nutrition is a third, independent axis next to intrinsic load and
   structural role. It never changes a verdict, a flag or the default sort, and has its own
   version (`nutrition_version`) so a change to tables or grams does not touch
   `flags_version`.
2. **Per line, decided at ingest.** For every ingredient line the ingest stores the grams it
   counted and eight nutrient amounts for the recipe's own servings: energy (kcal; kJ is
   derived), fat, saturates, carbohydrate, sugars, fibre, protein, salt (the EU 1169/2011
   declaration plus fibre). A line that carries a flag also stores the index of that flag
   (`flag`) and one vector per substitute candidate, in the flag's candidate order
   (`swaps`), so the runtime finds the line of a chosen candidate without matching names
   (flags themselves carry no line index). Candidate values: a real substitute gets the
   same grams with the substitute's food; "check the label" keeps the original's values
   (same food, the product only differs in a trait); "leave out" or "use sparingly" counts
   as 0 g (counted, not skipped). Lines without grams or without a food are stored as
   "not counted" with their index (`skipped`).
3. **Own column, not `flags_json`.** A new column `nutrition_json` on `recipes` (all lines,
   not only flagged ones), contract change through the `change-schema` skill
   ([ADR 0026](0026-versioned-db-contract.md)) in stage 12c. Shape, version 1:
   `{"v":1,"coverage":0.9,"lines":[{"i":0,"g":800,"n":[...8]},
   {"i":1,"g":200,"n":[...8],"flag":0,"swaps":[[...8], ...]}],"skipped":[5],
   "negligible":[6],"scores":{...}}`.
   *Amended 2026-12-08 (stage 12c):* no `servings` inside the JSON; the runtime divides by
   the existing `servings` column, so the two can never disagree. `scores` arrives with 12e.
   A swap is `null` when the substitute's food is not in the table (not counted for that
   candidate). Without a food table at ingest the column stays NULL: production never
   stores values from the demo excerpt.
4. **Coverage is stored, not guessed, and counts lines.** Grams are unknown for exactly the
   lines that were not counted ("2 Zwiebeln" without a piece weight, "etwas Öl"), so a
   weight share would hide them. `coverage` = counted lines / all lines that are not
   negligible. Negligible (`negligible`) are only seasonings without an amount or "nach
   Geschmack", a pinch, and water; they are listed but never lower coverage. The runtime
   shows values with "≈" only when every non-negligible line is counted (coverage 1), a
   "rough estimate" naming the not-counted lines from 0.8, and no values below.
   *Amended 2026-12-25:* below 0.8, or without servings, the section stays and names what is
   missing; an absent section looked like a broken setting. Dried spices and leavening are
   always negligible. Portions behind an adjective
   ("4 dünne Scheiben Baguette") and halves are converted by their own unit, or the line is not
   counted; a state behind the food ("Kichererbsen, getrocknet") takes the entry of that state,
   or none; fat for deep-frying from 100 g on is not counted: a wrong value is worse than a
   missing one.
   A substitute counts with the amount the adapted recipe names (ADR 0034): in its own unit or
   times its ratio, never at the weight of the original.
5. **Runtime only sums and divides.** A pure function in `DAOlicious.Domain`
   (`NutritionSummary`) takes the stored lines, the candidate the evaluation already picked
   per flag for the chosen party (`RecipeEvaluation`, the same choice the ingredient list
   and the shopping list show) and divides by the recipe's servings. Values are **per
   person** (one serving): the number of people and guests never scales them; "Today
   for" changes them only through the substitute it picks.
6. **Scores at ingest, for two variants.** The 2023 Nutri-Score method (solid foods) and
   the "optimal plate" check are computed at ingest for the original and for the default
   substitution: exactly the candidates the evaluation picks for
   `IntoleranceSettings.Default` (as the `verdict` column holds that verdict), which is
   often only some of the flags. "Per 100 g" uses the summed raw weight of the counted
   lines (no cooking loss; published tables for cooked dishes are not per recipe). The
   runtime shows the substituted score when the party's chosen candidates equal the
   default ones, otherwise the original's score marked "ohne Ersatz berechnet"; it never
   computes a score.
7. **Knowledge, not code.** The food composition source is the BLS 4.0 (CC BY 4.0, credited);
   the raw table lives in the private data repo next to the SIGHI cache, the repo carries a
   demo excerpt (`data/nutrition-demo.json`) for CI and the demo DB, like the SIGHI excerpt
   ([ADR 0016](0016-public-code-private-data.md)). The mapping "ingredient → food code" and
   the densities and piece weights for spoons, cups and pieces are knowledge base files
   (`maintain-knowledge-base` skill), matched with the same word-part rules as the traits
   (`TraitMatcher`, [ADR 0007](0007-diets-and-allergens.md)). The calculation runs in the C#
   ingest (`DAOlicious.Ingest.Cli` with `DAOlicious.Knowledge`); Python only hands over
   amount and unit, which it already parses. An LLM may only suggest a mapping at ingest,
   stored as uncertain; never at runtime.
   *Amended 2026-12-25:* the mapping names foods by their BLS 4.0 code and carries their food
   group, because the BLS table has none. The codes and groups are ours to publish here, the
   values stay in the private table.
8. **Diary keeps a snapshot.** A meal logged in the diary stores the values of the eaten
   portion at that moment on the `DiaryEntry` ([ADR 0025](0025-food-diary.md)), so day totals
   and the doctor report do not change when a recipe is re-rated, edited or deleted.
9. **Per-person choices live with the person.** `PersonProfile` gets one setting for the
   list score (none, Nutri-Score, plate; default none) and, with diary tracking (12f), an
   optional daily energy target. Neither is an intolerance trait, so neither goes into
   `IntoleranceSettings`.
   *Amended 2026-12-24:* this choice is about the list. The recipe page shows the stored
   Nutri-Score letter in its meta row to everyone while the nutrition area is on: always the
   party's score (point 6), also beside the text as written, like the nutrition label.

## Consequences

- New recipes get values with the next ingest; existing ones through the re-rating at
  startup ([ADR 0019](0019-re-rating-after-updates.md)) once `nutrition_version` is part of
  `rules_stamp`.
- Every gap in the mapping is visible ("not counted"), never an invented value; the knowledge
  base needs a golden set of real ingredient lines with expected grams, like the traits
  (`tests/DAOlicious.Knowledge.Tests/Golden/nutrition-golden.txt`, known gaps pinned there).
- The score shown for a party that picks a different substitute than the default is the
  original's score with the note "ohne Ersatz berechnet"; the values on the recipe page
  are exact for the chosen substitute. Revisit (more stored variants) if that is common.
- `docs/architecture.md` (data contract, "where a new feature goes") and `data-contract.md`
  change in stage 12c, together with the column.
- An architecture test that `NutriScore` is not called from `DAOlicious.Web` is wanted; the
  automation cannot change `tests/DAOlicious.Architecture.Tests`, so it is listed as a known
  limit in the stage that adds the class.

## Rejected alternatives

- **Values per ingredient in the knowledge base, summed with a lookup at runtime**: a
  knowledge base lookup per request breaks ADR 0001 and makes the runtime depend on files
  that only the ingest should read.
- **Nutrition inside `flags_json`**: flags exist only for tricky lines; nutrition needs every
  line, and its own version keeps the two contracts apart.
- **Score at runtime from the summed values**: "no scoring at runtime" (CLAUDE.md); two
  stored variants cover the common case.
- **LLM estimate per recipe**: not deterministic, not traceable to a source, costs per
  recipe; at most a mapping suggestion at ingest.
- **Values per "Today for" party (scaled by headcount)**: people compare per serving; the
  shopping amounts already carry the party size.
- **Open Food Facts as the main source**: product data under ODbL share-alike, for packaged
  goods, not for "200 g Kartoffeln".
- **A "Nutrition" tab or page**: principle 3; nutrition lives where the decision happens
  (recipe page, list, diary, person).
