# Vote on tonight's dish (wish 31b)

- Status: done (PR "Vote together on tonight's dish (wish 31b)")
- Date: 2026-12-08
- Origin: automatic (developer agent), wish 31b `vote-dish`; design in
  [ADR 0050](../adr/0050-votes-on-tonights-dish.md) and
  [auto-2026-12-08-vote-design.md](auto-2026-12-08-vote-design.md) (31a)

## Problem and benefit
"What do we eat tonight?" is two questions: what everyone can eat (the traffic light for the
party answers it) and what everyone feels like. A short vote among dishes that already suit
the whole party settles the second without the person with the strictest diet having to
veto anything, and puts the result straight into the plan and from there onto the shopping
list.

## Alternatives considered
As in ADR 0050 (vote page, undecided plan entries, timed close, live updates, ranked votes:
all rejected there). For this stage:
- **"Wer wählt?" as radio chips inside the ballot form** instead of links: the pressed
  state of "Gewählt" would not follow the chip without script. Links (`/?waehlt=<id>`) keep
  it right with plain SSR.
- **Count ballots on every page view and end there:** a write on a read; ending happens in
  the ballot post (last missing ballot) or "Jetzt entscheiden".

## Fit (developer.md 4b)
1. **Flow and navigation:** the vote is a state of the existing "Today" card on the recipe
   list, right under "Today for" where the party is chosen. Offer when no dinner is planned
   and the party has two or more people, the ballot while it runs, the planned dish plus a
   collapsed "who picked what" afterwards. No new page, tab, header button or setting.
2. **Concepts:** the candidates come from "Fill the week"'s ranking and variety rules
   (`WeekFill.Ranked`, `MainsByDay`, `Recent`, extracted for both), the recipe list for a
   party is built once for both (`PlanCandidates`), who may vote for whom is the diary's
   rule (`DiaryAccess.Visible`), the result is a normal `PlannedMeal` with the vote's party
   key. Nothing parallel to the plan.
3. **Design system:** card, hairline rows, verdict badge, chips and buttons exist. Added
   the documented "Today card" entry with its soft-card variant (secondary buttons and
   chosen chips take the surface colour) in `docs/design/README.md`.
4. **Code architecture:** pure `VoteSuggest` and `VoteCount` in `Planning/` next to
   `WeekFill`; `DishVoteStore` as a household store in `HouseholdStores` (ADR 0036), listed
   in `DataFiles` and `deploy/restore-data.sh`; three form endpoints in `VoteEndpoints`
   (one line in `Program.cs`); the card's vote state is its own component `TodayVote`.
   Runtime reads stored flags, settings and files only (ADR 0001).

Nothing had to be restructured.

## Design
- **Data:** `dish-votes.json` in the household folder: `{ id, day, meal, partyKey,
  candidates, ballots: { personId: recipeId }, startedBy, startedAt, endedAt, winner }`.
  Votes of past days are left out of reads and dropped on the next write.
- **Start** (`POST /heute/wahl/starten`): party of "Today for" with two or more people, no
  dinner today and no open vote; candidates from `VoteSuggest` (Green first, Yellow fills
  up, never Red, nothing planned a week around today, varied main ingredients against
  yesterday, today and tomorrow and among each other). Fewer than two: notice on the card.
- **Ballot** (`POST /heute/wahl/stimme`): only for people of the vote's party this request
  may act for (`DiaryAccess`: own person plus people without an account; everyone without
  accounts). A new pick replaces the old one. The last missing ballot ends the vote.
- **Decide** (`POST /heute/wahl/entscheiden`, shown after the first ballot): most ballots,
  tie Green before Yellow then suggestion order; a candidate that is Red or gone for the
  party at that moment cannot win. Ending writes one `PlannedMeal` (dinner, the vote's party
  key). Ending twice is impossible (the store ends only open votes).
- **UI texts:** `Vote.*` keys and `Help.Vote.*` in all five locales.

## Test strategy
- Unit (`DishVoteTests`): suggestions (Green first, Yellow only fills up, never Red,
  recently planned and non-dinners left out, fewer than two give none, varied main
  ingredients, stable order), counting (majority, ties, Red/gone cannot win, outsiders'
  ballots ignored, no ballots no winner, completeness), store (round trip, recast, end once,
  replace an ended vote, past days dropped). `WeekFillTests` still pass after the extraction.
- E2E `vote.fresh.spec.ts` (phone, fresh household): start, pick for one person, the next
  voter is chosen, the second pick ends the vote and today's row shows the winner with the
  result; then "Jetzt entscheiden" after one pick; help answer present.

## Risks
- Nobody ends the vote: it lapses with the day.
- Stale screens: no live updates; a pick on an ended vote just shows the result.
- `DiaryAccess` is reused for voting: a later change of who may see a diary also changes who
  may vote for whom. That is intended (one rule for acting for others).

## Acceptance criteria
- With two people under "Today for" and no dinner today, the card offers "Gemeinsam
  wählen"; starting shows up to three suitable dishes, each person picks, the last pick or
  "Jetzt entscheiden" plans the winner for tonight, and the card shows who picked what.
- One-person parties never see the offer.

## Out of scope (next stages)
- Swapping a candidate through the week plan's pick mode (ADR 0050 decision 3) and "Link
  teilen" (decision 7): stage 31b· (proposed in the PR's "Ideas for later").
- Choosing another meal than dinner; guests voting (31c); push reminders (wish 30).
