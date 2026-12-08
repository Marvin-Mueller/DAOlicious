# Week within budget (wish 27b stage 2, part 1)

- Status: built (automatic development), PR "Week within budget (wish 27b stage 2)"
- Date: 2026-12-08
- Origin: Marvin's wishes, row 27b· in `docs/automation/ideas.md`; ADR 0044 points 6 to 8

## Problem and benefit

The week plan shows what the rest of the week's shopping would cost (stage 1, #285), but a
household that plans against a budget has to keep the number in its head. One weekly budget
per household, shown next to the week's cost ("Budget 120.00 pro Woche", or "12.30 über dem
Budget von 120.00"), answers "are we within budget?" at a glance.

## Split

The row has two halves: the budget itself (ADR 0044 point 7, display of point 6) and "Fill
the week" preferring cheaper recipes and stopping at the budget (point 8). Point 8 needs a
cost per candidate recipe, i.e. the shopping lines of every green recipe for the party
priced in the fill endpoint, which is its own piece of work with its own tests. This PR is
part 1 (budget); part 2 (`budget-fill`, listed under "Ideas for later") builds point 8 on
`PlanSettings.WeeklyBudget`.

## Alternatives considered

- Budget in the settings tab: rejected by ADR 0044 point 7 (a household setting of the plan
  lives on `/woche`).
- Budget per person: a household shops together; one number.
- Coloured over-budget state: red and green belong to the traffic light (ADR 0044 point 6).

## Fit

- **Flow:** on `/woche`, one quiet line right under "Woche auf die Einkaufsliste" and its cost
  line, where the cost already is. The edit opens a bottom sheet (`[popover].sheet`, design
  system), no new page, tab or settings section.
- **Concepts:** amounts are read like paid prices (`PaidPrice.TryParse`), shown like the cost
  line (muted hint text, UI culture, no currency).
- **Design system:** existing hint, quiet button and sheet; one small CSS file for the line.
- **Architecture:** a new household file store `PlanSettingsStore` (`plan-settings.json`, one
  record) in `HouseholdStores` and `PerRequest` (ADR 0036), in `DataFiles` (backup, export,
  ZIP restore) and `deploy/restore-data.sh`. The over-budget amount is a pure helper
  (`PlanSettings.Over`). Runtime only reads stored data (ADR 0001).

## Design

- `Planning/PlanSettingsStore.cs`: `PlanSettings(WeeklyBudget)`, `Get`, `SetBudget`,
  `ParseBudget`, `Over(cost)`.
- `Planning/PlanBudgetEndpoints.cs`: `POST /woche/budget` (amount, or `remove`), redirect back
  to the week with `budget=1|0|x`.
- `Components/UI/PlanBudget.razor` on `WeekPlanPage`: shown when the week has dishes from
  today or a budget is set; "Budget festlegen" / "Budget ändern"; error notice for a typo.
- Texts in de, en, es, gsw-zh, gsw-be.

## Test strategy

Unit tests (`PlanSettingsStoreTests`: store, parsing, over-budget rule, backup list); E2E
`plan-budget.fresh.spec.ts` on the phone (set, typo, remove) in the fresh household so the
shared plan never shows a budget.

## Acceptance criteria

- A budget can be set, changed and removed on `/woche`; the line says the budget or how far
  the estimated week is over it, never in traffic-light colours.
- The file travels with backup, export and restore.

## Out of scope

"Fill the week" by cost (part 2), a budget history, per-week budgets.
