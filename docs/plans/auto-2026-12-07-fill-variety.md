# Varied week ("Fill the week" avoids repeats)

Status: implemented · 2026-12-07 · origin: automatic (backlog `fill-variety`, idea from #48)

## Problem and benefit

"Fill the week" (`/woche`, #48) picks green dinners by category and a stable per-week
shuffle. It already avoids the same *recipe* twice, but two different chicken dishes can
land on Monday and Tuesday. A planner that repeats the main ingredient feels careless and
makes people edit the plan by hand.

## Alternatives considered

- **Food traits (meat, fish, egg …) as the "main ingredient"**: too coarse. Two meat
  dishes in a row are fine (beef and chicken), and traits know no difference between
  chicken and pork.
- **Department `meat-fish` only**: misses repeated pasta, potato or egg dishes.
- **A new "main ingredient" field from the ingest**: not needed. The ingest already stores a
  structural role per ingredient line (`ingredients_json[].role`); the lines with role
  `Defining` are exactly what the dish is made of. No new column, no re-import.

## Design

- `RecipeListItem.MainIngredients` (Data): canonical names of the `Defining` lines, read
  from `ingredients_json` with the list (`SqliteRecipeQuery.MainNames`). Empty for rows
  without roles. Same contract field the ingest writes since the beginning, so no schema
  change.
- `WeekFill.Suggest` (Web, pure): after ranking the candidates as before, the open evenings
  are filled in day order. For each evening it takes the best candidate whose main
  ingredients do not overlap with any meal planned or just suggested on the day before or
  after. If every remaining candidate overlaps, it takes the best one anyway: a repeat is
  better than an empty evening. Catch-all names of the knowledge base ("gemüse allgemein",
  "Pilze (allgemein)") are ignored, they say nothing about the dish. Comparison is
  case-insensitive.
- No UI change: the button, hint and result message stay the same.

## Architecture

Runtime only reads stored fields (role and canonical name from the ingest) and compares
strings: no knowledge base lookup, no scoring, no network (ADR 0001). Data reads, Web
decides; `WeekFill` stays a pure static function.

## Tests

- `WeekFillTests`: no main ingredient on two evenings in a row (three different weeks);
  meals planned the day before and after count; repeat instead of an empty evening;
  catch-all names ignored.
- `SqliteRecipeQueryTests`: list items carry the `Defining` canonical names.

## Risks

- Different canonical names for the same animal ("hähnchenschenkel" vs.
  "hähnchenbrust") still count as different. Acceptable for a first step (see "Ideas for
  later").
- Recipes whose role detection marked several lines as defining are stricter to place;
  the fallback keeps every evening filled.

## Acceptance criteria

- With enough green dinners, no two consecutive evenings filled by "Fill the week" share a
  main ingredient, including the meals already planned around them.
- The number of filled evenings does not drop compared with before.

## Out of scope

- Variety across lunch and dinner of the same day, weekly balance (fish once a week).
- Grouping canonical names into families (poultry, pork) in the knowledge base.
