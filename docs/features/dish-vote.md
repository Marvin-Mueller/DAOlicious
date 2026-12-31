# Vote on tonight's dish: a short-lived ballot in the "Today" card that writes one plan entry

> How the feature works and why. Formerly ADR 0050 (2026-12-08), then a plan; kept as a feature
> description since the feature is live (31b, 31c and the swap and share follow-up). Mock-up
> of the design stage: [`docs/design/mockups/vote.js`](../design/mockups/vote.js).

## Context
Wish 31 (decided 2026-12-08, [big-directions.md](../plans/big-directions.md#31-vote-on-tonights-dish)):
everyone in the party picks from two or three suitable suggestions, each on their own phone,
and the winner goes into the week plan. What exists today:

- "Today for" (ADR 0006) sets the party; its strictest verdict rates every recipe for it.
- The recipe list shows the "Today" card (`TodayCard`, `TodayGlance`): today's planned
  dishes with the party's traffic light, hidden when there is nothing to say.
- "Fill the week" (`WeekFill`) already picks varied green dinners for a party from stored
  flags only: not planned this or last week, main dishes first, no main ingredient twice in
  a row.
- The week plan (`meal-plan.json`, `PlannedMeal`) holds a dish per day and slot with its
  party key; the week plan has a pick mode (a day's "+ Abendessen" or its "⋯", `/week/choose`, notice on the list,
  "Für heute planen" on the recipe page, `Plan.PickFor`).
- Accounts (ADR 0015) may be linked to a person (`Account.ProfileId`). The diary already
  decides who may act for whom (`DiaryAccess`: one's own person and the people
  without an account of their own; a diary kept private stays hidden, but its person can
  still be picked for here).
- There is no live connection to the browser (Blazor SSR) and no push yet (wish 30).

Open questions: where a vote starts and shows, what it stores, who may vote for whom, when
it ends and how a tie is broken, all without a new tab, a second plan or a background job.

## How it works
1. **A vote is for one meal: today's dinner.** It names a day and a `MealSlot` (dinner; choosing
   another slot is not built) and the party key of "Today for"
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
   ("Mit Anpassung" before "Ungeprüft", ADR 0074)
   are left. Never Red. A dish somebody probably dislikes comes
   after all others, then variety decides (no main ingredient twice), then main dishes come before
   soups and salads: a soup is offered before a main dish that repeats a main ingredient. Among equally good dishes each person's learned taste gets a
   candidate in turn and the last one is something new
   ([learned taste](../plans/learned-taste.md)). The person who
   started the vote (anyone, when it was started without accounts) can swap any candidate
   while it runs ("Tauschen" on its row, `VoteSwap`): a pick mode like the week plan's
   (cookie `dao-wahl-tausch`, one hour; it ends the week's pick mode and the other way
   round). The list says "Wähle ein Gericht für die Wahl statt …"; the recipe page offers
   "Zur Wahl" instead of "Für … planen", or says why the dish cannot go up (already a
   candidate, or not Green or Yellow for the vote's party). Swapping replaces the candidate
   in place and clears its ballots. The verdict of each candidate is computed when shown, from stored flags and
   the party's settings (ADR 0001); a candidate that turns Red because a setting changed
   is shown struck through as "passt nicht mehr" and cannot win.
4. **Ballots per person, cast by them or for people without an account.** A ballot is one
   person's pick. A device may cast ballots for the people of the party that
   `DiaryAccess.MayActFor` returns for it: a signed-in account votes as its own person and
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
   `MealPlanStore`, exactly as if it had been planned on `/week`; shopping list, cooking
   mode and the "Today" card follow from there. A vote nobody ended lapses with its day:
   it is out of every read of a running vote once the day is over.
   No background job, no scheduled close.
6. **Stored in its own small household file.** `dish-votes.json` in the household folder
   (ADR 0027, ADR 0036), built through `HouseholdStores` like every household store:
   `{ id, day, meal, partyKey, candidates: [recipeId], ballots: { personId: recipeId },
   startedBy (account id or null), startedAt, endedAt, winner }`. A vote counts
   on its day only; past ones stay as long as the plan of that day (62 days) and only teach the
   app what each person likes ([learned taste](../plans/learned-taste.md)); nothing about health.
   Older ones go at start-up and when the week plan is shown, also when nobody votes any more.
   A ballot goes with its person: when a guest withdraws or is deleted after the meal, or a person
   is deleted, their picks leave every vote in the same step. Part of backup and export like the other
   household files. `meal-plan.json` keeps its shape (several places read it).
7. **No live updates, no push.** Other phones see the current state when they open or
   refresh the recipe list. Under the ballot, "Link teilen" sends the recipe
   list's address with the existing share pattern (Web Share, copy as fallback,
   `[data-share-from]`); it opens the same card for anyone signed in to the household. The
   link carries nothing about the vote. A reminder push waits for wish 30 and its VAPID
   key (needs the maintainer).
8. **Guests vote later.** Once guest invitations exist ([features/guests.md](guests.md), wish 21b), the guest form
   of a meal with an open vote may show the same candidates; that is its own stage (31c)
   and adds nothing to this file format but ballots keyed by the guest person's id.
   *Built in 31c (2026-12-08):* the vote keeps the household's party key; the guests who
   answered the invitation of that day and meal are added to its party whenever it is read
   (`VoteGuests`), so their settings choose and rate the candidates and a guest who
   withdraws drops out without a write. Guests pick only on their own invitation page
   (titles and their own traffic light, no recipe link, nothing about the household's
   people); the household's devices never pick for them. The planned winner gets the
   guests at its table the same way as a dish planned before they answered
   (`GuestHost.Seat`, [features/guests.md](guests.md) decision 4).

## Consequences
- One new pure helper (`VoteSuggest`, unit-tested with `WeekFill`'s fixtures), one new
  household store, small form endpoints (start, cast, decide, swap) with antiforgery, and one new state of the `TodayCard`. No new dependency, no network, no
  LLM; the vote never changes a verdict.
- The "Today" card is shown in one more case (no dinner today and a party of two or
  more); it stays hidden for one-person parties.
- `docs/architecture.md` lists `dish-votes.json` with the other household files; the household isolation tests (17d) cover it.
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
