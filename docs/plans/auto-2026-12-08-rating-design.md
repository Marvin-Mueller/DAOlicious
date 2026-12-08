# Rating per person: design (wish 35a)

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 35a
(`rating-design`), direction 35 of [big-directions.md](big-directions.md#35-rating-per-person).
Decision: [ADR 0055](../adr/0055-rating-per-person.md).
Mock-up: [`docs/design/mockups/rating.js`](../design/mockups/rating.js).

## Problem and benefit
The app knows what a person tolerates, but not what they liked. A household that cooks
around intolerances cooks the same safe dishes again and again; knowing which of them
everyone enjoyed is what makes "what do we cook?" quick, and it is the input "Surprise me"
(37), the monthly review (32) and possibly the vote (31) need. Today the only signal is the
household's heart, which says nothing per person.

## Alternatives considered
- Stars plus a separate "cook again?" switch, a yes/no only, stars inside `TriedEntry`, a
  household rating, stars on every list row, ratings in the default order, a prompt after
  cooking: all rejected in ADR 0055 with reasons.

## Fit (developer.md 4b)
1. **Flow and navigation:** the stars are asked in the existing "Vertragen?" section on the
   recipe page and on the cooking mode's last screen, which becomes "Wie war's?"; one row
   per person carries both answers. The only list change is one sort option in the
   existing filter sheet. No new page, tab, header button or settings section.
2. **Concepts:** stars are a person's taste, the same axis as dislikes (ADR 0006), never
   the traffic light. They live in recipe extras next to the tolerance answers, so backup,
   export and household folders need nothing new. The heart stays the household's
   favourite; stars are per person. "Cook again?" is not a second concept: it is the
   meaning of the stars, written in words.
3. **Design system:** new building block "star row" (five 44 px buttons with `aria-pressed`,
   words beside them) and a `star` icon, added to `docs/design/README.md` and `/design`
   in 35b so 37 reuses them. Glossary row "Sterne, „hat geschmeckt“" added in this PR
   ("Bewertung" stays the traffic light).
4. **Code architecture:** one optional list on `RecipeExtras`, one store method, one form
   endpoint next to `/rezept/vertragen`, one `RecipeSort` value with a pure ordering
   function (`StarOrder`, testable without I/O) in `Recipes/`. No DB, no ingest, no
   contract change (ADR 0001 untouched).

## Design
- **Data:** `RatingEntry(string PersonId, int Stars, DateOnly On)` (1–5), list
  `RecipeExtras.Ratings` (null when empty, `IsEmpty` updated). `RecipeExtrasStore.SetRating
  (recipeId, personId, int? stars)`: null or the same stars again removes the entry;
  person deletion removes ratings with the tried entries.
- **Endpoint:** `POST /rezept/sterne` (antiforgery, `data-enhance`, same pattern as
  `/rezept/vertragen`), validates the person is in the household and 1 ≤ stars ≤ 5.
- **UI:** `RecipeTried.razor` gets the star row per person (component `<StarRow>`) under
  the tolerance answer; on rows without a tolerance answer the Ja/Nein buttons stay first
  and the stars come below them (the mock-up shows them above; 35b puts the question that
  matters for health first). The edit sheet shows tolerance, stars and note. Heading and
  hint texts change in all locales.
- **List:** `sort=sterne`, label "Meiste Sterne", hint "Zuerst, was allen am Tisch 4 oder
  5 Sterne wert war." Order: all of the party ≥ 4 first, then lowest stars of the party,
  then mean, then unrated in the default order; the verdict segment applies first.

## Architecture
Runtime only, reading the household's JSON store; nothing at ingest. Taste never reaches
`VerdictRule` or the "why". Readers in later stages (37, 32, 31) use a pure helper
`RatingSummary.For(ratings, party)` instead of reading the list themselves.

## Test strategy (for 35b)
- Unit: `SetRating` (add, replace with new date, clear, same stars clears, bounds), JSON
  round trip with and without `Ratings`, `IsEmpty`, `StarOrder` (everyone ≥ 4 first, one
  person missing = not "everyone", ties, unrated last, Red stays out).
- Endpoint: antiforgery, unknown person, out-of-range stars.
- E2E (phone profile): tap the fourth star for a person on the recipe page, the row shows
  four filled stars and "gern wieder", scroll position kept; tap it again clears; the same
  on the cooking mode's last screen; sort "Meiste Sterne" puts the rated recipe first.
- Locales: all new keys in de, en, es, gsw-zh, gsw-be; glossary words.

## Risks
- People confuse stars with the traffic light: German words avoid "Bewertung", the hint
  says the traffic light stays the same, and stars never sit next to the verdict badge.
- A bigger section on the recipe page: rows stay compact, the stars are one line.

## Acceptance criteria
- ADR 0055 merged, plan and mock-up in the repo, glossary row added, big-directions.md
  records the decision; 35b can be built without new design questions.

## Out of scope
Code (35b), stars on list rows, ratings by guests, a rating reminder, averages across
households.
