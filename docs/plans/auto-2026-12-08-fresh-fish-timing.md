# Buy fish fresh: freshness-dependent ingredients in the week plan

Status: built · Date: 2026-12-08 · Origin: automatic (backlog `fresh-fish-timing`, idea run 2026-12-08, #152)

## Problem and benefit

Fish and meat gain histamine while they wait. With "fish and meat really fresh" on (the
default), the traffic light assumes exactly that freshness, so a fish dish planned for
Friday and bought with the big shop on Monday is rated more kindly than what ends up on
the plate. The week plan knows the cooking day and can say "buy it on the cooking day or
frozen" for parties with someone histamine-sensitive.

## Alternatives considered

- **New `perishable` trait in the knowledge base plus a contract change** (as the backlog
  entry suggested): not needed. The ingest already stores `freshness_dependent` per flag
  (from the SIGHI list, flags_json), which is exactly "histamine depends on freshness".
  Reusing it avoids a schema/contract change and a re-rating.
- **Changing the traffic light by weekday**: rejected; the verdict stays a property of the
  recipe and the profile (ADR 0001), the hint is advice.
- **Shopping list hint**: the list merges a week of dishes into lines without a cooking
  day; a per-line hint there needs the day in the shopping entry. Left for later.

## Design

- `DAOlicious.Data/FreshBuying.cs`: `FreshBuying.Items(recipe)` returns the display names of
  freshness-dependent flags (recipe order, no duplicates, at most three). It takes the
  recipe as read, before evaluation: with "really fresh" on, evaluation drops these flags.
- `WeekPlanPage`: for meals on a day after today whose party has someone with histamine
  active, `PlanFreshHint` shows "<names>: buy fresh on the cooking day or frozen, histamine
  builds up while it waits." Not on the second day of a leftovers pair (#153): that dish
  was cooked the day before.
- Shared quiet style with the leftovers hint: `wwwroot/css/plan-hints.css`, class
  `plan-hint` (renamed from the leftovers-only file of #153).
- Text `Plan.Fresh` in de, en, es, gsw-zh, gsw-be; ingredient names come localised from
  the stored flags.

## Architecture

Runtime only, reads stored flags and the profile settings; no lookup, no scoring, no
network, no new data (CLAUDE.md). Pure logic in `DAOlicious.Data` next to `MealPlan`.

## Tests

- Unit: `FreshBuyingTests` (only fresh-dependent flags in order, duplicates and blanks
  dropped, at most three, none).
- E2E (phone): `e2e/tests/plan-leftovers.spec.ts` plans chicken two days ahead and checks
  the hint (de-CH: "Pouletschenkel"), then removes it. The file runs serially, because
  both tests plan the same recipe on neighbouring days.

## Risks

Low; extra text only. Recipes rated before `freshness_dependent` existed show no hint.

## Acceptance criteria

- Chicken/fish later in the week for a histamine-sensitive party: hint with the names.
- Today, past days, the second day of a leftovers pair, lactose-only parties: no hint.

## Out of scope

- Shopping-list hint per line (needs the cooking day in entries).
- Planning reminders ("buy salmon today").
