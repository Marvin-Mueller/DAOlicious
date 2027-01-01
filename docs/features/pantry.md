# Pantry: "Zu Hause" is the shopping list's third state, inside the Shopping tab

> How the feature works and why. Formerly ADR 0040 (2026-12-08); kept as a feature description since the feature is live.

- Extends: [ADR 0024](../adr/0024-store-departments.md) (departments), [ADR 0027](../adr/0027-household-data-folder.md)
  (household folder), [ADR 0017](../adr/0017-offline-mode.md) (offline sync)

Wishes 20a to 20d in [big-directions.md](../plans/big-directions.md#20-pantry). Mock-up:
`docs/design/mockups/pantry.js`.

## Context
The maintainer wants the app to know what is at home, suggest recipes from it and warn about opened
items that wait too long (2026-12-08). The Shopping tab already carries the list, the trip,
markets, paid prices, products and receipts, each added in its own place. A pantry built as
a fourth tool next to them would duplicate the item, its department and its product, and
make people type what they just ticked off in the shop. The bottom tab bar is full (five
tabs, ADR 0025).

## How it works
1. **One item, three states.** An item of the household moves *to buy* (list line) →
   *in the cart* (ticked on the trip) → *at home* (pantry) → gone. The pantry is that third
   state, not a separate inventory: it uses the shopping list's item key
   (`ShoppingList.KeyOf`, shared with prices and products through `PerItem`), its department
   (ADR 0024) and the item's product (11c). It is stored per household as
   `pantry.json` in the household folder (ADR 0027, same gate), one row per item key:
   name, canonical name when known, amount and unit when known, department, added date,
   optional opened date, optional frozen date (24c), source (`trip`, `hand`, `scan`).
   It is its own file because its rows are per item while list lines are per recipe; the
   list file and its offline contract stay unchanged.
2. **Where it lives: inside the Shopping tab.** A `.segmented` switch "Liste · Zu Hause"
   under the page title of `/shopping`; "Zu Hause" is `/shopping/pantry`, the same tab stays
   active. No new tab, no settings section. The trip (markets, prices, receipts) stays on
   "Liste"; "Zu Hause" holds only what is there, grouped by department like the list.
3. **How things come in, without typing twice.**
   - The "Erledigt" block of the list gets **"Einräumen"**: ticked lines move to "Zu Hause"
     with their summed amount and today's date, and leave the list. "Nur entfernen" keeps
     today's behaviour. Lines that came as a substitute go in under the substitute's name.
   - **By itself after the trip.** Nobody has to tap for that: once nothing is left to buy and
     15 minutes passed since the last tick (90 minutes while lines are still open), the ticked
     lines go home (`TripDone`, pure; `TripWatch` looks every minute and at the start). Only for
     households that already have something in the pantry, and for a new one with its first shopping:
     that brings "Zu Hause" in ([feature-areas.md](feature-areas.md)); taken back, it never happens by
     itself again until something is put there by hand. The shopping page shows the foods, a small
     house with the number and the undo for three hours, the history keeps it for 30 days as one entry
     per day. Once undone, the same lines are not moved again by themselves. The two times are a
     choice, not measured. Bought abroad, they keep counting for the customs row on that day while a trip runs
     ([shopping-abroad.md](../plans/shopping-abroad.md)), because the border may still lie ahead and the allowances are per day. Lines ticked before the update carry no time and wait for the button.
     Looking whether the trip is over only reads the stored list (`ShoppingListStore.Stored`): what is
     running low joins when somebody opens the list ([restock.md](restock.md) point 7).
     The undo is only there while it can do something; afterwards the lines are back under "Erledigt",
     which opens. Prices can be typed on the shopping page for as long as it shows what went home; later
     a receipt still finds the lines.
   - **A receipt read later** still finds the lines that went home in the last three days, and
     ticks lines nobody ticked but it names with a price (not from an older receipt or
     one without a usable date). Lines still open are asked about as before when none is ticked. A line
     put on the list after the purchase, for the next time, is ticked too when a receipt of the last
     three days names it and it did not go home before; the undo takes that back.
   - The add field on "Zu Hause" (same `.shop-add` pattern) for things bought elsewhere.
   - A scanned product (13e) that matches no open line can go straight in (20c).
   - A walk along fridge and cupboards with the scan camera: what it is certain of goes in at once,
     guesses are asked, and only what is not there yet is added ([ADR 0098](../adr/0098-the-camera-stays-open.md)).
4. **How things go out.** Finishing the cooking mode takes out by itself what the recipe used:
   amounts in the same unit (g and kg, ml and l, pieces) are subtracted, only rows without a clear
   amount are asked about ("Jetzt leer?"). It is named afterwards and undone with one tap, also
   later in the history ([after-cooking.md](after-cooking.md)). On "Zu Hause" each row opens an item sheet: amount, "geöffnet am",
   "aufgebraucht".
5. **Opened too long, from stored rules.** Storage rules (days after opening per food or
   group, with source; histamine-sensitive parties stricter) live in the knowledge base as
   `storage-rules.json`, shared with meal prep (24: thawing, freezer days). The ingest
   exports them into the recipe DB with the ingredient catalogue (contract change through
   `change-schema`, ADR 0026), like departments; the runtime reads the rows and a pure
   function compares the opened date with today (date as input, deterministic). The hint is
   a quiet line with a clock icon in `--color-text-2`, never a traffic-light colour, never a
   verdict change. Items without a rule show none. No rule without a source, and that
   holds per row: a stricter value for histamine-sensitive parties needs its own source too
   (acceptance criterion of 20d).
6. **Recipes from what is there (20d).** "Kochen mit dem, was da ist" on "Zu Hause" opens
   the recipe list with a filter that ranks recipes by how many of their lines the pantry
   covers (stored canonical names against pantry canonical names), for "Heute für", with
   the traffic light first as everywhere ("Ungeprüft" after "Mit Anpassung"). Salt, pepper, oil and water count as covered.
   A line the party cooks with a marked substitute (a real swap, not a label check) is covered
   only by the substitute at home ("Sahne laktosefrei" for "Laktosefreie Sahne", every word of
   the substitute in any order), never by the original, and is named by its substitute in the
   row under the recipe. Words typed under "Ich habe noch" keep naming the food of the line.
7. **Offline.** "Zu Hause" is readable offline like the list; changes go through the same
   explicit-state outbox as list ticks (ADR 0017: "set opened date", "set amount",
   "remove", never "toggle").

## Consequences
- The Shopping tab becomes "Liste · Zu Hause"; the switch adds one row to `/shopping`.
  The later consolidation plan of the tab (Ready entry `consolidate-shopping`) takes this
  switch as given.
- Meal prep (24) and restock (47) build on this file: frozen portions are pantry rows with
  a frozen date; "staples low" reads the same rows ([restock.md](restock.md)).
- A new household file means backup, export and restore (ADR 0027, `DataExport`) include
  `pantry.json`, and the household isolation checks (17d) cover it.
- The ingest gets one more knowledge file to export; the runtime stays a lookup.

## Rejected alternatives
- **Pantry as a new tab or settings page**: the tab bar is full and the pantry belongs to
  shopping; a fifth place to look would split one flow.
- **Pantry rows inside `shopping-list.json`**: the list's lines are per recipe and its
  offline contract is in use; mixing per-item rows in would change both.
- **Exact amounts everywhere**: units differ between recipe and pack ("1 Dose", "200 g",
  "etwas"); asking where unsure is calmer than wrong numbers.
- **Best-before dates per item**: much typing for little benefit; the opened date plus
  source-backed rules cover the histamine case.

## Amendment 2026-12-08 (wish 20d part 2, opened hint)
- **Rules as built:** `ingest/daolicious_ingest/storage_rules.json` holds one row per food group
  (`words`, `unless`, `opened_days`, `source`) and a `sources` list (title, URL, date read);
  a rule without a listed source fails the ingest. Days are the lower end of the source's
  range. `storage_rules.py` writes them on every ingest run into the table `storage_rules`
  (data contract version 8); a DB without the table shows no hint.
- **Matching at runtime:** the pantry item's display name against the rule words with the
  dislike rule (`TasteRule.Matches`: whole word, singular, or head of a German compound:
  "Vollmilch" is milk), `unless` words rule out look-alikes ("Kokosmilch"); the first rule in
  file order wins, so narrower rules come first ("Sauerrahm" before "Rahm"). This is a word
  comparison over stored rows, no knowledge base lookup.
- **What shows:** the pure `PantryStorage.For` (today as input) gives the days open; the row
  shows the clock line only on the rule's last two days ("bald aufbrauchen") and afterwards
  ("länger offen als die üblichen 5 Tage"). The item sheet names the rule as a guide value
  with its linked source, also for closed items. Frozen dishes get no hint.
- **Histamine:** no stricter value is stored yet. The searched food-safety sources give general
  storage times only; a histamine-specific value comes only with a source of its own.
- **Today card (`today-opened-past`):** items past their rule (not the "soon" days) are also named
  on the today card of the start page in one quiet clock line with a link to "Zu Hause", longest
  over first (`PantryStorage.OpenTooLong`). It shows for every party, like the pantry row: the
  guide values are general storage times, not a histamine rule.
