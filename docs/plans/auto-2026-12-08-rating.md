# Stars and cook again (wish 35b)

- Status: built (PR "Stars per person and sort by stars")
- Date: 2026-12-08
- Origin: automatic (developer agent), wish 35b in `docs/automation/ideas.md`
- Design: [ADR 0055](../adr/0055-rating-per-person.md), [design plan](auto-2026-12-08-rating-design.md)

## Problem and benefit
The app knows what a person tolerates but not what they liked. One to five stars per person
make "what do we cook?" quicker and are the input of "Surprise me" (37), the monthly review
(32) and possibly the vote (31).

## Alternatives considered
All in ADR 0055 (separate "cook again?" switch, stars inside `TriedEntry`, household rating,
stars on list rows, a prompt after cooking). Building nothing new beyond the ADR.

## Fit
1. **Flow:** the existing "Vertragen?" section on the recipe page and on the cooking mode's
   last screen becomes "Wie war's?"; each person's row gets a star line under the tolerance
   answer. The list gets one option in the existing sort select. No new page, tab or button.
2. **Concepts:** stars sit in recipe extras next to `Tried` (backup, export and household
   folders need nothing new). The heart stays the household's favourite.
3. **Design system:** new building block "star row" (`<StarRow>`, `css/star-row.css`, icon
   `star`) in `docs/design/README.md` and `/design`, for 37 to reuse.
4. **Architecture:** one optional list on `RecipeExtras`, `RecipeExtrasStore.SetRating`, one
   form endpoint `POST /rezept/sterne` next to `/rezept/vertragen`, one `RecipeSort` value,
   pure `RatingSummary.For(ratings, party)` for every reader. No DB, ingest or contract change.

## Design
- `RatingEntry(PersonId, Stars 1–5, On)`; `RecipeExtras.Ratings` (null when empty, `IsEmpty`
  counts it). `SetRating(recipe, person, stars?, on)`: null, out of range or the same stars
  again clear; a new value replaces and moves the date.
- `POST /rezept/sterne` (antiforgery, `data-enhance`): known person, `stars` 0–5 (0 clears),
  redirect to `#vertragen` like the tolerance answer.
- `<StarRow>`: five 44 px submit buttons, `aria-pressed` on the chosen one, label
  "4 von 5 Sternen für Lena"; the chosen star posts 0. Words: 1–2 "lieber nicht wieder",
  3 "geht so", 4–5 "gern wieder", none "Wie hat es geschmeckt?".
- `RecipeTried`: rows for today's people, people who answered or rated; at the end of the
  cooking mode only today's people who still owe the yes/no or the stars (`TriedOpen.For`
  now takes the ratings). The edit sheet keeps tolerance and note; the stars are edited in
  place (deviation from the design plan: a second star control in the sheet would be two
  places for one answer).
- Sort `sterne` "Meiste Sterne": liked by everyone (all 4 or 5) first, then lowest stars of
  the party, then mean, then unrated recipes; ties as the default order. The verdict
  segment applies first.

## Test strategy
Unit (store, summary, words, sort, URL round trip), endpoint (stores, clears, unknown person,
out-of-range, antiforgery), cooking-mode asks until both answers are there, E2E
`stars.fresh.spec.ts` on the phone (tap fourth star, words, clear, cooking mode, sort).

## Risks
Stars confused with the traffic light: German words avoid "Bewertung", hints say the traffic
light stays the same, stars never sit next to the verdict.

## Acceptance criteria
Stars per person can be set and cleared on the recipe page and at the end of the cooking
mode, survive a restart, and "Meiste Sterne" orders as above; all texts in every locale.

## Out of scope
Stars on list rows, guests' stars, reminders, surprise me (37), monthly-review counts (32).
