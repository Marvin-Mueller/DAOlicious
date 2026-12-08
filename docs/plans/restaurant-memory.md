# Restaurant memory: a household store next to the menus, answers like "Tolerated it?"

> Feature design, formerly ADR 0066 (2026-12-08). Open stages are in [`ideas.md`](../automation/ideas.md); once the feature is live, this plan is deleted and what lasts moves to `docs/features/`.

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
Plan and design: [restaurant-memory.md](restaurant-memory.md).

## Design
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

## Design stage plan

From the design stage (Restaurant memory: design (wish 46a)).

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 46a
(`restaurant-memory-design`), direction 46 of [big-directions.md](big-directions.md#46-restaurant-memory).
Decision: [plans/restaurant-memory.md](#design).
Mock-up: [`docs/design/mockups/restaurant-memory.js`](../design/mockups/restaurant-memory.js).

### Problem and benefit
A household with intolerances eats out at a few trusted places. What went well there lives
in people's heads: "the risotto was fine for Mia, the fish soup was not". Before the next
visit nobody remembers, and the risk is taken again. Eating out (ADR 0033) already helps
at the table (kitchen card, menu estimate); it forgets everything once the evening is over.
A small memory per restaurant, per person, with the same "Tolerated it?" answer the app
asks after cooking, closes that gap without any guessing.

### Alternatives considered
- **Diary entries only**, **OSM map points**, **stars per restaurant**, **automatic linking
  of menus**, **a new tab**: see [plans/restaurant-memory.md](#design), "Rejected alternatives".
- **A note on the kitchen card:** one free text per person ("bei Da Mario das Risotto") is
  not per place, not dated and mixes what staff should read with what the household keeps.

### Fit (developer.md 4b)
Walked against the current app: recipe list with "Today for", `/auswaerts` (card and menu
halves, `EatingOutTabs`), the menu draft review, recipe "Tolerated it?" answers, diary.
1. **Flow and navigation:** the need comes up when the household is about to eat out, and
   that page exists: "Auswärts essen", reached from the "Today for" sheet. Restaurants
   become its third segment next to "Küchenkarte" and "Speisekarte"; the detail page of a
   restaurant is one level below. The menu review gets one optional picker "Welches
   Restaurant?". No new tab, header button or settings section.
2. **Concepts:** "Tolerated it?" is reused as it is (yes/no per person, same words, same
   chips as after cooking). The party is "Today for" (`AudiencePicker`). Menus stay in
   `MenuStore` and only gain an optional `RestaurantId`. The diary is not duplicated: an
   unticked "Auch ins Tagebuch" writes an ordinary free-text meal for the signed-in person
   only. New term: **Restaurant** (plain, no glossary conflict; gsw: "Beiz").
3. **Design system:** `EatingOutTabs` (segmented control, gains one item), `.list`/`.row`,
   `EmptyState`, `Notice` with undo, `.field`/`.input`, and the "Tolerated it?" states of
   `RecipeTried` (`tried__state--ok` with `check`, `tried__state--no` with `x`, the words
   "Vertragen" / "Nicht vertragen"), never the traffic-light dots, so a memory is not read
   as a verdict; the `signpost` and `plus` icons. No new pattern; nothing new for `/design`.
4. **Code architecture:** fits as it is: a `RestaurantStore` beside `MenuStore` in
   `DAOlicious.Web/EatingOut/`, wired in `HouseholdStores` and `DataFiles`; a pure
   `RestaurantMemory` read model next to it; endpoints in the existing
   `MenuEndpoints`-style `MapRestaurantEndpoints` group (antiforgery, household from the
   request); pages `EatingOutRestaurants.razor` and `EatingOutRestaurant.razor`, sections
   as components. No ingest, no schema change, no network.

Nothing existing moves. The segmented control of "Auswärts essen" grows from two to three
items; on 375 px the three labels fit (checked in the mock-up).

### Design

#### `/auswaerts/restaurants` (list)
```
‹ Rezepte
Auswärts essen
Was ihr wo gegessen habt und wie es euch bekommen ist.
[ Küchenkarte | Speisekarte | Restaurants ]
Für: [Haushalt] [Weitere ▾]
[+ Restaurant hinzufügen]                 (secondary button)
Da Mario                                  › (row)
  Zürich, Langstrasse · zuletzt am 28. Nov.
  × 1 nicht vertragen
Sushi Yoko                                ›
  Bern · zuletzt am 12. Okt.
  ✓ 2 von 2 vertragen
```
- Rows sorted by the last visit. The line under the name counts only the answers of the
  current party; the "Nicht vertragen" state when someone of the party did not tolerate something there.
- Empty: `EmptyState` "Noch keine Restaurants" with "Merkt euch, was wem wo gut bekommen
  ist." and the add button.
- Add: a sheet with "Name" (required), "Ort" (optional), save; then the detail page.

#### `/auswaerts/restaurants/{id}` (detail)
- Back link "‹ Restaurants", no segmented control (one level below the list).
- Title = name, subtitle = place, a quiet "Route" link (maps search, opens on tap) and an
  edit / delete overflow (delete asks, then undo for ten seconds).
- **Für {Party}** section, one block per person of the party:
  - "Nicht vertragen" first: dish, date, note;
  - "Vertragen";
  - "Noch offen": dish with the two "Vertragen?" chips to answer right there.
  A person with no orders there: "{Name} war hier noch nicht dabei."
- **Neuer Besuch** (primary button): a sheet with the date (today), one dish field per
  person of the party (optional; empty = did not order), and, when a menu of this
  restaurant is kept, its dish names offered as a `datalist`. Save writes one visit;
  the answers can be given now or later.
- **Speisekarte**: if a kept menu is linked, a row "Speisekarte vom 28. Nov." to the menu
  half; otherwise "Speisekarte fotografieren" (the existing menu photo flow, the restaurant
  pre-selected on its review).
- Small text at the bottom: "Nur für euren Haushalt. Kein Urteil über das Restaurant."

#### Menu half
- Menu draft review: one optional `<select>` "Welches Restaurant?" (household restaurants,
  "Keines", "Neues Restaurant …" opens the add sheet).
- Dish rows of a menu linked to a restaurant: under the estimate's why line, when an earlier
  order of the party has the same dish name, one more quiet line "Letztes Mal: Mia
  vertragen" or "Letztes Mal: Ben nicht vertragen". The estimate itself does not change
  (it stays "ask" or "probably not", ADR 0033): the answer is a memory, not a rating.

#### Texts (draft wording, de)
"Restaurants", "Restaurant hinzufügen", "Name", "Ort", "Noch keine Restaurants",
"Merkt euch, was wem wo gut bekommen ist.", "Zuletzt am {0}", "{0} von {1} vertragen",
"{0} nicht vertragen", "Route", "Neuer Besuch", "Was hatte {0}?", "Vertragen?",
"Vertragen", "Nicht vertragen" (existing keys), "Noch offen", "{0} war hier noch nicht dabei.",
"Auch ins Tagebuch", "Welches Restaurant?", "Keines", "Letztes Mal: {0} vertragen",
"Letztes Mal: {0} nicht vertragen", "Nur für euren Haushalt. Kein Urteil über das
Restaurant.", "Restaurant gelöscht", "Rückgängig". All as keys in de, en, es, gsw-zh,
gsw-be in 46b.

### Stage (46b `restaurant-memory`)
One PR: `RestaurantStore` + `RestaurantMemory`, endpoints, the two pages and the third
segment, the visit and add sheets, answering in place, the menu link (`SavedMenu.RestaurantId`,
picker on the review, "Letztes Mal" line), "Auch ins Tagebuch", `DataFiles` + backup,
help answer under "Auswärts essen", tour step on the new segment, changelog fragment,
feature map, README line under "Eating out", `docs/architecture.md` store table.
Depends on `allergy-card` (merged) only.

### Test strategy (for 46b)
- Unit: `RestaurantMemory` (party filter, grouping order, newest first, guests left out,
  unanswered orders); `RestaurantStore` (add, visit, answer, limits, soft delete and undo,
  visits dropped with their restaurant, cleaning of text); dish name match (case, accents,
  trimming, no partial match).
- Web: endpoints refuse without antiforgery, refuse a person outside the household, never
  read another household's file (17d isolation suite gets the new store); backup and
  restore round-trip includes `restaurants.json`; "Auch ins Tagebuch" only for the own
  diary.
- E2E (phone, fresh household spec): add a restaurant, add a visit with one dish, answer
  "Nicht vertragen", see it first on the detail page; delete and undo; link a demo menu
  and see the "Letztes Mal" line. Add the two pages with sheets to `sheets.spec.ts`.

### Risks
- People may read "vertragen" as a verdict on the dish for everyone: the line always names
  the person, and the estimate on the menu never changes because of it.
- The diary copy could surprise: it is unticked, only offered for the own diary, and says
  where the entry goes.
- Restaurant names are personal data of the household (where they go): kept like every
  other household file, never sent anywhere.

### Acceptance criteria (design stage)
[plans/restaurant-memory.md](#design) accepted, this plan with fit, stage and tests, mock-up of the list, the detail page
and the "Letztes Mal" line in light and dark with live tokens.

### Out of scope
Map points and nearby search, opening hours, stars or reviews, sharing a restaurant with
another household or guests, offline writes, reminders before a visit, the native API.
