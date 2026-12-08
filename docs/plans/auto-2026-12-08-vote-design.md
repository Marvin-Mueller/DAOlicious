# Vote on tonight's dish: design (wish 31a)

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 31a
(`vote-design`), direction 31 of [big-directions.md](big-directions.md#31-vote-on-tonights-dish).
Decision: [ADR 0050](../adr/0050-votes-on-tonights-dish.md).
Mock-up: [`docs/design/mockups/vote.js`](../design/mockups/vote.js).

## Problem and benefit
In a household with intolerances, "what do we eat tonight?" has two parts: what everyone
can eat, and what everyone feels like. The app answers the first (the traffic light for the
party); the second is still settled by calling across the flat or in a chat, often ending
with the same three dishes. A short vote among two or three dishes that already suit the
whole party makes the decision quick, fair to the person with the strictest diet (they
never have to veto), and puts the result straight into the plan and the shopping list.

## Alternatives considered
- **A vote page or tab:** splits "who eats" from the recipe list where "Today for" lives.
- **Undecided entries in `meal-plan.json`:** every plan reader would need to learn them.
- **Timed close, live updates, push:** a background job, a connection per phone or a VAPID
  key for a household-sized feature; a person ending the vote is enough, push waits for
  wish 30.
- **Ranked voting or vetoes:** too much for two to five people; Red never appears anyway.
- Details in ADR 0050, "Rejected alternatives".

## Fit (developer.md 4b)
1. **Flow and navigation:** the question "what tonight, for whom?" is asked on the recipe
   list, under "Today for", where the "Today" card already shows today's planned dishes.
   The vote is a state of that card: an offer when no dinner is planned and the party has
   two or more people, the ballot while it runs, the planned dish afterwards. No new page,
   tab, header button or settings section. The week plan is not touched; the result simply
   appears there.
2. **Concepts:** no second plan, no second suggestion logic, no second "who may act for
   whom" rule. The candidates come from `WeekFill`'s ranking and variety rules (extended to
   Yellow only to fill up), the result is a normal `PlannedMeal` with the party key of
   "Today for", swapping a candidate reuses the week plan's pick mode, and who may vote for
   whom is `DiaryAccess.Visible` (own person plus people without an account of their own).
   The party is the "Today for" party; guests counted only for amounts do not vote.
3. **Design system:** the card (`today-card`), list rows, verdict badge, chips and buttons
   exist. One addition: a chosen chip on a soft card (`accent-soft` background) loses its
   fill, so chips inside the card get the surface colour and an accent outline when
   chosen. 31b adds this as a documented card variant in `docs/design/README.md` and the
   `/design` catalogue, not as a page-only style.
4. **Code architecture:** pure `VoteSuggest` and `VoteResult` in `Planning/` next to
   `WeekFill` (no I/O, unit-tested); `DishVoteStore` as a household store in
   `HouseholdStores` (ADR 0036); three small form endpoints in a `VoteEndpoints` file next
   to `MealPlanEndpoints`; the card's vote state is its own component (`TodayVote.razor`)
   that `TodayCard` renders, so `TodayCard` stays small. Runtime only: stored flags,
   settings and files (ADR 0001).

Nothing had to be restructured: the card, the pick mode and the access rule carry it.

## Design

### Data
`dish-votes.json` in the household folder (ADR 0027), one record per vote:
`{ id, day, meal, partyKey, candidates: [recipeId], ballots: { personId: recipeId },
startedBy, startedAt, endedAt, winner }`. Votes of past days are filtered out of every read
and dropped on the next write. Listed in `DataFiles`, backup and export.

### Rules (runtime, pure)
- **Start:** allowed when the party has two or more people and the day and slot have no
  planned dish and no open vote. Candidates: `VoteSuggest.For(evaluated, extras, plan,
  today)` returns up to three: `WeekFill`'s Green dinners first, then Yellow to fill up,
  never Red, none planned in this or last week, varied main ingredients. Fewer than two
  suitable recipes: no offer ("Zu wenig passende Rezepte für eine Wahl").
- **Ballot:** one recipe per person of the party; a device may cast for the people
  `DiaryAccess.Visible` returns; a new pick replaces the old one.
- **End:** the last missing ballot, or "Jetzt entscheiden" (at least one ballot). Winner by
  count, then Green before Yellow, then suggestion order; a candidate that is Red for the
  party at that moment cannot win. Writes one `PlannedMeal(day, meal, winner, partyKey)`.
- **Swap:** the starter (or anyone without accounts) replaces a candidate through the pick
  mode; that candidate's ballots are cleared and their people show as "noch nicht gewählt".

### UI (draft wording, German; keys in `Locales/*.json` for all languages when built)
- **Offer:** "Heute Abend ist noch nichts geplant." with "Gemeinsam wählen".
- **Ballot:** "Abendessen für Lena, Tom und Mia. Die Stimmen bleiben bis zum Schluss
  verdeckt." "Wer wählt?" chips only when the device may vote for more than one person.
  Three rows (title, party's traffic light, time) with "Wählen" / "Gewählt" (pressed). Status
  line "Tom hat gewählt, Lena und Mia noch nicht." Actions "Jetzt entscheiden" (after the
  first ballot) and "Link teilen" (Web Share, copy as fallback). A row title opens the
  recipe (why yellow, substitutes) and comes back to the list.
- **Decided:** the planned dish as today's row, below a collapsed "Gewählt mit 2 von 3
  Stimmen, steht im Wochenplan." that opens who picked what; on a tie one more sentence
  ("Gleichstand, Grün gewinnt").
- **Help:** one common question "Wie funktioniert die Wahl?" with the rules above; a short
  tour step on "Gemeinsam wählen".

## Architecture
- `DAOlicious.Web/Planning/VoteSuggest.cs`, `VoteResult.cs` (pure), `DishVoteStore.cs`
  (household store through `JsonListFile`), `VoteEndpoints.cs` (start, swap via pick mode,
  cast, decide; antiforgery, party and access checks on the server).
- `Components/UI/TodayVote.razor` rendered by `TodayCard`; styles in
  `wwwroot/css/today-vote.css`.
- Nothing in ingest, no contract change, no new dependency, no network. The verdict API and
  the extension are untouched.
- `docs/architecture.md` gets `dish-votes.json` in the household file list with 31b.

## Stages
- **31b `vote-dish`:** everything above. E2E (phone, `*.fresh.spec.ts` with a fresh
  household of two people): start a vote, cast for both people on one device (no accounts),
  the second ballot ends the vote and today's row shows the winner; "Jetzt entscheiden"
  after one ballot; swap a candidate through the pick mode.
- **31c `vote-guests`** (new row for the idea agent, depends on 31b and `guests-invite`):
  the guest form of a meal with an open vote shows the candidates, the guest's ballot is
  keyed by the guest person's id (ADR 0047).

## Test strategy
- Unit: `VoteSuggest` (Green first, Yellow fills up, never Red, variety, recently planned
  left out, fewer than two gives none), `VoteResult` (majority, tie Green before Yellow, tie
  in order, Red cannot win, no ballots cannot end), access (own person, people without
  account, none for another account's person), `DishVoteStore` (round trip, past days
  dropped, one open vote per slot).
- E2E as in the stages; the card's buttons are tapped like a person, with no console error.

## Risks
- **Nobody ends the vote:** it lapses with the day; the offer comes back next time. The
  status line names who is missing, so the household can nudge in person.
- **Stale screens:** no live updates; a ballot on an ended vote is answered with the
  result instead of an error ("Schon entschieden: …").
- **Pressure on the person with the strictest diet:** Red never appears, Yellow shows its
  traffic light and "why", and Green wins a tie.
- **Card grows tall:** three rows plus actions; the offer and the decided state stay short.

## Acceptance criteria
- ADR 0050 proposed, plan and mock-up in the repo, rows 31b and the new 31c match the
  stages.
- Mock-up rendered at 390 px in light and dark (offer, ballot, voted, decided) without
  horizontal scrolling or console errors.

## Out of scope
- Any product code (31b, 31c).
- Push reminders to vote (wish 30), votes for other days than today, votes across
  households, ranked or weighted voting.
