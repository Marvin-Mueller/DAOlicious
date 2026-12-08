# Cooking day on perishable shopping lines

Status: built · Date: 2026-12-08 · Origin: automatic (backlog `perishable-cook-day-on-list`, idea from #154)

## Problem and benefit

The week plan already says "buy fish and meat on the cooking day or frozen" (#154), but the
shopping list merges a week of dishes into lines without a day. In the shop, the person sees
"Chicken legs 400 g" and buys it on Monday for Friday, exactly what the hint wanted to avoid.
The line itself should say "For Friday: buy it on the cooking day or frozen".

## Alternatives considered

- **Leave fresh lines off the list** until the cooking day: surprising, people want the full
  week on one list and decide themselves (frozen is a valid choice).
- **Separate "buy later" section**: more layout and a second place to look; a quiet note on
  the line is enough and keeps the walking order.
- **Store the planned day for every entry**: only freshness-dependent lines need it; a
  general "for which day" field adds noise.

## Design

- `ShoppingEntry.FreshOn` (`DateOnly?`, JSON field `freshOn`, old entries read as null): set
  by `ShoppingList.FromRecipe(..., cookDay)` when the matched flag is `FreshnessDependent`
  (stored, SIGHI) and someone in the meal's party has histamine active. A line swapped for a
  substitute drops it (the substitute is bought instead).
- `PlannedCooking.Day` passes the plan day from `/woche/einkauf` (`MealPlanEndpoints`).
  Single recipes added from the recipe page have no day and no note.
- `ShoppingLine.FreshOn`: distinct days of the open entries, earliest first.
- `Components/UI/ShopFreshNote.razor` shows "For Friday: …" (tomorrow: "for tomorrow")
  for days after today only, below the line like the product hint; ticked-off lines show
  nothing. Style in `wwwroot/css/shop-fresh.css`. Text `Shopping.Fresh` in de, en, es,
  gsw-zh, gsw-be; weekday names from the culture (`PlanDates`).

## Architecture

Runtime only: compares stored flags (`freshness_dependent`) with the party's settings, as
`FreshBuying` does for the week plan (ADR 0001). No lookup, no scoring, no network. Pure
logic in `DAOlicious.Data` (`ShoppingList`, `MealPlan`); the page gets "today" from
`AudienceResolver`. The shopping JSON gains one optional field; no migration needed.

## Tests

- Unit (`ShoppingFreshTests`): marks only freshness-dependent lines for histamine parties,
  none without a cooking day or for lactose-only parties, none on a swapped substitute,
  merged lines list the open days earliest first, ticked-off entries drop the day.
- E2E (phone, `plan-leftovers.spec.ts`, serial with the plan tests): plan chicken three days
  ahead, put the week on the list, the chicken line names the day and rice does not, the
  note goes away when ticked off; then tidy up the list and the plan.

## Risks

Low. Lines put on the list before this change have no day (no note until the week is put
on the list again). Shared text and Bring! hand-over stay without the note.

## Acceptance criteria

- Week with chicken on Friday for a histamine-sensitive party, put on the list on Tuesday:
  the chicken line says "For Friday: buy it on the cooking day or frozen".
- No note for today/past days, lactose-only parties, substitutes, ticked-off lines.

## Out of scope

- The note in the shared text, print view and Bring! hand-over.
- Reminders on the cooking day ("buy the salmon today").
