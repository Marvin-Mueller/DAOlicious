# What is in the freezer (wish 24c)

Status: built · 2026-12-08 · Origin: automatic (developer agent), wish 24c `meal-prep-freezer` ·
Design: [meal-prep design](auto-2026-12-08-meal-prep-design.md),
[ADR 0042](../adr/0042-meal-prep-as-batches-in-the-week-plan.md) point 5 and its amendment ·
Stacked on 24b (`meal-prep-plan`)

## Problem and benefit

24b lets a household cook a batch with extra portions "for the freezer", but those portions
then vanish: nobody sees what is frozen, and a later day cannot simply say "we eat the
gratin from the freezer" without the shopping list buying it again. For histamine this is
the safe way to eat leftovers (frozen right after cooling, thawed in the fridge), so the
freezer should be as easy as cooking fresh.

## Alternatives considered

- A freezer list or page of its own: rejected in ADR 0042 (splits "what is at home").
- Taking portions out when the planned day passes: rejected in ADR 0042 (plans change).
- Putting portions in automatically on the cooking day: the plan is not proof of cooking;
  the person's tap is (ADR 0042: "never guessed from the plan").
- A "Gekocht" end sheet in the cooking mode first: it does not exist yet and would be its
  own stage (pantry ADR point 4); the plan row carries the tap now, the rule is shared.

## Fit

1. **Flow:** everything lives where the batch already is. The batch's plan row gets one
   quiet button "N Portionen in den Tiefkühler" (same row slot and look as "Vorkochen");
   the "+" of a day already leads to the recipe list with a "Wähle ein Rezept für …"
   notice, and the frozen dishes appear right under it. No new page, tab or setting.
2. **Concepts:** frozen portions are pantry rows (ADR 0040, `pantry.json`) in the existing
   department `frozen` ("Tiefkühl"), shown on "Zu Hause" like every other row with its item
   sheet. A planned meal gets `FromFreezer` (ADR 0042 named it) and one mark
   `FreezerDone` so a tap moves portions exactly once. Nothing parallel.
3. **Design system:** the picker rows reuse the pantry's `.shop-item` rows and group title;
   the plan buttons reuse `.plan-meal-prep` and `.plan-hint`; the icon `snowflake` exists.
   Only a small `freezer.css` for spacing.
4. **Architecture:** pure rules in `DAOlicious.Data/Freezer.cs` (no I/O, dates as input);
   stores get thin methods (`PantryStore.PutInFreezer/TakeOutOfFreezer`,
   `MealPlanStore.MarkFreezerDone`); endpoints in their own `Planning/FreezerEndpoints.cs`
   mapped from the week plan's endpoints (no `Program.cs` change). Runtime stays file reads
   and writes only (ADR 0001).

## Design

- `PlannedMeal`: `FromFreezer`, `FreezerDone` (optional, older files read unchanged).
- `Freezer`: `PutIn`, `TakeOut` (never below zero, row removed at zero), `Dishes` (longest
  frozen first), `CanPutIn` (batch with portions, from its cooking day, once),
  `CanTakeOut` (from the evening before, once), `MarkDone` (returns a copy).
- `CookOnce.Cookings` skips meals from the freezer (nothing bought); `CookedIn`, `MealPrep`
  and `Leftovers` never treat them as a batch or a leftover pair.
- Routes: `POST /woche/einfrieren`, `/woche/auftauen`, `/woche/aus-tiefkuehler` (day and
  meal from the picking cookie, like `/woche/planen`).
- UI: `PlanFreezer` (row buttons and the "Im Tiefkühler unter „Zu Hause“" link after
  putting in), `PlanFreezerHint` (quiet line on a frozen meal, thaw advice after taking out),
  `PlanFreezerPick` (under the picking notice on the recipe list), pantry rows of dishes say
  "2 Portionen · eingefroren Di". Texts in all five locales.

## Test strategy

Unit tests (`FreezerTests`): in, again, none, out, never below zero, unknown dish, order,
due rules, copy on mark, frozen meals not cooked nor batch nor leftover. Endpoint tests:
put in once, future batch refused, plan from the freezer buys nothing and takes the party's
portions out once, no picked day or empty dish plans nothing. Phone E2E
(`freezer.fresh.spec.ts`, own household): cook ahead with one portion, tap it in, see the
row at home, "+" on tomorrow, pick the frozen dish, "Herausgenommen", row gone.

## Risks

- Taking out per person of the meal's party can take more than a person will eat; the item
  sheet corrects the count.
- A frozen dish whose recipe was deleted still plans (title from the row); its link then
  shows the recipe's "not found" state like any deleted planned recipe.

## Acceptance criteria

- Freezer portions of a cooked batch go into "Zu Hause" with one tap, once.
- Picking a day lists frozen dishes first; planned from the freezer buys nothing.
- "Herausgenommen" lowers the count once, never below zero; the row goes at zero.
- No horizontal scroll at 390 px, light and dark, no console errors.

## Out of scope

Storage-time rows with sources and the "too long in the freezer" hint (need the pantry's
rule data, 20d); taking out when a meal is logged in the diary; the cooking mode's "Gekocht"
end sheet; "Fill the week" preferring frozen dishes.
