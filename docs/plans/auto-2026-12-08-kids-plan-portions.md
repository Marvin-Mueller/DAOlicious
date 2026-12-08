# Child portions in the week plan (wish 26b, stage 2)

- Status: built, automatic (developer agent)
- Date: 2026-12-08
- Origin: Marvin's wish 26b, row `kids-plan-portions` (stage 4 of
  [the stage 1 plan](auto-2026-12-08-kids-profiles.md)); design in
  [ADR 0045](../adr/0045-kids-as-people-with-an-age-group.md)

## Problem and benefit

Since #302 a toddler counts half a portion on the recipe page, in the cooking mode and on the
single-recipe shopping list. The week plan still counted people: "Add the week to the shopping
list", the week's cost (ADR 0044) and the meal-prep hint "Cook 6 portions at once" bought and
cooked a full portion per child. Families planning the week got more than on the recipe page.

## Alternatives considered

- **Keep exact fractional portions down to the line** (scale a meal by 2.5 instead of 3):
  rejected for now; the single-recipe list buys whole portions (`PortionsToBuy`), and list
  lines keep an integer "for N portions". The week plan follows the same rule, so the same
  dish gives the same list from both places.
- **Sum the fractions of all meals of a recipe before rounding** (two separate dinners of
  2.5 = 5): rejected; two separate cookings are two pots, each rounded like a single recipe.
  One cooking that feeds leftovers (ADR 0042) sums its parties first and rounds once (5).

## Fit

1. **Flow and navigation:** nothing new to see or tap; the week page, its shopping button,
   its cost line and the meal-prep hint simply count the same portions as the recipe page.
2. **Concepts:** reuses `ActiveAudience.Portions` and `PortionFactors` from stage 1. The
   rounding rule "portions to buy" moves to one place, `Portions.ToBuy`, used by "Today for",
   the week plan's cooking and the week page hint.
3. **Design system:** no UI change.
4. **Code architecture:** `PlannedCooking.Portions` becomes a `double?` (portions eaten, as
   ADR 0045 point 3 asks) with `Headcount` as the rounded-up whole portions; the web layer
   (`MealPlanEndpoints.PortionsFor`) resolves parties to portions, the pure plan logic only
   multiplies. Runtime stays read-only arithmetic.

## Design

- `Portions.ToBuy(double)` (Data): rounded up, tolerant of float noise.
- `PlannedCooking(Recipe, People, double? Portions, Meals, Day)`, `Headcount => ToBuy(Portions ?? People.Count)`.
- `MealPlanEndpoints.Cooked` always passes the portions of all parties fed by the cooking plus
  freezer portions; `PortionsFor` is shared with the week page's `CookFor` hint.

## Test strategy

- Data: `PortionsTests.ToBuy_RoundsPortionsUp`, `MealPlanTests.ShoppingEntries_ChildPortions_BuyWholePortionsRoundedUp`,
  `Headcount_WithoutPortions_IsOnePerPerson`.
- Web: `KidsPlanPortionsTests` (week to the shopping list with a toddler buys 3 of 4 portions;
  leftovers for tomorrow with a toddler: "Koch gleich 5 Portionen" and 5 portions bought).
- No new control, so no new E2E (existing week-plan E2E covers the flow).

## Risks

Low. Households without children see the same numbers as before (adults and guests count 1).

## Acceptance criteria

- With two adults and a toddler in the party, the week's shopping lines say "for 3 portions"
  and scale a 4-portion recipe by 3/4.
- The meal-prep hint counts the same portions as the shopping.

## Out of scope

- Cost line on the recipe page (`ShoppingCost.ForRecipe` still uses the head count; open PR
  #318 changes that file, follow-up).
- "Mag es mild" and "kids can help" steps (stages 3 and 4 of 26b).
