# Occasions: a named meal slot with courses and a prep timeline counted back from serving time

> How the feature works and why. Formerly ADR 0053 (2026-12-08); kept as a feature description since the feature is live.

## Context
Wish 33 (decided 2026-12-08, [big-directions.md](../plans/big-directions.md#33-occasions-and-holiday-menus)):
a menu for an occasion (Christmas, a birthday, Easter) with a timeline of what to prepare
when, backwards from the time it is served, and what may be prepared ahead under the
histamine rules. What exists or is decided:

- The week plan stores dishes per day and slot (`PlannedMeal`, up to `MealPlan.MaxPerDay`
  = 9 per day) with a party key, at most `DaysAhead` = 28 days ahead.
- Guests ([features/guests.md](guests.md)) decided that "the dinner is the week-plan slot": no event concept. The
  guest menu (21c) suggests starter, main and dessert Green or Yellow for the whole party
  (categories `vorspeise`, `hauptgericht`, `dessert`, ADR 0012) and writes plan entries.
- Recipes carry stored times (`PrepTimeMinutes`, `CookTimeMinutes`, `TotalTimeMinutes`;
  own times can be typed since #116). `StepTimers` finds durations in step text for the
  cooking mode ([features/cooking-mode.md](cooking-mode.md)) and drops waits over 24 hours as "plans, not timers".
- Meal prep ([features/meal-prep.md](meal-prep.md)) brings storage rules with sources (`storage-rules.json`, exported at
  ingest); histamine-sensitive parties get the strict rows (cooked dishes eaten the same
  day, freeze right away).

Open: what an occasion is in data, where it is created and found, how the timeline is
computed without guessing, and how far ahead it can be planned.

## How it works
1. **An occasion is a named meal slot, not a new event.** A small household file
   `plan-occasions.json` (ADR 0027, ADR 0036, built through `HouseholdStores`) holds
   `{ id, day, meal, name, serveAt, courseGaps }` per occasion; the dishes are ordinary
   `PlannedMeal`s of that day and slot with an optional `Course` (`Starter`, `Main`,
   `Dessert`, `Side`; additive field, missing = not part of a menu). Guests of [features/guests.md](guests.md) and
   occasions attach to the same slot, so a birthday with invited guests is one thing.
2. **Created on the week plan.** In a day's add sheet, "Anlass planen" asks for a name
   (suggestions: Weihnachten, Geburtstag, Ostern, Brunch, free text), the serving time and
   the slot; the slot then shows as a block with the name, the time and its courses, and
   "Menü vorschlagen" (21c's suggestion for the slot's party) and "Ablauf". Occasions may
   be dated up to a year ahead; `/week` lists upcoming ones in one line under the dates
   ("Weihnachten · Do 24.12.") that jumps to their week. Ordinary meals keep the 28 days.
   No new page, tab or settings section.
3. **The timeline is pure arithmetic over stored data.** A pure `PrepTimeline.For(courses,
   serveAt, gaps, recipes, storage rows, histamineActive)` in `Planning/`:
   - Each course has a ready time: the starter at `serveAt`, then the gaps (defaults 30
     minutes to the main, 45 to the dessert; editable per occasion).
   - A course starts at its ready time minus its total time (`TotalTimeMinutes`, else prep
     plus cook). **No time, no guess:** a course without stored times is listed first as
     "Zeit fehlt" with a link to the recipe's time fields (#116), and is left out of the
     clock.
   - Long waits come from the recipe's own steps: durations `StepTimers` finds, including
     those over 24 hours and the fixed phrases "über Nacht", "am Vortag" (and their en/es
     forms), placed backwards from the course's start. That is deterministic matching on
     stored text, like the timers ([features/cooking-mode.md](cooking-mode.md)).
   - Lines sort by clock time, grouped "Am Vortag", "Am Tag", "Beim Essen" (dessert
     finishing between courses). Overlaps are shown as they are; no oven or hob planning.
4. **"Ahead" follows the storage rules, per party.** A course or step may be moved to the
   day before only when the recipe's own step says so, or when the storage rows of ADR
   0042 allow the fridge for that dish and party. For a histamine-sensitive party the
   strict rows apply: cooked dishes are not moved ahead, and a recipe step that needs it
   ("über Nacht marinieren") keeps its place with the rule's quiet hint (fridge, cold, as
   short as the recipe allows). Without rule rows nothing is moved ahead except what the
   recipe says. No rule without a source; the hint is text, never a verdict change.
5. **Shown where it is used.** "Ablauf" opens the timeline as a sheet from the occasion
   block on `/week`, from the "Today" card on the day ([features/dish-vote.md](dish-vote.md)'s card shows the
   occasion's name and serving time) and from the day before ("Morgen: Weihnachten, am
   Vortag: Dessert"). It prints with the existing print styles. The cooking mode is not
   changed in this design.
6. **Runtime stays read-only and deterministic** (ADR 0001): stored plan, stored recipe
   times and steps, exported rule rows, today's date. No network, no LLM, no estimate of
   unknown times.

7. **Expected guests count for the amounts.** `Occasion.Expected` holds how many guests the household
   expects ([plans/evening.md](../plans/evening.md)). Until they answer the slot's invitation, each
   eats one portion in the shopping list and the "cook … portions" hint (`Evening.Waiting`); an
   answer replaces one of them with the person.

8. **The dishes the app chose may follow the answers.** `Occasion.Chosen` holds the planned-meal
   ids of the dishes an evening from one sentence planned itself. When a guest's answer turns one
   of them Red for the table, `EveningRefit` exchanges it for the best dish of its course, unless a
   line of it is bought or the meal is today; dishes the household planned are never in the list
   ([plans/evening.md](../plans/evening.md), "The menu stays right").

## Consequences
- One small household file, one optional field on `PlannedMeal` (older files read
  unchanged), one pure helper, one sheet and the occasion block on `/week`.
- The timeline is only as good as the stored times; typed own times (#116) fix gaps, and
  the "Zeit fehlt" line says which recipe needs one.
- 33b depends on 21c (menu suggestion) and on [features/meal-prep.md](meal-prep.md)'s rule rows for "ahead"; it can
  ship the timeline without rule rows, moving nothing ahead.
- `docs/architecture.md` lists `plan-occasions.json` with the other household files in 33b.

## Rejected alternatives
- **An event or party entity with its own page:** [features/guests.md](guests.md) already made the meal slot the
  dinner; a second concept would split guests, menu and plan.
- **Occasion data inside `meal-plan.json`:** the plan is a list of dishes; name, serving
  time and gaps belong to the slot, not to each dish.
- **Estimating missing times from the step count or the category:** a guess shown as a
  clock time; the app never guesses.
- **Oven and hob scheduling:** temperatures and appliances are not stored reliably; it
  would need ingest work and still be wrong in many kitchens.
- **A fixed holiday calendar with preset menus:** dates and customs differ by household and
  country; a free name with suggestions is enough.

## Amendment (2026-12-08, wish 33b stage 1)
- The course of a dish is read from the recipe's categories (own categories count), the
  same way as the guest menu (21c, `GuestMenu.CourseOf`), instead of a stored `Course` on
  `PlannedMeal`: one source for "which course is this", and older plans need nothing. A
  dish without a course category counts as the main course. A stored override is added
  only when a household needs one.
- When the menu has no starter, the first course present is the one ready at the serving
  time.
- Stage 1 builds points 1, 3 (without storage rules) and the week-plan part of 5 within the
  normal planning window; a year ahead, the Today card, the day-before hint and point 4
  follow in later stages.
