# Cook once, eat twice

Status: built · Date: 2026-12-08 · Origin: automatic (backlog `leftovers-cook-once`, idea from #153)

## Problem and benefit

Households often cook a dish once and eat it again the next day. The week plan treats the
second day as a second cooking: "Week on the shopping list" buys the recipe twice with
substitutes per party, so the one pot gets the original cream for one meal and the
lactose-free one for the other, and shopping on the second day buys the dish again although
it is already in the fridge. Nothing tells the cook to make more on the first day.

## Alternatives considered

- **Detect repeats automatically**: the same dish on two days can just as well be cooked
  twice (e.g. lunch box and dinner). The household decides, one tap per pair.
- **Merge the two plan entries into one**: loses the second day's party and the histamine
  leftovers hint (`leftovers-histamine`), which must stay.
- **Change the shopping list only**: the cooking day would still not say how much to cook.

## Design

- `PlannedMeal.Leftovers` (bool, default false; missing in older `meal-plan.json` files →
  false). `MealPlanStore.SetLeftovers(id, on, today)`.
- Pure rule `DAOlicious.Data/CookOnce.cs`:
  - `CanBeLeftovers(meal, plan)`: same recipe planned the day before.
  - `CookedIn(plan)`: leftover meal → the meal cooked for it. Runs follow back to the
    first cooked day; with the dish twice the day before, the later meal counts. A mark
    without the dish the day before (removed since) is ignored.
  - `Cookings(shown, plan)`: the meals of the shopped range that are actually cooked, each
    with the leftover meals it feeds (also from the next week). Leftover meals are left out;
    when their cooking day is not shopped (past or the week before) nothing is bought.
- Shopping (`/woche/einkauf`): one `PlannedCooking` per cooking, for the union of both
  parties (substitutes fit everyone eating from the pot), portions = sum of both parties.
  Without known servings the recipe is counted once per meal, as before.
- Week page: a quiet "Plan as leftovers" / "Cook fresh instead" button (`aria-pressed`) under
  a meal whose dish is planned the day before (`UI/PlanCookOnceToggle.razor`, POST
  `/woche/reste`); hints `UI/PlanCookOnceHint.razor`: "Cook N portions at once, the rest is
  for tomorrow" on the cooking day, "Leftovers from yesterday: nothing to buy" on the
  leftovers day. The histamine hint stays. Styles in `wwwroot/css/plan-cook-once.css`.
- The count "N dishes from today" on the shopping button leaves leftover meals out.

## Architecture

Runtime only: a stored bool plus a pure rule next to `MealPlan`/`Leftovers` in
`DAOlicious.Data`, no scoring, no lookup, no network (ADR 0001). The JSON store keeps
working with older files (no migration needed).

## Tests

- Unit: `tests/DAOlicious.Data.Tests/CookOnceTests.cs`, two new `MealPlanTests`
  (portions summed; servings unknown → recipe per meal).
- Integration: `tests/DAOlicious.Web.Tests/CookOnceEndpointTests.cs` (toggle and hints,
  shopping for both parties, cooking day in the past, store persistence).
- E2E (phone): `e2e/tests/plan-cook-once.spec.ts` taps the toggle and checks both hints.

## Risks

Low. Only a new optional field; unmarked plans behave exactly as before.

## Acceptance criteria

- Same dish on two consecutive days: the second day offers "Plan as leftovers"; after the
  tap both hints show, and "Cook fresh instead" undoes it.
- Week on the shopping list buys the dish once for both parties.
- No horizontal scrolling at 375 px, light and dark readable.

## Out of scope

- Scaling the recipe page or cooking mode to the leftover portions (they follow "Today for").
- Leftovers more than one day later, leftovers outside the plan.
