# Leftovers hint for histamine in the week plan

Status: built · Date: 2026-12-08 · Origin: automatic (backlog `leftovers-histamine`, idea run 2026-12-08, #152)

## Problem and benefit

Histamine builds up in cooked food kept in the fridge. Households often cook once and eat
the same dish the next day. For someone histamine-sensitive that second day is the risky
one, and nothing in the app says so. A calm hint in the week plan turns the plan into
guidance ("breadth with guidance") without changing any verdict.

## Alternatives considered

- **Change the traffic light of the second day**: rejected. The verdict comes from the
  ingredient flags (ADR 0001); storage time is not a property of the recipe, and a hint is
  honest advice rather than a medical claim.
- **A warning when planning**: the plan form does not see the other days; the week view is
  where both days are visible.
- **Same day lunch and dinner**: a few hours in the fridge, left out on purpose.

## Design

- `DAOlicious.Data/Leftovers.cs`: pure rule `Leftovers.Roles(plan, sensitive)`. A pair is
  "same recipe on day d and d + 1" where the later meal's party has someone
  histamine-sensitive. Both entries get a role: `CookedAhead` (freeze the second portion
  right after cooking) or `FromYesterday` (take it from the freezer or cook fresh). In a
  longer run the middle entries count as `FromYesterday`. Pairs may span two weeks, so the
  page passes the plan from the day before the week to the day after.
- Sensitivity: any person of the meal's party (resolved from the stored "Today for" key,
  as for the traffic light) with `HistamineActive`.
- UI: `Components/UI/PlanLeftoverHint.razor` under the meta line of the meal, quiet text
  with a clock icon in `--color-text-2`, not on past days. Styles in
  `wwwroot/css/plan-leftovers.css`. Texts `Plan.Leftovers.Ahead`/`.Yesterday` in all
  locales.

## Architecture

Runtime only, no new data: the rule reads the stored plan and the profile settings, no
lookup, no scoring, no network (CLAUDE.md, ADR 0001). The pure logic sits in
`DAOlicious.Data` next to `MealPlan`; the page only wires it up.

## Tests

- Unit: `tests/DAOlicious.Data.Tests/LeftoversTests.cs` (pair, gap, other dish, later party
  not sensitive, run of three, across weeks).
- E2E (phone): `e2e/tests/plan-leftovers.spec.ts` plans the same recipe today and tomorrow
  and checks both hints, then removes both dishes.

## Risks

Low. The hint is extra text; no stored data changes.

## Acceptance criteria

- Same dish on two consecutive days for a party with histamine active: both days show
  their hint; with lactose-only parties nothing shows.
- No horizontal scrolling at 390 px, readable in light and dark.

## Out of scope

- Same-day repeats, a "cooked on" date for leftovers, leftovers outside the plan.
- `fresh-fish-timing` (perishable ingredients), a separate backlog entry.
