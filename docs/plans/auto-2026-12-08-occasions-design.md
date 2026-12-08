# Occasions and holiday menus: design (wish 33a)

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 33a
(`occasions-design`), direction 33 of [big-directions.md](big-directions.md#33-occasions-and-holiday-menus).
Decision: [ADR 0053](../adr/0053-occasion-menus-with-a-backward-timeline.md).
Mock-up: [`docs/design/mockups/occasions.js`](../design/mockups/occasions.js).

## Problem and benefit
Christmas, a birthday or Easter are the meals where an intolerance hurts most: several
courses, guests, cooking for hours, and the temptation to prepare things the day before,
which histamine-sensitive people often cannot eat. Today the household plans each course
as a separate dish and works out the timing in their head. A named menu with a timeline
counted back from the serving time, which respects what may be prepared ahead for this
party, turns that into a list to follow.

## Alternatives considered
- **An event entity with its own page:** ADR 0047 made the meal slot the dinner.
- **Occasion fields inside every plan entry:** name and serving time belong to the slot.
- **Guessing missing times, oven scheduling, preset holiday menus:** see ADR 0053,
  "Rejected alternatives".

## Fit (developer.md 4b)
1. **Flow and navigation:** occasions are planned where meals are planned: in a day's add
   sheet on `/woche` ("Anlass planen"), shown as a block in that day, found through one
   "Anlässe" line under the week's dates. The timeline opens as a sheet from the block,
   from the "Today" card on the day and as a day-before hint. No new page, tab, header
   button or settings section.
2. **Concepts:** an occasion is the meal slot of ADR 0047 with a name and a serving time,
   so guests, the menu suggestion (21c) and the occasion are one thing for the household.
   Courses are ordinary plan entries (with an optional course), so the shopping list,
   cooking mode, "Today" card and verdicts follow unchanged. "Ahead" reuses ADR 0042's
   storage rules instead of its own list; times come from the stored and own recipe times
   (#116); long waits from the same step parsing as the cooking mode's timers.
3. **Design system:** the soft card (as the "Today" card), list rows, verdict badge,
   standard sheet, form fields and `TimeInput` exist. New: a **timeline list** (time column
   plus text, grouped by "Am Vortag" / "Am Tag"), documented in `docs/design/README.md` and
   `/design` in 33b so the cooking mode or meal prep can reuse it.
4. **Code architecture:** pure `PrepTimeline` in `Planning/` next to `WeekFill` and the
   meal-prep hints; `OccasionStore` as a household store in `HouseholdStores`; the block
   (`PlanOccasion.razor`) and the sheet (`PlanTimelineSheet.razor`) as components, each one
   line in the week page; styles in `wwwroot/css/plan-occasion.css`. Runtime only.

Nothing had to be restructured; the 28-day planning limit gets one exception for the
slots of an occasion, named in the ADR.

## Design

### Data
- `plan-occasions.json` (household folder): `{ id, day, meal, name, serveAt, courseGaps:
  { main: 30, dessert: 45 } }`.
- `PlannedMeal.Course` (optional): `Starter`, `Main`, `Dessert`, `Side`.
- An occasion with no dishes left is kept until its day is over (the name stays as a
  placeholder); past occasions are dropped on the next write, like ended guest invites.

### Timeline rules (runtime, pure)
- Ready times: starter at `serveAt`, main `+ gaps.main`, dessert `+ gaps.main + gaps.dessert`;
  sides with the main.
- Start = ready − total time (stored total, else prep + cook). Missing: "Zeit fehlt" line
  with a link to the recipe's time fields, no clock entry.
- Long waits: `StepTimers` durations (also above 24 hours) and "über Nacht" / "am Vortag"
  (en/es forms), placed backwards from the course's start.
- Ahead: only what the recipe's steps say, or what ADR 0042's storage rows allow for the
  party; for histamine-active parties cooked dishes stay on the day, with the rule's hint.
- Output groups: "Zeit fehlt", "Am Vortag", "Am Tag", "Beim Essen"; sorted by time; no
  overlap handling.

### UI (draft wording, German; keys in `Locales/*.json` for all languages when built)
- Add sheet of a day: "Anlass planen" next to "Rezept"; the sheet asks for "Anlass"
  (suggestions Weihnachten, Geburtstag, Ostern, Brunch), "Tag" (up to a year ahead), "Essen
  um", slot (default dinner).
- Block: name, "Abendessen · 18:30 · Lena, Tom, Mia + 3", courses with label, verdict and
  time ("Zeit fehlt" where missing), "Ablauf" and "Menü vorschlagen" (21c).
- Timeline sheet: groups as above, a closing hint when the histamine rule kept something
  on the day, "Drucken".
- "Anlässe: Weihnachten · Do 24.12." under the week's dates; the day before, the "Today"
  card adds "Morgen: Weihnachten. Am Vortag: Rinderbraten marinieren."
- Help: one common question "Wie entsteht der Ablauf?".

## Architecture
- `Web/Planning/PrepTimeline.cs` (pure), `Web/Planning/OccasionStore.cs` (household store),
  endpoints in `OccasionEndpoints.cs` next to `MealPlanEndpoints` (create, change, delete;
  antiforgery). `MealPlanEndpoints.CanPlan` gains the occasion exception.
- No ingest change, no schema change, no new dependency, no network, verdict API untouched.
- `docs/architecture.md` lists `plan-occasions.json` in 33b.

## Stages
- **33b `occasions-menu`** (depends on 33a and `guests-menu`): everything above. E2E (phone,
  fresh household): create an occasion two months ahead, add three courses, open "Ablauf"
  and see the start times; a course without time shows "Zeit fehlt".
- Ships without ADR 0042's rule rows if those are not merged yet: then nothing is moved
  ahead except what recipes say.

## Test strategy
- Unit: `PrepTimeline` (ready times with gaps, start from total or prep + cook, missing
  time, waits over 24 hours and "über Nacht" placed on the day before, histamine party keeps
  cooked dishes on the day, sorting, sides with the main), `OccasionStore` (round trip, past
  dropped, one occasion per slot), `CanPlan` exception.
- E2E as in the stage; the two sheets in `sheets.spec.ts`.

## Risks
- **Bad stored times:** imported times are sometimes wrong; the timeline shows the time
  it used ("2 Std. 30 Min., fertig um 19:00") so a wrong one is easy to spot and fix with
  own times.
- **Phrase matching misses waits:** the timeline only knows what the steps say; the
  cooking mode's matching is the same, so fixes help both.
- **Too much on the week page:** the block replaces the separate dish rows of that slot,
  so the day does not get longer.

## Acceptance criteria
- ADR 0053 proposed, plan and mock-up in the repo, row 33b matches the stage.
- Mock-up rendered at 390 px in light and dark (block, timeline, create sheet) without
  horizontal scrolling or console errors.

## Out of scope
- Any product code (33b), oven or hob planning, shopping per occasion beyond the plan,
  cooking mode changes, preset holiday menus.
