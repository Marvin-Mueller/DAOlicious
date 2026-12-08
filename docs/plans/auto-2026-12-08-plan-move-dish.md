# Move a planned dish

Status: built · Date: 2026-12-08 · Origin: automatic (backlog "Ready", common in planner apps)

## Problem and benefit

Plans change: the Tuesday dinner moves to Thursday because someone eats out. Until now the
only way was to remove the dish and plan it again from the recipe page, which loses the
party it was planned for and leaves the shopping list's "buy fresh on Tuesday" note behind.
"Move" on a planned dish picks another day and meal in one sheet; party, leftovers mark and
the fresh-buying day on the shopping list follow.

## Alternatives considered

- **Drag and drop between days**: hard to use with the thumb on a long page, needs script
  and an accessible fallback anyway; the sheet is that fallback and works without script.
- **Remove and re-plan** (status quo): loses the party and leaves stale shopping hints.

## Fit

- **Flow and navigation:** no new page or tab. The action sits on the dish row next to its
  remove button, where the dish is; the sheet is the existing bottom sheet pattern.
- **Concepts:** the same day window and meal choice as planning from the recipe page; both
  now share one component (`PlanSlotFields`), so they cannot drift. No new store: the plan
  entry changes in `meal-plan.json`, the list entries' `FreshOn` in `shopping-list.json`.
- **Design system:** `[popover].sheet`, `.plan-form`, `swap` icon; no new pattern. One print
  rule in `wwwroot/css/plan-move.css` hides the button on paper like the remove form.
- **Code architecture:** the move rule is pure (`MealPlan.Move` in Data, unit-tested); the
  store applies it under the household gate; the endpoint `/woche/verschieben` sits with the
  other plan posts. Runtime only, no ingest, no knowledge base.

## Design

- `MealPlan.Move(entries, id, day, meal)` → `PlanMove(Result, Entries, Before)`:
  - same slot: nothing changes;
  - the same recipe already planned at the target meal: merged into it, the moved party wins
    (like planning it again);
  - target day full (`MaxPerDay`): refused, nothing changes;
  - otherwise day and meal change; party and leftovers mark stay (whether the mark still
    counts is decided when the plan is read, `CookOnce`).
- `MealPlanStore.Move`, `ShoppingListStore.MoveFreshDay(recipeId, from, to)` (open entries
  only).
- `POST /woche/verschieben` (antiforgery): past or too-far days go back to the week; full
  day back with `verschoben=voll` (existing "day full" warning); moved: the week of the new
  day with `verschoben=<day>` and "Moved to Thursday."
- UI: `PlanMoveSheet` per dish that is not in the past (swap icon with an accessible name,
  sheet with day and meal selects, hint, "Move"); the form closes the sheet.

## Tests

- Data `PlanMoveTests`: move, merge, full, own full day, unknown entry or meal, same slot.
- Web: store keeps the plan on a no-op move; endpoint moves across weeks and the fresh line
  follows, refuses past and full days with the notice.
- E2E `plan-move.spec.ts` (phone): plan, open the sheet, move to another day's lunch, notice,
  old day empty, tidy up. `print-lists.spec.ts` checks the button is hidden on paper.

## Risks

- A dish moved away from the day after its cooking day keeps its leftovers mark, which then
  no longer counts; moving it back restores it. Intended.
- Week-plan PRs in flight (meal prep, budget, vote) touch the same page; conflicts are
  likely but small (one component line).

## Acceptance criteria

- A dish moves to another day and meal in two taps plus the choice, with a notice on the
  target week; the party stays.
- Fresh-buying lines on the shopping list show the new day.
- A full day refuses the move with the known warning.

## Out of scope

- Swapping two dishes, moving several at once, drag and drop.
- Moving a past dish (the diary is the place for what was eaten).
