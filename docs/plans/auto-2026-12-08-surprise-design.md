# Surprise me (design, wish 37a)

Status: designed · 2026-12-08 · origin: automatic (developer agent, wish 37a)
Decision: [ADR 0057](../adr/0057-surprise-me-fills-the-week-from-dishes-everyone-liked.md).
Mock-up: [`docs/design/mockups/surprise.js`](../design/mockups/surprise.js). Builds: 37b
`surprise-week` ([ideas.md](../automation/ideas.md)).

## Problem and benefit
"Woche füllen" plans green dinners that fit everyone, but it knows nothing about taste: it
can suggest a dish the whole table rated two stars last month. Since 35b every person can
give stars, and the household's best dishes are exactly the ones a tired evening needs.
"Überrasch mich" fills the open evenings from dishes everyone at the table liked and
tolerated, with the variety and stability "Woche füllen" already has.

Benefit: the week plan gets a one-tap "our good stuff" mode, the stars from 35b get a reason
to be given, and nothing about the traffic light changes.

## Alternatives considered
- **A page or tab of its own:** a second place to plan a week; rejected (ADR 0057).
- **A switch on "Woche füllen":** state for a one-tap action; two buttons need no state.
- **Stars inside the plain fill order:** ADR 0055 keeps taste an explicit choice; the
  plain mode stays about fit.
- **Random on every tap:** breaks determinism; the weekly seed gives a new mix per week.
- **The heart as the pool:** one per household, says nothing about this party.
- **Filling the rest with unrated dishes:** not what was asked; the plain button is right
  there.

## Fit (developer.md 4b)
- **Flow and navigation:** lives in the existing "Woche füllen" block on `/woche`, as a
  second, quieter button of the same form with one hint line. No new page, tab, header
  button or setting. The result is the same as after "Woche füllen": dishes in the plan,
  each removable with its x, the same notices area.
- **Concepts:** reuses "Today for" (the party), the stars and "liked by everyone" of ADR
  0055 (`RatingSummary`), the latest "Vertragen?" answer, the verdict and the whole
  `WeekFill` rule set (category ranks, recent weeks, variety, season, budget once 27b part 2
  lands). New is only the word "Überrasch mich" for the button; everything else uses the
  glossary words "Sterne" and "hat allen geschmeckt".
- **Design system:** the existing form block `.plan-fill` with `btn--secondary btn--block`
  and `.hint`; the new button is a `btn--quiet btn--block` (the quiet button style the
  design system already has), with the star icon from 35b. No new component or token.
- **Code architecture:** pure logic stays in `Web/Planning/WeekFill.cs` (a mode parameter
  and a pool function, no I/O), the endpoint passes the extras and the party it already
  resolves. Nothing in Domain, Data, ingest, the DB contract or the stores changes. The file
  stays under the size limit: the pool function goes into its own file
  `Web/Planning/WeekFillMode.cs`.

## Design

### UI (`/woche`, block "Woche füllen")
- Below the existing hint, only when the pool (ADR 0057 decision 2) has a recipe that is
  not planned this or last week and the week has an open evening:
  - button `Plan.Surprise` "Überrasch mich" (star icon, `btn--quiet btn--block`, 44 px),
    `name="mode" value="geschmeckt"`, `data-tour="plan-surprise"`;
  - hint `Plan.Surprise.Hint` "Nur Gerichte, denen alle 4 oder 5 Sterne gegeben haben,
    passend für {party}." (same party wording as the "Woche füllen" hint).
- Spacing: the mock-up showed the default gap above the quiet button and its hint as too
  loose; button and hint sit as one pair (`.plan-fill__surprise`, hint margin like the first
  hint), so the block reads as "Woche füllen" plus one quieter option, not two sections.
- After the tap the page redirects as today with `gefuellt=<n>&modus=geschmeckt`; notices:
  - `Plan.Surprised` (plural) "{0} Gerichte eingeplant, die allen geschmeckt haben.";
  - plus, when evenings stayed open, `Plan.Surprised.Rest` "Die übrigen Abende sind noch
    frei."
  - `Plan.Surprised.None` / `.Text` when nothing was free: "Schon alles im Plan" and
    "Alles, was allen geschmeckt hat, steht schon im Plan dieser oder der letzten Woche.".
- Texts in de, en, es, gsw-zh, gsw-be. A changelog fragment with `spot: /woche
  plan-surprise` (no tour: the hint line explains it), and a help answer in the week plan
  questions: "Was macht „Überrasch mich“?".

### Logic
- `WeekFillMode` (new file, pure): `Plain` (today's behaviour) and
  `Liked(IReadOnlyDictionary<string, RecipeExtras> extras, IReadOnlyList<PersonProfile> party)`.
  `Liked` keeps a recipe when `RatingSummary.For(extras[id].Ratings, party).LikedByEveryone`,
  no person of the party has a latest `TriedEntry` with `Tolerated == false`, and the verdict
  is Green or Yellow; it orders Green before Yellow and seeds the hash with `geschmeckt|`.
- `WeekFill.Suggest(..., WeekFillMode? mode = null)`: the candidate filter and the secondary
  order come from the mode; everything after the candidate list is unchanged. The endpoint
  queries the list without hiding Yellow for this mode (Red stays hidden).
- `WeekFillMode.Liked(...).Any(evaluated, plan, weekStart)` for the page, so the button only
  shows when it can plan something.

## Architecture
- Runtime only, read-only towards the recipe DB, no LLM, no network, no knowledge-base
  lookup, deterministic (CLAUDE.md, ADR 0001). Stars and tolerance answers come from
  `recipe-extras.json` in the household folder (ADR 0036) that the endpoint already reads.
- No new store, no DB or contract change, no change to `VerdictRule` or the stored flags.

## Test strategy
- Unit (`WeekFillTests`): the plain mode gives the same picks as before for a fixed set
  (regression); `Liked` picks only recipes every party member rated 4 or 5; a person without
  stars or with 3 stars excludes the dish; a latest "nicht vertragen" excludes it, an older
  one followed by "vertragen" does not; Green before Yellow; Red never; the variety and
  recent-week rules hold; the same inputs give the same picks; the two modes order
  differently for the same week.
- E2E (`plan-surprise.spec.ts`, phone profile, fresh household so the demo state of other
  specs does not move): without stars the button is not there; give 4 and 5 stars on two
  recipes for the whole party, open `/woche`, tap "Überrasch mich", the two dishes are in
  the plan and the notice says "Die übrigen Abende sind noch frei."; no console error.
- Accessibility gate (`a11y.spec.ts`) covers `/woche` already.

## Risks
- **Few rated dishes:** the button hides until something fits, so a household that never
  gives stars sees nothing new. The help answer and the hint name the stars as the source.
- **Yellow dishes:** allowed after Green; a party that changed settings since rating gets
  the substitutes on the list and in the cooking mode, as with any Yellow dish.
- **Budget (27b part 2) lands later:** the shared order code applies it to both modes; the
  37b PR checks which one is merged first and keeps one ordering code path.

## Acceptance criteria
- With at least one free dish everyone of the party rated 4 or 5 and tolerated, `/woche`
  shows "Überrasch mich" under "Woche füllen"; otherwise it does not.
- A tap plans only such dishes, Green first, none planned this or last week, varied like
  "Woche füllen", the same for the same week and inputs; open evenings beyond the pool stay
  free with a notice.
- No verdict, list order or other suggestion changes because of the stars.

## Out of scope
- Lunch or other meals (the fill plans dinners only, like today).
- A "surprise" for one evening from the day's sheet (an idea for later).
- Guests voting or rating (31c, 21b).

## Ideas for later
- **Surprise for one evening:** "Überrasch mich" in the day's "Rezept wählen" sheet for a
  single slot.
- **Dishes not cooked for a while first:** once `recipe-cooked-history` exists, the pool
  could prefer dishes last cooked long ago.
