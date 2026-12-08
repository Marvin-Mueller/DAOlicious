# Occasion menus with a prep timeline (wish 33b, stage 1)

Status: built · 2026-12-08 · origin: automatic (developer agent), wish 33b
(`occasions-menu`). Design: [ADR 0053](../adr/0053-occasion-menus-with-a-backward-timeline.md),
[plan 33a](auto-2026-12-08-occasions-design.md).

## Problem and benefit
Christmas, a birthday or Easter mean several courses, guests and hours of cooking. Today the
household plans each course as a separate dish and works out the timing in their head. A
named meal with a serving time, whose dishes show as courses, and a timeline counted back
from that time turn it into a list to follow.

## Alternatives considered
- **Everything of ADR 0053 in one PR** (a year ahead, Today card, storage-rule "ahead"):
  too much for one reviewable step; this stage ships the core the rest builds on.
- **A stored `Course` on every plan entry** (ADR 0053 point 1): the guest menu (21c)
  already reads the course from the recipe's categories (own categories count), and a
  second source would disagree with it. The course is derived the same way
  (`GuestMenu.CourseOf`); a stored override only comes when a household needs one. ADR 0053
  gets an amendment.

## Fit (developer.md 4b)
1. **Flow and navigation:** on `/woche`, where meals are planned: "Anlass" sits in a day's
   actions next to "Rezept" and "Gäste einladen", the occasion block at the top of its day,
   "Ablauf" opens a sheet from the block. No new page, tab, header button or settings
   section.
2. **Concepts:** an occasion is the meal slot of ADR 0047 with a name and time; its dishes
   stay ordinary plan entries (shopping list, cooking mode, verdicts unchanged), the guest
   strip and "Menu for everyone" keep working on the same slot. Courses come from the same
   categories as the guest menu; times from the stored and own recipe times (#116).
3. **Design system:** standard sheet, segmented radio, form fields, Notice and a quiet
   block like the guest strip (sunken fill, plus an accent edge so the named meal reads as
   the day's highlight). New: the **timeline list** (`ol.timeline`), documented in
   `docs/design/README.md` and on `/design`.
4. **Code architecture:** `OccasionStore` is a household store in `HouseholdStores`
   (`plan-occasions.json`, in `DataFiles`, backup and restore script), the pure
   `PrepTimeline` and `OccasionView` live in `Planning/`, routes in `OccasionEndpoints`
   next to the budget routes, UI in `PlanOccasion.razor` and `PlanTimelineSheet.razor`,
   styles in `css/plan-occasion.css`. Runtime only, no ingest or schema change.

## Design
- `plan-occasions.json`: `{ id, day, meal, name, serveAt, mainGap, dessertGap }`; one per
  day and slot; past ones dropped on the next write; names trimmed and cut at 60.
- `PrepTimeline.For`: the first course present is ready at the serving time, the main
  course `mainGap` (30) later, the dessert `dessertGap` (45) after the main course; each
  dish starts its total time (stored total, else prep + cook) before. Dishes without a
  time go to "Zeit fehlt" with a link to the recipe's time fields. Steps saying "über
  Nacht", "am Vortag" (en/es forms too) go to "Am Vortag" as written, without a clock
  time. Groups: Am Vortag, Am Tag, Beim Essen (starts after serving).
- The dish rows of the slot show their course ("Vorspeise") instead of the meal name.
- Help: one common question "Wie entsteht der Ablauf eines Anlasses?".

## Test strategy
- Unit (`OccasionTests`): store round trip, one per slot, rename in place, empty names and
  past days refused, past ones dropped, file in `DataFiles`; ready times with gaps, main
  first without a starter, no time no guess, day-before phrases in de/en/es, ordinary
  waits stay, course from categories, the view takes only the slot's dishes.
- E2E (`plan-occasion.fresh.spec.ts`, phone, fresh household): name a dinner, see the block
  and the course label, open and close "Ablauf", remove the occasion and see the meal
  label again. `/woche` is already in `sheets.spec.ts`.

## Risks
- Imported times are sometimes wrong: each line shows the time it used and when the dish
  is ready, so a wrong one is easy to spot and fix with own times.
- Phrase matching misses unusual wording for the day before; nothing is guessed then.

## Acceptance criteria
- A day's meal can be named with a serving time, changed and removed; the dishes stay.
- "Ablauf" shows start and ready times from stored times and names dishes without one.
- Light and dark at 390 px without horizontal scrolling.

## Out of scope (later stages of 33b)
- Occasions up to a year ahead (the `CanPlan` exception of ADR 0053 point 2) and the
  "Anlässe" line under the week's dates.
- The Today card and the day-before hint (ADR 0053 point 5).
- Moving dishes ahead under ADR 0042's storage rules, and the histamine hint on
  day-before steps (point 4).
- Editable gaps per occasion (stored, defaults only for now), "Menü vorschlagen" in the
  block (the guest strip has it when guests are invited), print-specific layout.
