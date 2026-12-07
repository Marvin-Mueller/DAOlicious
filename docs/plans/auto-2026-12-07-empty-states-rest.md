# Empty and error states everywhere

- Status: done (PR #117)
- Date: 2026-12-07
- Origin: automatic (backlog `empty-states-rest`, feature map 🟡)

## Problem and benefit

The recipe list, shopping list, recipe page, markets and roadmap already have a drawn empty
state and a calm error text (`EmptyState`, `Notice`). A walk through the remaining pages
with no data and with a failing recipe DB showed two gaps, both on the week plan:

- An empty week only had a grey hint line **below all seven days**, out of sight on the phone.
- If `recipes.db` cannot be read (missing, locked during an import, broken), the week plan
  threw and the user landed on the generic error page, although the plan itself lives in
  `meal-plan.json` and is perfectly readable.

Walk result for the other pages named in the backlog entry:

| Page | Empty | Error |
|---|---|---|
| Markets | `EmptyState` (map) | `Notice` per error code (load, wait, location) |
| Roadmap | `EmptyState` per column | offline `EmptyState` |
| Import | form is the empty state | `Notice` with the reason |
| Settings | "Add person" row | n/a (JSON files only) |
| Diary | `EmptyState` | left out here: merged minutes ago (#113), still moving |

## Design

- `WeekPlanPage.razor`: when the week has no meals, an `EmptyState` ("This week is still
  open" + how to add) sits **above** the "Fill the week" button, so the first screen
  explains the page and the button is the next step.
- Recipe lookups are wrapped: on any exception the meals are shown with their stored title,
  no traffic light, and an error `Notice` explains that only traffic lights and shopping
  are missing. "Fill the week" and "Week to shopping list" are hidden in that state
  (both need the recipes); the "Recipe deleted" mark is suppressed (it would be wrong).
  The exception is logged with `ILogger`, never shown.
- Texts: `Plan.Empty.Title`, `Plan.LoadError`, `Plan.LoadError.Text` in de, en, es,
  gsw-zh, gsw-be; `Plan.Empty.Text` lost its first sentence (now the title).

## Architecture

Web only, runtime path unchanged (no new queries, no network). No new project or store.

## Tests

`WeekPlanStatesTests.cs` (integration through `WebApplicationFactory`): empty week shows the
drawn state; a throwing `IRecipeQuery` keeps the page at 200 with the stored title, the
calm notice, no "deleted" mark, no fill/shop forms and no exception text.

## Out of scope

Diary page degradation (fresh code from #113), a dedicated calendar drawing in `EmptyArt`.
