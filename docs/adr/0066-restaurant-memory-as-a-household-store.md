# 0066. Restaurant memory: a household store next to the menus, answers like "Tolerated it?"

- Status: accepted
- Date: 2026-12-08

## Context
Wish 46 (direction 46 of [big-directions.md](../plans/big-directions.md#46-restaurant-memory)):
a household eats out at the same few places again and again. Before the next visit it wants
to see what each person ordered there and whether they tolerated it, so nobody has to
remember that the risotto was fine and the fish was not. "Eating out" (ADR 0033) already
has the kitchen card and the menu photo; menus are kept per household in `menus.json`, on
purpose "no photo, no place". Recipes already carry the household's "Tolerated it?"
answers per person (`TriedEntry` in `RecipeExtras`, ADR 0012). The diary (ADR 0025) is
per-person health data behind `DiaryAccess`. The runtime stays read-only over stored data
and offline-capable (ADR 0001, ADR 0017).
Plan and design: [auto-2026-12-08-restaurant-memory-design.md](../plans/auto-2026-12-08-restaurant-memory-design.md).

## Decision
1. **One household store, `restaurants.json`.** A `RestaurantStore` in
   `DAOlicious.Web/EatingOut/`, built in `HouseholdStores` like `MenuStore` (household
   folder, household gate, listed in `DataFiles`, so it is in the backup, export, restore
   and the delete of a household). Shape:
   - `Restaurant(Id, Name, Place?, Note?, Deleted)`: name required, place a free text
     ("Zürich, Langstrasse"), note short. No coordinates, no OSM id, no rating.
   - `RestaurantVisit(Id, RestaurantId, On, MenuId?, Orders)`: a dated visit, optionally
     linked to a kept menu of the same household.
   - `RestaurantOrder(PersonId, Dish, Tolerated?, Note?)`: what one person of the household
     had; `Tolerated` is the same yes/no answer as `TriedEntry.Tolerated`, null while
     unanswered. Text limits as `DiaryEntry.MaxTextLength`.
   Deleting a restaurant soft-deletes it with undo (as menus) and removes its visits on the
   next change.
2. **Pure read model in the domain of the web project.** `RestaurantMemory.For(restaurant,
   visits, party)` (pure, no I/O, unit-tested) returns per person of the current "Today
   for" party their orders at that place, newest first, grouped as "went well" (tolerated),
   "did not go well" (not tolerated, shown first because it matters most) and "not
   answered yet". Guests and people outside the party are not shown. No score, no
   recommendation beyond what the household itself answered.
3. **Where it lives in the flow: the third half of "Auswärts essen".** `/auswaerts` gets a
   third segment "Restaurants" (`/auswaerts/restaurants`, detail `/auswaerts/restaurants/{id}`)
   next to "Küchenkarte" and "Speisekarte". No new tab, header button or setting. A kept
   menu can be linked to a restaurant on the menu draft review (one optional picker), and
   the menu half then shows, per dish whose name matches an earlier order of the party at
   that place, a quiet line "Letztes Mal: Mia, vertragen".
4. **Answers are household data, the diary stays private.** Orders and their answers are
   visible to the whole household, as recipe "Tolerated it?" answers are. Nothing is copied
   into a diary automatically. When the signed-in person answers for themselves (the rule
   of `AppleHealth.IsOwnDiary`), the form offers one unticked checkbox "Auch ins
   Tagebuch", which writes an ordinary free-text meal entry through `DiaryStore`.
5. **Never public, never shared.** Restaurants and visits are not part of the household
   share of recipes (17e), not of the allergy card, not of any link or export to third
   parties, and the app never rates restaurants for anyone else. Directions use a maps
   search link built from name and place, opened only when tapped (as the market directions
   link, ADR 0014 point 4).
6. **Runtime only.** Everything is plain file reads and writes plus the pure read model.
   No ingest step, no network, no LLM. Dish name matching for point 3 is a case- and
   accent-insensitive exact match after trimming; no fuzzy matching.

## Consequences
- One more small JSON file per household; at most 200 restaurants and 50 visits per
  restaurant are kept (oldest visits drop first), so the file stays small.
- Offline: `/auswaerts/restaurants` pages are cached by the service worker like the card;
  new visits and answers need a connection in 46b (offline writes through the outbox are a
  later step).
- The native API (`/api/app/v1`) does not expose restaurants in 46b.
- The architecture document gets the store when 46b ships.

## Rejected alternatives
- **Restaurant visits as diary entries:** the diary is per person and private; the memory
  must be visible to the household before the next visit. Copying on request (point 4)
  covers the overlap.
- **A map point from OpenStreetMap as for markets:** restaurants are not chains, Overpass
  would need the location and gives hundreds of hits; a name and a place are enough to
  recognise the restaurant and to open the phone's map app. Could come later if people ask.
- **Stars per restaurant:** the wish is "what went well for whom", not a review site, and
  stars invite comparison with public ratings. The answers per dish say more.
- **Linking the place to every kept menu automatically (by date or location):** guesses;
  the person picks the restaurant once on the menu review.
- **A sixth tab or a header button "Restaurants":** the tab bar is full (#207) and eating
  out already has its home.
