# Meal prep: cook once, eat several times (wish 24b)

- Status: built, automatic (developer agent)
- Date: 2026-12-08
- Origin: Marvin's wish 24b; design in [ADR 0042](../adr/0042-meal-prep-as-batches-in-the-week-plan.md)
  and [the 24a plan](auto-2026-12-08-meal-prep-design.md) (mock-up `docs/design/mockups/meal-prep.js`)

## Problem and benefit

Batch cooking saves the daily effort of a restricted diet, but the week plan only knew "the
same dish the day before as leftovers". This stage lets a household cook one meal as a batch
for any of the next seven days plus extra freezer portions, buys it once, and gives
histamine-sensitive parties the storage hints a batch needs.

## Alternatives considered

As in ADR 0042 (separate page, batch entity, own freezer list, automatic take-out, times in
code). For this stage also: a live total in the sheet ("Du kochst 8 Portionen") computed in
script; left out, the cooking day's hint names the total after saving, and the sheet stays a
plain form that works without script.

## Fit

1. **Flow and navigation:** the plan row of the cooking meal, one quiet "Vorkochen" button
   that opens one bottom sheet (ADR 0042 point 3). No new page, tab or setting.
2. **Concepts:** one relation. `PlannedMeal.CookedIn` generalises the leftovers mark,
   `CookOnce.CookedIn` resolves both (explicit link wins, old mark still read),
   `FreezerPortions` sits on the cooking meal. Shopping keeps `CookOnce.Cookings` and
   `PlannedCooking`; the histamine hints stay `Leftovers.Roles` with two more roles.
   **Restructured:** the day-after toggle "Als Reste planen" is gone; tomorrow is one chip
   of the sheet, and a meal eating from a batch keeps "Doch frisch kochen". Named in the
   changelog and the PR.
3. **Design system:** bottom sheet (`.sheet`, popover), chip choices with check, the
   existing `.stepper`, quiet `.plan-hint` lines; one new icon `snowflake` (Lucide style).
   Own CSS file `plan-meal-prep.css` (replaces `plan-cook-once.css`), own script
   `plan-meal-prep.js` for the stepper buttons only.
4. **Code architecture:** pure rules in `DAOlicious.Data` (`MealPrep.Days`, `MealPrep.Save`,
   `MealPrep.CookFresh`, `CookOnce.CookedIn`, `Leftovers.Roles`); the store applies
   `MealPrep.Save` under its lock; one POST `/woche/vorkochen` next to the other plan
   endpoints behind the household gate; components `PlanMealPrep.razor` and
   `PlanCookFresh.razor`, the page gets two lines. Runtime reads only the stored plan.

## Design

- `meal-plan.json` entries gain `cookedIn` (meal id) and `freezerPortions` (0 to 12).
  Older files read unchanged; the `leftovers` flag stays readable. A link to a removed meal,
  a later meal or another dish counts as a normal meal.
- Sheet: chips for the next seven days (ticked where the dish is planned, disabled "voll"
  on a full day without it), stepper "Zusätzlich einfrieren", save. Saving links ticked days
  that hold the dish, plans the others in the batch's slot for its party, unlinks days no
  longer ticked (their meal stays), stores the freezer portions.
- Cooking day: "Koch N Portionen auf einmal, der Rest ist für später. M Portionen davon kommen
  in den Tiefkühler." (day-after only keeps the old "… der Rest ist für morgen."). Eating day:
  "Vorgekocht am <Tag>: Dafür kaufst du nichts ein." or, the day after, the old wording.
- Histamine (party with histamine active): the batch gets "Was du heute nicht isst, gleich
  nach dem Abkühlen portionsweise einfrieren …", a meal more than a day later "Aus dem
  Tiefkühler: Am Vorabend in den Kühlschrank legen und am selben Tag essen." No numbers: the
  storage-rule rows with sources come with 24c and the pantry data stage.
- Shopping: the batch's head count is all parties eating from it plus the freezer portions;
  substitutes for the union of the parties; without known servings one whole recipe per meal
  and one for the freezer.

### After review round 1
- `MealPrep.Save` always returns a new list (the store cleared the shared list before, which
  could wipe the plan); `SaveBatch` copies the result before clearing.
- A batch's sheet ticks and links only meals of the dish that are cooked fresh or already in
  this batch. A day whose dish is a batch of its own or eats from another batch shows
  "schon vorgekocht" and cannot be ticked; saving never moves meals between batches.
- Days and saving stay within the seven offered days and the 28-day planning horizon;
  unticking never unlinks a meal outside that range.
- `Leftovers.Roles` ignores freezer portions left on a meal that is cooked in another one;
  the Today card reads roles over the whole plan, like the week page.
- Chips in a later week than the cooking day show the date ("Mi, 16. Dezember").
- A day that already holds the dish cooked fresh is pre-ticked; saving the sheet only for
  freezer portions links it too. Visible in the sheet, accepted.

## Test strategy

Unit tests (`MealPrepTests`): explicit link, link wins over mark, stale links, chains, batch
with freezer portions, offered days (ticked, full), save (link, plan new, unlink, out of
range, full day, clamp, past or linked batch), cook fresh, histamine roles. Endpoint tests
(`MealPrepEndpointTests`): sheet saves and both hints show, shopping buys the batch once,
cook fresh ends the link; existing cook-once tests carry over. Phone E2E
(`plan-cook-once.spec.ts`): open the sheet, tick the next day, two taps on plus, save, see
both hints, cook fresh again.

## Risks

- One tap more for the day-after case (button, chip, save) than the old toggle.
- With unknown servings the freezer portions buy one whole extra recipe, a rough amount.

## Acceptance criteria

- A future cooked meal shows "Vorkochen"; the sheet saves days and freezer portions.
- Meals eating from a batch buy nothing and can cook fresh again.
- The week's shopping counts the batch once; histamine hints appear without numbers.
- Old plan files keep working.

## Out of scope

Frozen portions as pantry rows, "from the freezer" in the recipe picker and storage rows with
sources (24c); "Fill the week" preferring frozen dishes; nutrition per batch.
