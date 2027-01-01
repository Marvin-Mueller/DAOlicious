# Restaurant memory

Live since wish 46b (2026-12-08). Formerly ADR 0066, then the plan `docs/plans/restaurant-memory.md`.
Mock-up: [`docs/design/mockups/restaurant-memory.js`](../design/mockups/restaurant-memory.js).

A household eats out at the same few places again and again. Before the next visit it sees
what each person had there and whether they tolerated it, so nobody has to remember that the
risotto was fine and the fish soup was not.

1. **One household store, `restaurants.json`.** `RestaurantStore` in `DAOlicious.Web/EatingOut/`,
   built in `HouseholdStores` (household folder and gate) and listed in `DataFiles`, so backup,
   export, restore and the delete of a household carry it. A `Restaurant` has a name (required),
   a place in words ("Zürich, Langstrasse") and its visits; a `RestaurantVisit` has a day and one
   `RestaurantOrder` per person (dish, `Tolerated` yes/no or null while unanswered). Visits live
   inside their restaurant, so deleting a restaurant takes its visits along. Limits: 200
   restaurants, 50 visits each (oldest go first). Deleting can be undone until the next
   restaurant is added. No coordinates, no rating, no stars.
2. **Pure read model.** `RestaurantMemory` (no I/O, unit-tested) gives per person of the current
   "Today for" party their orders at a place: "did not go well" first, then "went well", then
   "not answered yet", newest first; the list row counts only the party's answers. Guests and
   people outside the party are not shown. No score and no recommendation beyond the
   household's own answers.
3. **The second half of "Auswärts essen".** `/eating-out/restaurants` (list) and
   `/eating-out/restaurants/{id}` (detail, "Neuer Besuch" sheet, answering in place) next to
   the allergy card in `EatingOutTabs`; the latest menus wait folded below the list. No new tab, header button or setting.
   A kept menu can be picked for a restaurant ("Welches Restaurant?" on the menu,
   `SavedMenu.RestaurantId`); its dish rows then show "Letztes Mal: Mia vertragen" when an earlier
   answered order of the party has the same dish name. The estimate itself never changes
   (it stays "ask" or "probably not", ADR 0033): the answer is a memory, not a rating. The
   words and states are those of the recipe's "Tolerated it?" (`tried__state`), never the
   traffic-light dots.
4. **Household data, the diary stays private.** Orders and answers are visible to the whole
   household, like recipe answers. Nothing is copied into a diary. (An opt-in "Auch ins
   Tagebuch" for the signed-in person's own diary was designed and is not built yet.)
5. **Never public, never shared.** Restaurants are not part of the household share of recipes,
   the allergy card, any link or export to third parties. The "Weg" link is a maps search built
   from name and place, opened only on a tap (as the market route, ADR 0014 point 4).
6. **Runtime only.** Plain file reads and writes plus the pure read model; no ingest step, no
   network, no LLM. Dish names match case-, accent- and space-insensitively and exactly, never
   fuzzily.7. **Asked the next morning.** The morning after a visit, the "Today" card on the start page asks
   "Hat Mia Fischsuppe vertragen?" for each unanswered order of the "Today for" party
   (`RestaurantMemory.AskToday`, `TodayRestaurantAsk`), with the same two answers as the detail
   page; the answer posts to the same endpoint and returns to the card (`from=today`). Only
   yesterday's visits: older open orders stay on the restaurant's page, so the card never
   collects a backlog. Same-day visits wait for the next morning.

## Limits

- New visits and answers need a connection (no offline outbox yet). The native API
  (`/api/app/v1`) does not expose restaurants.

## Rejected alternatives

- **Visits as diary entries:** the diary is per person and private; the memory must be visible
  to the household before the next visit.
- **A map point from OpenStreetMap as for markets:** restaurants are not chains, Overpass needs
  the location and gives hundreds of hits; name and place are enough.
- **Stars per restaurant:** the wish is "what went well for whom", not a review site.
- **Linking a menu to a restaurant automatically (by date or location):** guesses; the person
  picks the restaurant once on the menu.
- **A sixth tab or a header button:** the tab bar holds the four daily places, and eating out has its home on "Today".
