# Meal prep: design (wish 24a)

- Status: design done (docs only), automatic (developer agent)
- Date: 2026-12-08
- Origin: Marvin's wish 24a ([big-directions.md](big-directions.md#24-meal-prep)); decision in
  [ADR 0043](../adr/0043-meal-prep-as-batches-in-the-week-plan.md); mock-up
  `docs/design/mockups/meal-prep.js`

Docs only, no code. This stage fixes how batch cooking fits the week plan, shopping, the
pantry and the storage rules, so 24b and 24c can be built without re-deciding.

## Problem and benefit

Cooking every day is the hardest part of a restricted diet; batch cooking on one day and
eating from the freezer on others saves time and keeps safe dishes at hand. Histamine makes
it delicate: cooked food left in the fridge builds up histamine, so portions should be
frozen right after cooling and thawed shortly before eating. Today the plan only knows "the
same dish tomorrow as leftovers" (#180) and a hint for that pair (#153).

## Alternatives considered

A separate meal-prep page or list, a batch entity next to the plan, a freezer list of its
own, taking portions out automatically when a day passes, storage times in code. Reasons in
ADR 0043, "Rejected alternatives".

Note: big-directions.md calls the `leftovers-cook-once` attempt #180 "closed"; it was in
fact merged (`CookOnce`, `PlannedMeal.Leftovers`). This design therefore extends that code
instead of absorbing an unbuilt idea.

## Fit

Walked the week plan in the running app with demo data (gratin on Tuesday, Wednesday lunch
as leftovers and Saturday; chicken and pasta in between), its shopping button, the recipe
page's plan sheet and the hints.

1. **Flow and navigation:** batch cooking is planning, so it lives in the week plan row of
   the cooking meal: one quiet button "Vorkochen" opens a sheet. Later meals show where they
   come from and can go back to cooking fresh. Frozen portions live where the pantry puts
   what is at home ("Zu Hause", Shopping tab, #268), and frozen dishes come first in the
   day's recipe picker. No new page, tab, header button or settings section.
2. **Concepts:** no second model. "Cooked in" generalises the existing leftovers relation
   (one optional field replaces the day-before rule, the old flag stays readable); the
   batch's portions use the existing head count and portion scaling; frozen portions are
   pantry rows with the frozen date the pantry ADR already reserves; storage rules are rows
   in the pantry's shared `storage-rules.json`. The day-after toggle "Als Reste planen"
   is folded into the sheet so there is one way to say "eaten from this batch" (restructured,
   named in 24b's PR, changelog and final report).
3. **Design system:** existing blocks carry it: bottom sheet (`.sheet`, popover), checkbox
   chips (`.chip-choices` with `.chip__check`, as the trait picker), `.stepper` (as the
   guest count), the quiet `.plan-hint` line with icon (as cook-once and leftovers), the
   quiet small button of the plan row. One new icon, `snowflake` (Lucide style, added to
   `Icon.razor` in 24b and to `/design`). The clock hint stays the pantry's quiet line in
   `--color-text-2`, never a traffic-light colour.
4. **Code architecture:** pure rules in `DAOlicious.Data` next to `MealPlan`: `CookOnce` and
   `Leftovers` become one module over the `CookedIn` relation (cookings, head count, storage
   hints with today as input); `MealPlanStore` and `MealPlanEndpoints` gain one POST
   (`/woche/vorkochen`) and keep the household gate; storage rule rows arrive with the
   pantry's data stage through the DB contract (`change-schema`, ADR 0026) and
   `IRecipeQuery`. Runtime stays a lookup over stored data (ADR 0001). The week plan page
   gets one component (`PlanMealPrep.razor` with its sheet) and its own CSS file, not more
   lines in `WeekPlanPage.razor`.

## Design

- **Week** (mock-up state `week`): the cooking day replaces the two hints with one batch
  line ("Koch 8 Portionen: 2 heute, 4 für Mi und Sa, 2 in den Tiefkühler.") and, for a
  histamine-sensitive party, one storage line ("Was nicht heute gegessen wird, gleich nach
  dem Abkühlen portionsweise einfrieren: Im Kühlschrank bildet sich Histamin."); below it
  the quiet "Vorkochen" button. Meals cooked in it say "Vorgekocht am Dienstag: Dafür
  kaufst du nichts ein." plus the thaw line on the right evening ("Freitagabend aus dem
  Tiefkühler in den Kühlschrank legen."), and "Doch frisch kochen". The shopping hint counts
  the batch once. Past days show no hints, as today.
- **Sheet** (state `sheet`): "Vorkochen: <dish>", a one-line explanation, day chips for the
  next seven days (days holding the dish pre-ticked with their slot), "Zusätzlich
  einfrieren" stepper (0 to 12), the total in bold with the party, the histamine storage
  line when the party needs it, "Speichern"; "Abbrechen" in the sheet head. A full day
  (`MaxPerDay`) shows its chip disabled with "voll".
- **Freezer** (24c, not mocked: it is a pantry state): "Zu Hause" gets a department
  "Tiefkühler" with dish rows ("Kartoffelgratin · 2 Portionen · eingefroren Di"), the
  day's recipe picker lists them first, and the cooking mode's end sheet (pantry ADR point
  4) gains one section "In den Tiefkühler: 4 Portionen" for a batch.

Texts are draft wording; final keys go into all five locales in 24b.

## Stages

| Stage | What it builds | Depends on |
|---|---|---|
| 24b `meal-prep-plan` | `CookedIn` and `FreezerPortions` on `PlannedMeal`, one `CookOnce`/`Leftovers` module, "Vorkochen" sheet, batch counted once in shopping, hints without numbers, day-after toggle folded in, E2E on the phone | this design |
| 24c `meal-prep-freezer` | frozen portions as pantry rows, take out on eaten or by hand, frozen dishes first in the picker (`FromFreezer`), storage-rule rows for cooked dishes with sources, "too long in the freezer" hint | 24b, `pantry-store` (20b), pantry rule data (20d) |

Candidate sources for the cooked-dish rule rows (to be checked and cited per row in 24c):
the USDA FSIS fact sheet "Leftovers and Food Safety" (cool within two hours, fridge days,
freezer months) and SIGHI's cooking advice on leftovers and freezing
(histaminintoleranz.ch, "Therapy > Cooking advice"). No value without a source.

## Visual check (mock-up)

Rendered with `docs/design/mockups/meal-prep.js` on demo data at 390 px, light and dark,
both states: no horizontal scroll, no console error, tap targets ≥ 44 px (chips and stepper
are the existing components). Self-critique applied: the sheet head first said "Fertig"
next to "Speichern", two ways to leave with different meaning; it now says "Abbrechen". The
cooking day first kept the old "Koch gleich 2 Portionen" line next to the batch line; now
one line names all portions and where they go. The day-after meal first said "Reste von
gestern? … Oder koch frisch." as text and again as a button; the text now only says where
the dish comes from, the button carries the choice.

## Test strategy

Docs only (links checked in CI). For 24b: unit tests for the relation (explicit `CookedIn`
wins over the old flag, stale and later-day targets fall back to normal meals, head count
with several parties and freezer portions, union substitutes, hints by date and party),
store tests (older files read unchanged), endpoint tests for `/woche/vorkochen` (household
gate, full day), a phone E2E that opens the sheet, ticks a day, raises the stepper, saves
and sees the batch line and the "Vorgekocht" meal, and the a11y gate on `/woche` light and
dark. For 24c: pantry row tests (in on cooked, out on eaten, never below zero) and an E2E
for the picker.

## Risks

- Folding the day-after toggle into a sheet costs one tap more for the most common case;
  the sheet pre-ticks tomorrow when the dish is planned there, so it is one tap plus save.
- Union substitutes can make a batch blander for people who need no substitute; the same
  trade-off cook-once already made (one pot), visible in the total line ("mit Ersatz
  passend für alle am Tisch").
- Storage rows need sources; until 24c the hints carry no numbers.

## Acceptance criteria

- ADR 0043 fixes the model (one optional relation on the planned meal, old flag readable),
  shopping (once, union party), the place (plan row and one sheet, no new page), storage
  hints (data with sources, per party, quiet), the freezer (pantry rows, no guessing) and
  the runtime boundary, with alternatives.
- The mock-up shows the week and the sheet in light and dark.
- No code, no new account, no cost.

## Out of scope

Any code; "Fill the week" preferring frozen dishes (idea for later); nutrition per batch;
sharing a batch between households; reminders to thaw (wish 30 decides pushes).
