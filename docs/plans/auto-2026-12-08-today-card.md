# Today at a glance (`today-card`)

Status: implemented · Date: 2026-12-08 · Origin: automatic (backlog `today-card`, idea from #154)

## Problem and benefit

The week plan is only reachable via its tab. Someone who opens the app to cook lands on the
recipe list and has to switch tabs to see what was planned for today. Fish and meat planned
for later in the week need buying on the cooking day (histamine), but the hint only shows in
the week plan, on the day itself.

A small card on top of the recipe list shows today's planned dishes with the traffic light for
their party, plus a reminder line for fish or meat of the next three days. One tap opens the
recipe.

## Alternatives considered

- **Open the week plan as the start page when something is planned:** breaks the rule "the
  list is the start page" (design README) and surprises people who want to browse.
- **Notification/push reminder for fresh buying:** needs a push service and consent, far more
  than the benefit; the card is enough for now.
- **Show the whole week on the list:** duplicates `/woche`; one day plus a short look ahead is
  the useful part.

## Design

- `DAOlicious.Data/TodayGlance.cs` (pure, next to `Leftovers` and `FreshBuying`): `Today`
  (today's meals, breakfast first) and `FreshAhead` (meals of the next `LookAheadDays` = 3
  days, without meals eaten as yesterday's leftovers).
- `Components/UI/TodayCard.razor`: reads `MealPlanStore`, resolves each party with
  `AudienceResolver`, evaluates the stored flags with `EvaluatedFor` (runtime rule only),
  names fish/meat with `FreshBuying.Items` for histamine-sensitive parties. Uses
  `FailSafeRecipeQuery`: if the recipe DB fails, stored titles still show without a badge.
- `Home.razor` gets one line (only without search or filters: the card belongs to the plain
  list). Styles in `wwwroot/css/today-card.css` (soft accent card like the trip market).
- Texts `Today.Title`, `Today.Nothing`, `Today.Fresh` in de, en, es, gsw-zh, gsw-be; the
  weekday comes from the culture (no fixed culture).
- Hidden entirely when nothing is planned today and no reminder is due.

## Architecture

Runtime only reads the plan JSON and stored flags (ADR 0001); no scoring, no network. The
pure selection lives in `DAOlicious.Data` like the other plan rules; the page part is a
component, Home gets one line (ADR 0023). No new project, store or contract.

## Test strategy

- Unit tests `TodayGlanceTests` (today filter and order, look-ahead window, leftovers skipped).
- E2E (phone, in the serial `plan-leftovers.spec.ts` because it shares the week plan): plan a
  dish for today, see it on the card with its traffic light, tap it, card hidden while
  searching; plan meat three days ahead and see the reminder.

## Risks

- Other E2E specs that plan dishes for today make the card appear on `/` while they run;
  the card links are recipe links too, which is harmless for "first recipe link" selectors.

## Acceptance criteria

- With a dish planned today, the list shows it on top with the party's verdict; tap opens it.
- Fish/meat in the next three days for a histamine-sensitive party shows a reminder.
- Nothing planned: no card. Searching or filtering: no card.

## Out of scope

- Ticking a dish as cooked, adding to the diary from the card.
- Perishable hints on shopping list lines (`perishable-cook-day-on-list`).
