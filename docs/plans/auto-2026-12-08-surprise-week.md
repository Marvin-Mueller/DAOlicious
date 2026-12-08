# Surprise me: fill the week from dishes everyone liked (wish 37b)

- Status: built (PR "Surprise me: fill the week from dishes everyone liked")
- Date: 2026-12-08
- Origin: automatic (developer agent), wish 37b; design and decisions in ADR 0057 and
  [auto-2026-12-08-surprise-design.md](auto-2026-12-08-surprise-design.md)

## Problem and benefit
"Woche füllen" plans green dinners that fit the party, but not dishes the household knows it
likes. With stars per person (ADR 0055) the app knows which dishes everyone of the party
liked; "Überrasch mich" plans the free evenings from those, so a week of known favourites is
one tap.

## Alternatives considered
All in ADR 0057 (own page, switch on "Woche füllen", stars mixed into the plain fill, random
picks per tap, the heart as pool, falling back to unrated dishes). This stage follows the
ADR without changes.

## Fit
- **Flow:** the same "Woche füllen" form on `/woche` gets a second, quieter submit button
  with its own hint; same endpoint, same redirect, same undo (the x per dish). No new page,
  tab, setting or navigation.
- **Concepts:** reuses "hat allen geschmeckt" (`RatingSummary.LikedByEveryone`), the
  "Vertragen?" answers and the party under "Today for". No new term or store.
- **Design system:** existing `btn--quiet`, `hint`, `Notice` and the star icon; one small
  layout rule (`.plan-fill__surprise`) so button and hint read as one pair.
- **Code architecture:** the pool is `WeekFillMode` (new file, pure) next to `WeekFill`;
  `WeekFill.Suggest` gets an optional mode and shares one ordering path
  (`WeekFill.Candidates`). Nothing in Domain, Data, ingest or the DB contract changes.

## Design
- `WeekFillMode.Plain` (Green only, seed = week) and `WeekFillMode.Liked(extras, party)`
  (Green or Yellow, liked by everyone of the party, no "nicht vertragen" by a party member,
  seed `geschmeckt|` + week). Candidates are ordered by category rank, then verdict (Green
  before Yellow), then the stable hash; everything after (recent weeks, variety, season)
  is shared.
- `POST /woche/fuellen` reads `modus=geschmeckt`, redirects with `&modus=geschmeckt`.
- `/woche` shows the button only when the mode can plan something (`CanPlan`); the recipe
  list is queried only when some dish has stars from everyone of the party.
- Notices: `PlanSurpriseNotice` ("{n} Gerichte eingeplant, die allen geschmeckt haben." plus
  "Die übrigen Abende sind noch frei." when evenings stay open; "Schon alles im Plan"
  otherwise). Help answer "Was macht „Überrasch mich“ im Wochenplan?". Texts in all five
  languages.

## Architecture
Runtime only, read-only, deterministic, no LLM, no network, no knowledge-base lookup
(CLAUDE.md, ADR 0001). Stars and answers come from `recipe-extras.json` already read by the
endpoint.

## Test strategy
- Unit `WeekFillSurpriseTests`: stars rule, tolerance answers (only party members count),
  Green before Yellow, never Red, category rank kept, recent weeks skipped with no fall
  back, stable per week and different from the plain fill, plain mode is the default and
  unchanged, `CanPlan`, form value parsing. Existing `WeekFillTests` unchanged and green.
- E2E `plan-surprise.fresh.spec.ts` (phone, fresh household): button hidden without stars,
  5 stars from the only party member, tap plans the dish with the notice, button hidden
  afterwards, no console error.

## Risks
- Households that never give stars never see the button (by design; help explains it).
- The page queries the recipe list once more when liked dishes exist (cheap, read-only).

## Acceptance criteria
As in the design plan: button only when a free liked dish exists; tap plans only such
dishes, Green first, varied and stable per week; open evenings stay free with a notice.

## Out of scope
Lunch, a surprise for one evening, guests voting or rating, the budget preference (not
built in "Woche füllen" yet; it will apply to both modes through `WeekFill.Candidates`).
