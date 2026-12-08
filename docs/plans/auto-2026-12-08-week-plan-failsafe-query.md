# Week plan reads recipes through the fail-safe query (automatic)

- Status: done (PR on `auto/week-plan-failsafe-query`)
- Date: 2026-12-08
- Origin: automatic; the backlog was empty, so a quick idea run (developer.md 4a) took
  "Ideas for later" from #123 (`week-plan-failsafe-query`). Score N 1, U 0, A 1, R 0 = 1.0.

## Problem and benefit

`WeekPlanPage` wraps its recipe reads in a hand-written `catch (Exception)`: it also swallows
programming errors (e.g. in the runtime rule) as "recipes can't be read", and repeats what
`FailSafeRecipeQuery` (#123) already does for the diary. Using the shared decorator removes the
duplicate, keeps the same calm notice for real DB outages and lets real bugs surface.

## Alternatives considered

- Keep the catch, narrow its filter: still a second copy of the outage rules. Rejected.

## Design

- `WeekPlanPage.OnParametersSet` wraps `IRecipeQuery` in `FailSafeRecipeQuery` per request;
  an unreadable DB yields `null` per meal, so each meal shows its stored title without a
  traffic light, and `_loadError = recipes.Failed` shows the existing notice.
- After the first failure the decorator stops asking the DB (no timeout per meal).

## Architecture

Web only, no new dependency, runtime path unchanged (reads only).

## Test strategy

Existing `WeekPlanStatesTests` (DB failure keeps the plan with stored titles and the notice)
must stay green unchanged.

## Acceptance criteria

Same page output as before for both a readable and an unreadable DB.

## Out of scope

Other pages with their own catches (Home, RecipeDetail) keep them; they show other states.
