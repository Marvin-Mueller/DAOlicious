# Your month: monthly review card (wish 32b)

Status: built · 2026-12-08 · origin: automatic (developer agent), wish 32b (`month-review`).
Design: [auto-2026-12-08-month-review-design.md](auto-2026-12-08-month-review-design.md),
[ADR 0052](../adr/0052-monthly-review-counts-stored-data.md). Stacked on the design PR (32a).

## Problem and benefit
A household with intolerances wants to look back at a month without inference: how much
was cooked, what was new, what went well. The data is already stored (plan, "Tolerated
it?", favourites, diary); it only needs counting in one calm place.

## Alternatives considered
See ADR 0052 (insights, streaks, push, household-wide review, server images: rejected).
For "newly tried" the design wanted "first answer in the month"; the extras keep only each
person's latest answer, so a recipe counts as new when the answer falls in the month and the
person's diary has no meal of it before the month. No second history store.

## Fit
1. **Flow:** a card on the person's diary (`/tagebuch`), above the phase card, opened by
   "Monatsrückblick" next to the doctor report, and by itself in the first seven days of a
   month for the month just ended when something is stored. No new page, tab or setting.
2. **Concepts:** the diary's person switcher and access rule (`DiaryAccess`), the plan's
   party keys resolved like everywhere (`AudienceResolver`), leftovers through `CookOnce`,
   complaints counted like the doctor report. Only addition: `RecipeExtras.FavoriteSince`.
3. **Design system:** surface card, `icon-btn`, sheet, buttons exist. New building block
   "number row" (`dl.number-row`, `css/number-row.css`) in `docs/design/README.md` and the
   `/design` catalogue for later totals.
4. **Architecture:** pure `MonthReview` in `Web/Diary/` (no I/O, no clock), the card as its
   own component `DiaryMonthCard.razor` that reads the stores itself, so the diary page gets
   two lines. Runtime only: stored files, no network, no LLM (ADR 0001).

## Design
- `MonthReview.For(person, month, today, MonthSources)` returns `MonthSummary` (cooked,
  newly tried, new favourites, tolerated and not tolerated titles, meals, of those from the
  collection, complaints); `Share` is the `MonthShare` without health data.
- `MonthReview.Shown` clamps `?monat=yyyy-MM` between the earliest stored month and the
  current one; without it, the previous month during days 1 to 7.
- `MealPlanStore.KeepDays` 28 → 62, so the whole previous month is still in the plan.
- Share: "Teilen" opens a sheet; "Als Bild teilen" draws a hidden copy (name, month, the
  three counts, tolerated titles) with `js/card-image.js`. Complaints and "not tolerated"
  are never in that copy.
- Help: question "Was zählt der Monatsrückblick?". Texts in de, en, es, gsw-zh, gsw-be.

## Test strategy
Unit (`MonthReviewTests`): party, leftovers once, today not cooked, new only without an
earlier meal, deleted and gone recipes skipped, favourites without a day never new, person
filter, empty month, share model has no health fields, clamping, earliest month, parse.
`FavoriteSinceTests`: day set once, kept, cleared. Page tests: card on demand with counts and
an image copy without complaints; closed without a month. E2E `diary-month.spec.ts` (phone
and desktop): tap "Monatsrückblick", counts, share sheet opens and closes, no page errors.

## Risks
- "Gekocht" means planned; the source line says so.
- Plan file keeps two months instead of four weeks (a few dozen small rows more).

## Acceptance criteria
Card with counts for a month with data, quiet hint for an empty month, arrows within the
stored range, share image without complaints, light and dark at 390 px without horizontal
scrolling.

## Out of scope
Push or e-mail, year reviews, comparisons between months or people, a stored "cooked" mark.
