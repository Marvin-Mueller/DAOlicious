# Vote on tonight's dish: a short-lived ballot in the "Today" card that writes one plan entry

> Feature design, formerly ADR 0050 (2026-12-08). Open stages are in [`ideas.md`](../automation/ideas.md); once the feature is live, this plan is deleted and what lasts moves to `docs/features/`.

## Context
Wish 31 (Marvin, 2026-12-08, [big-directions.md](../plans/big-directions.md#31-vote-on-tonights-dish)):
everyone in the party picks from two or three suitable suggestions, each on their own phone,
and the winner goes into the week plan. What exists today:

- "Today for" (ADR 0006) sets the party; its strictest verdict rates every recipe for it.
- The recipe list shows the "Today" card (`TodayCard`, `TodayGlance`): today's planned
  dishes with the party's traffic light, hidden when there is nothing to say.
- "Fill the week" (`WeekFill`) already picks varied green dinners for a party from stored
  flags only: not planned this or last week, main dishes first, no main ingredient twice in
  a row.
- The week plan (`meal-plan.json`, `PlannedMeal`) holds a dish per day and slot with its
  party key; the week plan's "+" has a pick mode (`/woche/waehlen`, notice on the list,
  "Für heute planen" on the recipe page, `Plan.PickFor`).
- Accounts (ADR 0015) may be linked to a person (`Account.ProfileId`). The diary already
  decides who may act for whom (`DiaryAccess.Visible`: one's own person and the people
  without an account of their own).
- There is no live connection to the browser (Blazor SSR) and no push yet (wish 30).

Open questions: where a vote starts and shows, what it stores, who may vote for whom, when
it ends and how a tie is broken, all without a new tab, a second plan or a background job.

## Design
1. **A vote is for one meal: today's dinner.** It names a day and a `MealSlot` (dinner by
   default; the slot can be chosen like on the week plan) and the party key of "Today for"
   at the moment it starts. At most one open vote per day and slot per household.
2. **It lives in the "Today" card.** When the party has at least two people and no dinner
   is planned for today, the card shows "Heute Abend ist noch nichts geplant" with
   "Gemeinsam wählen". An open vote replaces that line with the ballot: the candidates as
   rows (title, the party's traffic light, time), one "Meine Wahl" button per row, and
   "2 von 3 haben gewählt". No new page, tab or header button; the card already sits under
   "Today for" on the recipe list, which is where the party is chosen.
3. **Candidates: three, Green before Yellow, for the whole party.** A pure `VoteSuggest`
   next to `WeekFill` in `Planning/` reuses `WeekFill`'s ranking and variety rules (dinner
   categories, not planned in this or last week, no shared main ingredient with the day
   before or after) and fills up with Yellow recipes only when fewer than three Green ones
   are left. Never Red. The starter can swap any candidate before or during the vote with
   the week plan's pick mode (the notice says "Für die Abstimmung wählen"; the recipe page
   offers "Zur Abstimmung" instead of "Für … planen"); swapping clears that candidate's
   ballots. The verdict of each candidate is computed when shown, from stored flags and
   the party's settings (ADR 0001); a candidate that turns Red because a setting changed
   is shown struck through as "passt nicht mehr" and cannot win.
4. **Ballots per person, with the diary's rule for who may cast them.** A ballot is one
   person's pick. A device may cast ballots for the people of the party that
   `DiaryAccess.Visible` returns for it: a signed-in account votes as its own person and
   for party members who have no account of their own (a child, a partner without a
   phone); without accounts (shared site password) every party member can be picked on
   any device ("Wer wählt?" chips). A person can change their pick until the vote ends.
   Who has voted is shown by first name; what each person picked stays hidden until the
   vote ends, so nobody follows the first vote.
5. **It ends on a person's action, never by a timer.** The vote ends when the last party
   member casts a ballot, or when anyone taps "Jetzt entscheiden" (shown once at least one
   ballot exists). Winner: most ballots; on a tie Green before Yellow, then the candidate's
   order in the suggestion (stable, explained in one line: "Gleichstand, Grün gewinnt").
   Ending writes one normal `PlannedMeal` (day, slot, recipe, the vote's party key) through
   `MealPlanStore`, exactly as if it had been planned on `/woche`; shopping list, cooking
   mode and the "Today" card follow from there. A vote nobody ended lapses with its day:
   it is filtered out of every read once the day is over and removed by the next write.
   No background job, no scheduled close.
6. **Stored in its own small household file.** `dish-votes.json` in the household folder
   (ADR 0027, ADR 0036), built through `HouseholdStores` like every household store:
   `{ id, day, meal, partyKey, candidates: [recipeId], ballots: { personId: recipeId },
   startedBy (account id or null), startedAt, endedAt, winner }`. Only open votes and those
   of today are kept; nothing about health. Part of backup and export like the other
   household files. `meal-plan.json` keeps its shape (several places read it).
7. **No live updates, no push.** Other phones see the current state when they open or
   refresh the recipe list. The starter can send the link with the existing share pattern
   ("Link teilen", Web Share, copy as fallback) to the recipe list; it opens the same card
   for anyone signed in to the household. A reminder push waits for wish 30 and its VAPID
   key (needs Marvin).
8. **Guests vote later.** Once guest invitations exist ([features/guests.md](../features/guests.md), wish 21b), the guest form
   of a meal with an open vote may show the same candidates; that is its own stage (31c)
   and adds nothing to this file format but ballots keyed by the guest person's id.
   *Built in 31c (2026-12-08):* the vote keeps the household's party key; the guests who
   answered the invitation of that day and meal are added to its party whenever it is read
   (`VoteGuests`), so their settings choose and rate the candidates and a guest who
   withdraws drops out without a write. Guests pick only on their own invitation page
   (titles and their own traffic light, no recipe link, nothing about the household's
   people); the household's devices never pick for them. The planned winner gets the
   guests at its table the same way as a dish planned before they answered
   (`GuestHost.Seat`, [features/guests.md](../features/guests.md) decision 4).

## Consequences
- One new pure helper (`VoteSuggest`, unit-tested with `WeekFill`'s fixtures), one new
  household store, three small form endpoints (start or swap, cast, decide) with
  antiforgery, and one new state of the `TodayCard`. No new dependency, no network, no
  LLM; the vote never changes a verdict.
- The "Today" card is shown in one more case (no dinner today and a party of two or
  more); it stays hidden for one-person parties.
- `docs/architecture.md` lists `dish-votes.json` with the other household files when stage
  31b builds it; the household isolation tests (17d) cover it.
- The pick mode gets a second purpose; its notice and the recipe page's action read the
  mode instead of assuming the week plan.

## Rejected alternatives
- **A vote page or tab:** the party is chosen on the recipe list; a second place to choose
  "who eats" would split that.
- **Votes inside `meal-plan.json` as a tentative entry with several recipes:** every reader
  of the plan (shopping list, cooking mode, "Today", week view) would have to learn about
  undecided entries.
- **Closing at a fixed time:** needs a background job or a write on a read; an open vote
  that nobody ends simply lapses, and "Jetzt entscheiden" covers the impatient.
- **Live updates through a connection or polling:** cost on the single Fly machine for a
  household-sized feature; refreshing is enough.
- **Ranked or weighted voting, vetoes:** a household of two to five people needs a simple
  majority; the traffic light already removes what someone cannot eat.
- **Public or open ballots while running:** the first vote would sway the rest.

## Design stage plan

From the design stage (Vote on tonight's dish: design (wish 31a)).

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 31a
(`vote-design`), direction 31 of [big-directions.md](big-directions.md#31-vote-on-tonights-dish).
Decision: [plans/dish-vote.md](#design).
Mock-up: [`docs/design/mockups/vote.js`](../design/mockups/vote.js).

### Problem and benefit
In a household with intolerances, "what do we eat tonight?" has two parts: what everyone
can eat, and what everyone feels like. The app answers the first (the traffic light for the
party); the second is still settled by calling across the flat or in a chat, often ending
with the same three dishes. A short vote among two or three dishes that already suit the
whole party makes the decision quick, fair to the person with the strictest diet (they
never have to veto), and puts the result straight into the plan and the shopping list.

### Alternatives considered
- **A vote page or tab:** splits "who eats" from the recipe list where "Today for" lives.
- **Undecided entries in `meal-plan.json`:** every plan reader would need to learn them.
- **Timed close, live updates, push:** a background job, a connection per phone or a VAPID
  key for a household-sized feature; a person ending the vote is enough, push waits for
  wish 30.
- **Ranked voting or vetoes:** too much for two to five people; Red never appears anyway.
- Details in [plans/dish-vote.md](#design), "Rejected alternatives".

### Fit (developer.md 4b)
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

### Design

#### Data
`dish-votes.json` in the household folder (ADR 0027), one record per vote:
`{ id, day, meal, partyKey, candidates: [recipeId], ballots: { personId: recipeId },
startedBy, startedAt, endedAt, winner }`. Votes of past days are filtered out of every read
and dropped on the next write. Listed in `DataFiles`, backup and export.

#### Rules (runtime, pure)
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

#### UI (draft wording, German; keys in `Locales/*.json` for all languages when built)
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

### Architecture
- `DAOlicious.Web/Planning/VoteSuggest.cs`, `VoteResult.cs` (pure), `DishVoteStore.cs`
  (household store through `JsonListFile`), `VoteEndpoints.cs` (start, swap via pick mode,
  cast, decide; antiforgery, party and access checks on the server).
- `Components/UI/TodayVote.razor` rendered by `TodayCard`; styles in
  `wwwroot/css/today-vote.css`.
- Nothing in ingest, no contract change, no new dependency, no network. The verdict API and
  the extension are untouched.
- `docs/architecture.md` gets `dish-votes.json` in the household file list with 31b.

### Stages
- **31b `vote-dish`:** everything above. E2E (phone, `*.fresh.spec.ts` with a fresh
  household of two people): start a vote, cast for both people on one device (no accounts),
  the second ballot ends the vote and today's row shows the winner; "Jetzt entscheiden"
  after one ballot; swap a candidate through the pick mode.
- **31c `vote-guests`** (new row for the idea agent, depends on 31b and `guests-invite`):
  the guest form of a meal with an open vote shows the candidates, the guest's ballot is
  keyed by the guest person's id ([features/guests.md](../features/guests.md)).

### Test strategy
- Unit: `VoteSuggest` (Green first, Yellow fills up, never Red, variety, recently planned
  left out, fewer than two gives none), `VoteResult` (majority, tie Green before Yellow, tie
  in order, Red cannot win, no ballots cannot end), access (own person, people without
  account, none for another account's person), `DishVoteStore` (round trip, past days
  dropped, one open vote per slot).
- E2E as in the stages; the card's buttons are tapped like a person, with no console error.

### Risks
- **Nobody ends the vote:** it lapses with the day; the offer comes back next time. The
  status line names who is missing, so the household can nudge in person.
- **Stale screens:** no live updates; a ballot on an ended vote is answered with the
  result instead of an error ("Schon entschieden: …").
- **Pressure on the person with the strictest diet:** Red never appears, Yellow shows its
  traffic light and "why", and Green wins a tie.
- **Card grows tall:** three rows plus actions; the offer and the decided state stay short.

### Acceptance criteria
- [plans/dish-vote.md](#design) proposed, plan and mock-up in the repo, rows 31b and the new 31c match the
  stages.
- Mock-up rendered at 390 px in light and dark (offer, ballot, voted, decided) without
  horizontal scrolling or console errors.

### Out of scope
- Any product code (31b, 31c).
- Push reminders to vote (wish 30), votes for other days than today, votes across
  households, ranked or weighted voting.
