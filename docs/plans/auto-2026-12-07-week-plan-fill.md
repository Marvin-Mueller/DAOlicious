# Week plan: fill the week

Status: built · 2026-12-07 · origin: automatic (backlog entry `week-plan-fill`, idea from
the week plan PR, listed under "Later" in `docs/plans/week-plan.md`)

## Problem and benefit

Planning a week by hand means opening the list, picking a recipe and choosing a day seven
times. For people with intolerances the hard part is finding something that suits everyone
at the table. "Fill the week" does that in one tap: every free evening of the shown week gets
a green recipe for the party under "Today for". The household keeps control: each dish can
be removed with its x, days can still be planned by hand.

## Alternatives considered

- **Suggestions in a sheet to confirm one by one**: more taps, more UI; removing an unwanted
  dish already takes one tap. Rejected for stage 1.
- **Random choice**: not deterministic (CLAUDE.md: same input, same result). Instead a
  stable order per week (FNV-1a hash of week and recipe id): the same week gives the same
  suggestions, the next week different ones.
- **Yellow recipes too**: they need substitutes and thinking; a quick fill should only plan
  what fits as it is. Rejected.
- **All meals (breakfast, lunch)**: categories for breakfast are rare in imported recipes;
  dinner is the meal people plan. Out of scope.

## Design

- `Web/Planning/WeekFill.cs` (pure, static):
  - `OpenEvenings(plan, weekStart, today)`: days of the week that can be planned (today up to
    28 days ahead), are not full and have no dinner.
  - `Suggest(evaluated, extras, plan, weekStart, today)`: green recipes only; ranked main
    dish (`hauptgericht`) first, then untagged, then soup/salad; sides, desserts, sauces,
    baking, snacks, drinks, starters and breakfast never; the household's own categories win
    (`RecipeTags.Effective`); recipes planned this week or the week before are skipped; each
    recipe once; stable shuffle per week; zipped with the open evenings.
- `POST /woche/fuellen` (antiforgery like all forms): evaluates the list for the current
  "Today for" party (`IRecipeQuery.Query` with the party's settings, deleted recipes left
  out, like the recipe list), adds each suggestion as dinner with the party's key, redirects
  to the week with `gefuellt=<n>`.
- Week page: a secondary button "Woche füllen" with a hint (number of free evenings and the
  party) above "Week onto the shopping list" (flow: plan, then shop); shown only while there
  are open evenings. Notice after filling: "n dinners planned" or, with nothing suitable
  left, an info notice with the next step (import or plan by hand).
- Keys `Plan.Fill`, `Plan.Fill.Hint.*`, `Plan.Filled.*` in de, en, es, gsw-zh, gsw-be.

## Architecture

Runtime only, read-only on the recipe DB: verdicts come from stored flags compared with the
party's settings (`RecipeEvaluation` inside `Query`), no scoring, no LLM, no network
(ADR 0001). Writes only `meal-plan.json` through `MealPlanStore.Add`, like planning by hand.
Logic in `DAOlicious.Web/Planning` next to the other plan code; the page gets data through
`IRecipeQuery` and the stores.

## Test strategy

- `WeekFillTests`: open evenings (past days, existing dinners, lunch-only days), green-only
  and rank order, skip of this and last week's recipes, own categories, stability per week
  and variety between weeks.
- `MealPlanEndpointsTests.FillWeek_PlansGreenDinners_ForTodaysParty`: button shown, post
  plans one green dinner per open evening for the chosen person, yellow skipped, button
  gone and notice shown afterwards.
- Visual: `/woche` at 390 px in light and dark, before and after filling, and the "nothing
  suitable" notice.

## Risks

- Few green recipes: only some evenings get filled; the notice explains when none was left.
- Imported recipes without categories rank behind main dishes but still count, so a
  household without categories still gets suggestions.

## Acceptance criteria

- One tap fills every open evening of the shown week with a green dinner for the party,
  without repeats from this or last week; deterministic for the same state.
- Nothing yellow or red, no sides or desserts.
- All suites green.

## Out of scope

- Undo for the whole fill (each dish can be removed).
- Lunch/breakfast, per-day parties, variety by ingredient.
