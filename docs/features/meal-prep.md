# Meal prep: a batch is a planned meal that later meals are cooked in

> How the feature works and why. Formerly ADR 0042 (2026-12-08); kept as a feature description since the feature is live.

- Extends: "cook once, eat twice" in the week plan (`CookOnce`, `PlannedMeal.Leftovers`,
  #180), the leftovers hint for histamine (`Leftovers`, #153), the pantry of wish 20 (#268:
  frozen portions are pantry rows with a frozen date, storage rules shared in one knowledge
  file), [ADR 0027](../adr/0027-household-data-folder.md) (household folder),
  [ADR 0001](../adr/0001-ingest-and-runtime.md) (runtime reads stored data only)

Wish 24 in [big-directions.md](../plans/big-directions.md#24-meal-prep). Mock-up:
`docs/design/mockups/meal-prep.js`.

## Context
The maintainer wants batch cooking: cook once, freeze in portions, eat on later days, with the
storage rules histamine needs (2026-12-08). The week plan already knows a narrow case: a meal
marked `Leftovers` eats from the same dish planned **the day before**; shopping buys it once
for both parties, and a histamine-sensitive party gets the "freeze the second portion right
away" hint. Batch cooking widens that to any later day (also next week), to portions that
have no day yet, and to the freezer. A second, parallel "meal prep" model next to cook-once
would leave two ways to say the same thing.

## How it works
1. **One concept: a meal is cooked in another meal.** `PlannedMeal` gets two optional fields:
   - `CookedIn` (meal id): this meal eats from the batch cooked for that earlier meal. It
     replaces the day-before rule as the source of truth; the old `Leftovers = true` keeps
     reading as "cooked in the same dish the day before" (no migration, `CookOnce.CookedIn`
     resolves both, an explicit `CookedIn` wins). New writes use `CookedIn` only.
   - `FreezerPortions` (int, default 0) on the cooking meal: extra portions cooked for the
     freezer without a day.
   The freezer stage adds a third, `FromFreezer` (point 5).
   A `CookedIn` that points to a removed meal or to a later day counts as a normal meal,
   as a stale `Leftovers` mark does today.
2. **Cooking and shopping count the batch once.** The cooking meal's head count is its own
   party, plus the parties of every meal cooked in it (any week), plus `FreezerPortions`.
   Shopping buys it once on the cooking day, with substitutes for the **union** of all
   parties eating from the pot (one pot, as cook-once does); meals cooked in it buy nothing.
   This is `CookOnce.Cookings` with the wider relation; the traffic light of each planned
   meal stays that of its own party (ADR 0006).
3. **Where it lives: the week plan row.** A future meal row gets one quiet button
   **"Vorkochen"** (new icon `snowflake`) that opens one bottom sheet: chips for the next
   seven days ("Wann gibt's das nochmal?", days already holding the dish are pre-ticked),
   a stepper "Zusätzlich einfrieren", the total ("Du kochst 8 Portionen") and "Speichern".
   New days are planned in the cooking meal's slot for the same party. A meal cooked in
   another one shows "Vorgekocht am Dienstag: Dafür kaufst du nichts ein." and
   **"Doch frisch kochen"** (clears `CookedIn`). The day-after toggle "Als Reste planen"
   is folded into this sheet (tomorrow is one chip), so there is one entry point; this
   moves a control people use and is named in 24b's PR and changelog. No new page, tab or
   settings section.
4. **Storage hints from stored rules, per party.** The storage rules of the pantry ([pantry.md](pantry.md))
   (`storage-rules.json` in the knowledge base, each row with a source, exported at
   ingest, read at runtime) get rows for cooked dishes: cool and into the fridge or freezer
   within the time the source gives, fridge days, freezer months, thaw in the fridge, eat
   on the thaw day. Histamine-sensitive parties get the stricter rows (freeze on the cooking
   day, thaw in the fridge, eat the same day), others the general food-safety rows. A pure
   function maps (plan, today, rule rows, "party has histamine active") to hints: on the
   cooking day "freeze what is not eaten today right after cooling", the evening before a
   frozen meal "take it out into the fridge", on the meal itself "cooked on Tuesday". The
   existing `Leftovers` hint becomes one case of it. Hints are quiet lines in
   `--color-text-2`, never a traffic-light colour, never a verdict change. No rule without
   a source; without rule rows (24b ships before the pantry's data stage) the hints use
   only the wording that needs no number (as the leftovers hint does today).
5. **The freezer is the pantry.** Once the pantry exists (20b), a cooked batch puts its
   frozen portions in as pantry rows: key `dish:<recipe id>`, name the recipe title, unit
   "Portion", amount, frozen date, department "Tiefkühler", source `cooked`. They are
   written when the cooking is confirmed (the end of the cooking mode, the same
   screen that takes what was used out of the pantry), never guessed from the plan. A meal cooked in the
   batch takes one portion per person out when it is logged as eaten (diary) or by hand in
   the pantry's item sheet. The recipe picker of a plan day (`/week/choose`) lists frozen
   dishes first ("Im Tiefkühler · 2 Portionen"); picking one plans a meal with
   `FromFreezer` (no `CookedIn`, nothing to buy). "Too long in the freezer" uses the same
   quiet clock hint as "opened too long".
6. **Runtime stays read-only and deterministic.** Everything above is the stored plan, the
   stored pantry rows and exported rule rows compared with today's date (input). No
   lookup, no scoring, no network on the runtime path (ADR 0001).

## Consequences
- `meal-plan.json` gains optional fields (two in 24b, `FromFreezer` and `FreezerDone` in 24c); older files read unchanged, and the old
  `Leftovers` flag stays readable for good (no rewrite of user data).
- `CookOnce` and `Leftovers` become one module over the `CookedIn` relation; their tests
  carry over with the day-before case as one of many.
- The week plan row loses the separate "Als Reste planen" toggle; the shopping hint counts
  a batch once ("der Gratin einmal, für 8 Portionen").
- 24c depends on the pantry store (20b) and on the storage-rule rows the pantry's data stage
  exports (20d); 24b does not and can ship first.
- Restock (47) and "cook with what I have" (20d) see frozen dishes as pantry rows without
  extra work; household isolation checks (17d) cover them with `pantry.json`.

## Amendment 2026-12-08 (24c, `meal-prep-freezer`)

- The cooking mode did not take anything out of the pantry then ([after-cooking.md](after-cooking.md) does now), so the
  person's tap that puts the portions in lives on the batch's plan row instead: "N Portionen
  in den Tiefkühler" from the cooking day on, once (`FreezerDone` on the planned meal). When
  the end sheet arrives it calls the same rule (`Freezer.PutIn`) and sets the same mark: it does now, see
  "What is left" in [after-cooking.md](after-cooking.md).
- Taking out by hand is the meal's own button "Herausgenommen", from the evening before
  (thaw in the fridge overnight), once per meal; until then the "Today" card says to thaw
  it in the fridge tonight for a histamine-sensitive party (`Thawing`, which also names raw
  fish or meat frozen at home for tomorrow); it takes one portion per person of the
  meal's party, never below zero. Logging the meal in the diary does not take portions out
  yet; the pantry item sheet still corrects the count by hand.
- Frozen rows count portions without a unit (`dish:<recipe id>`, department `frozen`,
  source `cooked`); the UI says "Portionen" in the person's language.
- "Too long in the freezer" (idea `freezer-storage-times`, 2026-12-09): the `freezer` part of
  `storage_rules.json` (table `freezer_rules`, contract version 14) gives months per dish title
  ("pizza" 1 month) and a last rule without words for every other dish (2 months), each the
  lower end of the source's range. A frozen dish row says "eat it soon" in the last week and
  "frozen longer than the usual N months" afterwards, in the same quiet clock line as the opened
  hint; its sheet names the rule and its source. The source gives quality times (kept frozen,
  food stays safe), so the text never says "throw it away". No stricter histamine row yet: it
  needs a source of its own.

## Rejected alternatives
- **A separate meal-prep list or page** ("Vorkochen" as its own tool): a second place for
  what the plan already holds, and the tab bar is full.
- **A batch entity next to the plan** (batch id, list of meals): one more store and sync
  path for a relation that one optional field on the planned meal expresses.
- **Freezer portions as a list of their own**: the pantry already keeps items with dates
  per household; a second freezer list would split "what is at home".
- **Taking frozen portions out automatically when the planned day passes**: plans change;
  only eating (diary) or the person's tap changes stock, as with the pantry.
- **Fixed storage times in code**: times differ by source and food, so they are data with a
  source, shared with the pantry, not constants.
