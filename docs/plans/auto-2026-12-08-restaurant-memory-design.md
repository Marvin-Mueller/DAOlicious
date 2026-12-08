# Restaurant memory: design (wish 46a)

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 46a
(`restaurant-memory-design`), direction 46 of [big-directions.md](big-directions.md#46-restaurant-memory).
Decision: [ADR 0066](../adr/0066-restaurant-memory-as-a-household-store.md).
Mock-up: [`docs/design/mockups/restaurant-memory.js`](../design/mockups/restaurant-memory.js).

## Problem and benefit
A household with intolerances eats out at a few trusted places. What went well there lives
in people's heads: "the risotto was fine for Mia, the fish soup was not". Before the next
visit nobody remembers, and the risk is taken again. Eating out (ADR 0033) already helps
at the table (kitchen card, menu estimate); it forgets everything once the evening is over.
A small memory per restaurant, per person, with the same "Tolerated it?" answer the app
asks after cooking, closes that gap without any guessing.

## Alternatives considered
- **Diary entries only**, **OSM map points**, **stars per restaurant**, **automatic linking
  of menus**, **a new tab**: see ADR 0066, "Rejected alternatives".
- **A note on the kitchen card:** one free text per person ("bei Da Mario das Risotto") is
  not per place, not dated and mixes what staff should read with what the household keeps.

## Fit (developer.md 4b)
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

## Design

### `/auswaerts/restaurants` (list)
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

### `/auswaerts/restaurants/{id}` (detail)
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

### Menu half
- Menu draft review: one optional `<select>` "Welches Restaurant?" (household restaurants,
  "Keines", "Neues Restaurant …" opens the add sheet).
- Dish rows of a menu linked to a restaurant: under the estimate's why line, when an earlier
  order of the party has the same dish name, one more quiet line "Letztes Mal: Mia
  vertragen" or "Letztes Mal: Ben nicht vertragen". The estimate itself does not change
  (it stays "ask" or "probably not", ADR 0033): the answer is a memory, not a rating.

### Texts (draft wording, de)
"Restaurants", "Restaurant hinzufügen", "Name", "Ort", "Noch keine Restaurants",
"Merkt euch, was wem wo gut bekommen ist.", "Zuletzt am {0}", "{0} von {1} vertragen",
"{0} nicht vertragen", "Route", "Neuer Besuch", "Was hatte {0}?", "Vertragen?",
"Vertragen", "Nicht vertragen" (existing keys), "Noch offen", "{0} war hier noch nicht dabei.",
"Auch ins Tagebuch", "Welches Restaurant?", "Keines", "Letztes Mal: {0} vertragen",
"Letztes Mal: {0} nicht vertragen", "Nur für euren Haushalt. Kein Urteil über das
Restaurant.", "Restaurant gelöscht", "Rückgängig". All as keys in de, en, es, gsw-zh,
gsw-be in 46b.

## Stage (46b `restaurant-memory`)
One PR: `RestaurantStore` + `RestaurantMemory`, endpoints, the two pages and the third
segment, the visit and add sheets, answering in place, the menu link (`SavedMenu.RestaurantId`,
picker on the review, "Letztes Mal" line), "Auch ins Tagebuch", `DataFiles` + backup,
help answer under "Auswärts essen", tour step on the new segment, changelog fragment,
feature map, README line under "Eating out", `docs/architecture.md` store table.
Depends on `allergy-card` (merged) only.

## Test strategy (for 46b)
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

## Risks
- People may read "vertragen" as a verdict on the dish for everyone: the line always names
  the person, and the estimate on the menu never changes because of it.
- The diary copy could surprise: it is unticked, only offered for the own diary, and says
  where the entry goes.
- Restaurant names are personal data of the household (where they go): kept like every
  other household file, never sent anywhere.

## Acceptance criteria (design stage)
ADR 0066 accepted, this plan with fit, stage and tests, mock-up of the list, the detail page
and the "Letztes Mal" line in light and dark with live tokens.

## Out of scope
Map points and nearby search, opening hours, stars or reviews, sharing a restaurant with
another household or guests, offline writes, reminders before a visit, the native API.
