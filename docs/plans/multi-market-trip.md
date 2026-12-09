# One trip, several markets: a market per line and an ordered trip

> Feature design, formerly ADR 0065 (2026-12-08). Open stages are in [`ideas.md`](../automation/ideas.md); once the feature is live, this plan is deleted and what lasts moves to `docs/features/`.

## Context
Wishes 48a to 48f (Marvin, 2026-12-08): one shopping trip across several markets, for
example Migros for most things, dm for the lactose-free products and an Asian shop for rice
noodles. It must extend what exists instead of adding a second shopping flow.

What exists today:
- **One list** (`shopping-list.json`, `ShoppingEntry`), merged into lines by name key
  (`ShoppingList.KeyOf`), grouped by department (ADR 0024).
- **One trip market** (`shopping-trip.json`, `TripMarketId`): the trip card "Hier kaufst du ein" with status, notes,
  own-brand lines and the walking order of that market (`MarketWalkOrderStore`, #102).
- **The item sheet** (`ShopMoveAisle`, opened from every open line) holds what the household
  remembers per item: the usual product and the market it is bought at (11c,
  `ShoppingProductStore`, keyed by item, market **name**) and the department
  (`ShoppingAisleMemory`).
- **Prices** paid per item and market (#159, receipts 11a, `ShoppingPriceStore`, market
  **name**), the trip cost (#166).
- Share as text, print, Bring! and the offline sync (ADR 0017) all read the one list.
- Shopping together ([features/shopping-together.md](../features/shopping-together.md)) splits the trip by department in one market and by market when open lines wait in several (42c).

## Design
1. **A line may carry a market; empty means "anywhere".** `ShoppingEntry.MarketId` (favourite
   market id, nullable). All entries of a merged line share it: setting it sets every entry
   of the key, and a new entry with the same key takes the line's market. Ids, not names:
   names change and two branches of a chain share one; the name-keyed stores of 11c and #159
   are matched by the market's current name when read (as today).
2. **Where a new line's market comes from:** the item's usual market from 11c (the newest
   product entry with a market, if that market is a favourite), else empty. Never a guess:
   no stock, shelf or price claim (48c adds suggestions from the household's own data, shown
   with their reason, accepted by tap).
3. **The trip is an ordered list of markets.** `shopping-trip.json` keeps its record and adds
   `next: ["id2", …]` after the current `marketId`; the old single-id format is read as a
   one-element list (no migration step). "Hier einkaufen" replaces the current market (later
   stops stay, so the single-market trip behaves as before), "Auch hier" appends it. The first market is the **current** one: the trip card shows it exactly as
   today (status, notes, own-brand lines, walking order, route); the next stops follow under
   "Danach", numbered, each with its status, open count, "Jetzt hier" (moves it first) and a
   way to take it off the trip.
4. **One section per market, in trip order.** With two or more markets on the trip (or lines
   assigned to more than one market), the list shows one section per market, each grouped by
   department in **that market's** walking order. Lines marked "anywhere" join the
   **current** market's section (buy it at the next stop; when the current market is moved
   to the end, they move on with the trip). Lines assigned to a market that is not on the
   trip come last, under that market's name with "Nicht auf deiner Runde" and "Zur Runde
   hinzufügen". With one market (or none) the list looks exactly as today.
5. **Choosing the market of a line lives in the item sheet.** Between the product and the
   department: "Wo kaufen?" with the trip's markets and "Egal wo" as chips; a tap moves the
   line and closes the sheet like a department tap. "Immer dort kaufen" (checkbox, off by
   default) also writes it as the item's usual market (11c), so it is remembered next time.
   No second per-item memory.
6. **Sharing, print, Bring!:** share text and print follow the sections (a heading per
   market, then departments). Bring! stays one list (it has no sections across stores);
   the text share is the way to send a split list.
7. **Offline:** moving a line to another market without a connection is an explicit state
   (`marketKey[i]` → `market[i]`, empty = anywhere) in the same sync post as the ticks
   (ADR 0017): last word per line wins, unknown keys and markets that are no longer
   favourites are skipped. Changing the trip's markets needs a connection (the card says so,
   like removing lines).
8. **Costs and prices:** the trip cost (#166) shows per market section and in total (48d);
   a price entered on a line is stored for that line's market (else the current one).
9. **Builds on it:** 48b (line market, sections, item sheet, trip list), 48c (suggestions
   from own data), 48d (route through the markets, open and closing soonest first), 48e (kind
   of shop on markets), 48f (own shops that are no chain, as household markets with the same
   id space), 42c (shopping together splits by these sections). Runtime only compares stored
   ids, intervals and distances; no network or LLM (ADR 0001).

## Consequences
- One field on entries, one format change of a small file (read both), one chip group in an
  existing sheet, sections on an existing page. No new page, tab, store or setting.
- `ShoppingList.Merge` keeps the market per line (`ShoppingLine.MarketId`); a pure
  `ShoppingSections.Build(lines, trip, walkOrders)` decides sections and order, testable
  without the web project.
- The native API (`/api/app/v1`, ADR 0037) carries `marketId` on lines and the trip list
  later (18c); old clients ignore it.
- The 11c and #159 stores stay name-keyed; renaming a favourite loses the link to old
  prices, as today. Moving them to ids is a separate cleanup, not required here.

## Rejected alternatives
- **One list per market:** duplicates items, breaks "Heute für" merging and the recipe
  links; the household thinks in one list.
- **Market only on the trip (no per-line field), assigned on the fly:** the same item would
  jump between markets every time the trip changes; people decide "rice noodles at the Asian
  shop" once.
- **"Anywhere" lines as their own last section:** makes you walk the first market twice or
  forget them until the last stop; buying them at the current stop is what people do.
- **Guessing availability or the cheapest market from chain websites:** no public product or
  stock data (rejected.md, shop sites research #206); only the household's own data.

## Design stage plan

From the design stage (Shop across markets: design (wish 48a)).

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), Marvin's wish 48a
(`multi-market-design`).
Decision: [plans/multi-market-trip.md](#design).
Mock-up: [`docs/design/mockups/multi-market.js`](../design/mockups/multi-market.js).

### Problem and benefit
Many households shop in two or three places on one trip: the supermarket for most things, a
drugstore or organic shop for lactose-free and free-from products, an Asian shop for rice
noodles and coconut milk. Today the list knows one market per trip, so the second shop's
items sit in the wrong aisles and are easily forgotten. One list that knows where each item
is bought, shown market by market in each market's walking order, makes the round trip one
pass per shop.

### What already exists (checked in the code)
- One list, merged by name key, grouped by department (ADR 0024), own walking order per
  market (#102, `MarketWalkOrderStore`).
- One trip market (`shopping-trip.json`, `TripMarketCard`, `TripMarkets`), shared by the
  household, live via the version stream.
- The item sheet (`ShopMoveAisle`) with the usual product and its market (11c,
  `ShoppingProductStore`, market name) and the department memory (`ShoppingAisleMemory`).
- Prices per item and market name (#159, receipts 11a), trip cost (#166).
- Share text, print, Bring!, offline sync (ADR 0017), native API (ADR 0037).

### Alternatives considered
See [plans/multi-market-trip.md](#design), "Rejected alternatives" (one list per market, market only on the trip,
"anywhere" as its own last section, guessed availability). The backlog row suggested
"anywhere lines last"; the design puts them into the **current** market's section instead,
because a separate last section makes you walk the first shop twice or carry them to the last
stop. Also considered: **the market as one more department-like group inside one walking
order** — a market is a place you walk to, not an aisle; mixing both would break each
market's own walking order.

### Fit (developer.md 4b)
1. **Flow and navigation:** everything happens where shopping is already planned: the trip
   card (stops), the list (sections) and the item sheet (where to buy). No new page, tab,
   header button or setting.
2. **Concepts:** the trip becomes an ordered list (same file, old format still read); the
   "usual market" stays 11c's single memory (the sheet's "Immer dort kaufen" writes it); the
   walking order per market, prices per market and shopping together (42c) build on the one
   new field `MarketId` on entries. No parallel market list, no second memory.
3. **Design system:** the trip card's soft surface and `MarketRow`, chips with
   `aria-pressed` in the item sheet, the existing department headings. New patterns for the
   catalogue in 48b: **market section heading** (`.market-section__head`: market name in
   `--text-lg` with the open count in `--color-text-2`, above the department headings) and
   **numbered stops** (`.trip-stops`, a small round number on `--color-surface`). The
   checkbox "Immer dort kaufen" uses the design system's checkbox, not the native look of the
   mock-up.
4. **Code architecture:** `ShoppingEntry.MarketId` and `ShoppingLine.MarketId` (Data, merge
   keeps it); pure `ShoppingSections.Build` (Data) for sections and order; the trip list in
   `ShoppingListStore` (`TripMarketIds`, reading the old single id); endpoint `POST
   /einkauf/zeile-markt` next to the aisle move; the offline sync gets `marketKey[i]` /
   `market[i]`; components `TripNextStops.razor` and `ShopMarketSection.razor`, styles in
   `css/trip.css`. `ShoppingListPage` gets the section loop instead of the group loop (it
   already passes groups). No schema, ingest or contract change; the native API follows in
   18c.

### Design
- **Trip card:** the current market as today ("Du kaufst hier ein", status, notes, own-brand
  lines, "Nicht mehr hier", "Laufweg", "Weg"). Below, when more markets are on the trip:
  "Danach" and the next stops, numbered from 2, each "name · offen bis … · n offen" and
  "Jetzt hier". Taking a stop off the trip: the market list below ("Auch hier einkaufen" /
  "Nicht auf deiner Runde") or "Nicht mehr hier" once it is current.
- **Market list** (`TripMarkets`): "Hier einkaufen" (makes it current, as today) and, when a
  trip is running, "Auch hier" (appends it).
- **List:** with two or more markets, one section per market in trip order: heading with the
  market name and its open count, then its departments in its walking order. "Anywhere"
  lines sit in the current market's section. Lines for a market not on the trip come last
  with "Nicht auf deiner Runde" and "Zur Runde hinzufügen". With one market, no section heading:
  the list looks as today.
- **Item sheet:** "Wo kaufen?" first, with the trip's markets and "Egal wo" as chips (the
  line's market pressed); a tap moves the line and closes the sheet. Below it "Immer dort
  kaufen" (off by default), then "Unser Produkt" and "Abteilung" as today. The product form's
  market select preselects the line's market.
- **Share and print:** a heading per market, then departments. Bring!: the whole list.

Texts (draft wording, de): "Danach", "Jetzt hier", "Auch hier", "Wo kaufen?", "Egal wo",
"Immer dort kaufen", "{0} offen", "Nicht auf deiner Runde", "Zur Runde hinzufügen", "Märkte deiner
Runde, in dieser Reihenfolge" (label). All as keys in de, en, es, gsw-zh, gsw-be in 48b.

Screens (mock-up on the demo list with the E2E favourite market, light and dark): project
files `multi-market/trip-*.png`, `sections-*.png`, `sheet-*.png`.

### Stages
- **48b `line-market`:** *built 2026-12-09 (#385):* field, sections (`ShopMarketSection`),
  "Wo kaufen?" chips with "Unser Produkt immer dort kaufen" (`ShopLineMarket`; shown only when
  the item has a product, because 11c remembers a market per product: it moves that product to
  the market), ordered trip with "Danach" (`TripNextStops`) and "Auch hier" (`TripMarkets`),
  new lines start at the item's usual market (`ShoppingListStore.UsualMarket`, only for items not
  yet on the list, so "Egal wo" chosen on the list stays), share text and print by market; spot
  on the market list. "Wo kaufen?" only appears with two or more markets on the trip. Form field
  `step` (not `action`: a control named `action` shadows `form.action` and breaks enhanced posts).
- **48b2 offline market move:** *built 2026-12-09:* `marketKey[i]` / `market[i]` in the sync
  post (point 7, `ShoppingListStore.SetLineMarkets`); js/offline.js keeps the move in
  localStorage (`dao-shop-market`), the item sheet shows it pressed, the line changes section
  once the sync is through. "Immer dort kaufen" is hidden offline (the product memory needs a
  connection). The native API's outbox does not carry it yet (18c).
- **48c** suggestions from own data (*built 2026-12-09:* `MarketSuggestions` ranks, per open
  line not yet placed at a trip market, the market of the household's product (11c), a lower
  last paid price than at the stop it would be bought at (#159; no comparison without a price
  there or across different pack sizes), then a drugstore or organic shop on the trip for
  free-from items (by name); `ShopMarketSuggest` under the trip card, folded, "Übernehmen"
  per line or "Alle übernehmen", `POST /einkauf/markt-vorschlag` computes them again), **48d** route and totals per market, **48e** kind of
  shop (*built 2026-12-08:* the ingest writes `kind` = supermarket, drugstore or organic per
  market from its chain list, `markets.py` `kind_of`; older files fall back by chain key in
  `MarketKinds`; the chain chips on `/einkauf/maerkte` are grouped by kind when more than one
  kind is nearby), **48f** own shops (*built 2026-12-09:* a favourite with id `own/<hex>` and
  chain `own` (`OwnMarket`), name, optional address and kind typed in the sheet "Eigenen Laden
  hinzufügen" below "Deine Märkte" or placed by a tap on the map ("Eigenen Laden hier
  hinzufügen"); without a place it stays off the map and "Weg" searches its address (no
  geocoding at runtime); taking it off deletes it, so the row asks once; at most 20 per
  household); **42c** shopping together by market. Each reads `MarketId` and the
  trip list; none adds its own market field.

### Test strategy (for 48b)
- Data: `ShoppingSectionsTests` — one market: no sections; two markets: trip order, each in
  its walking order; "anywhere" in the current section and moving on when the order changes;
  lines for a market off the trip last; ticked lines; merge keeps the market.
- Web: trip file old format read as one market; "Auch hier", "Jetzt hier", "Nicht mehr hier";
  a new line takes 11c's usual market only if it is a favourite; "Immer dort kaufen" writes
  11c; sync with `marketKey[i]` (replay safe, unknown keys and markets skipped); household
  isolation; share text sections.
- E2E (phone): put a second favourite on the trip, move a line there in the item sheet, see
  it in the second section, "Jetzt hier" swaps the order, offline move syncs.

### Risks
- The list page grows: the section loop goes into `ShopMarketSection.razor`, the page keeps
  one loop.
- Name-keyed 11c and #159 data: matched by current market name; renaming a favourite loses
  the link (as today). Moving them to ids is a separate cleanup.
- Many markets on one trip: no cap needed beyond the favourites cap; the card shows at most
  the next three stops and "+n" for more.

### Acceptance criteria (48b)
- A line can be given a market from the item sheet; it moves to that market's section.
- With two markets on the trip the list is one section per market in trip order, each in its
  own walking order; with one market nothing changes visibly.
- "Anywhere" lines are bought at the current stop; "Jetzt hier" moves the current stop.
- Share and print follow the sections; ticks and moves made offline sync once.

### Out of scope
Suggestions (48c), route and totals (48d), kinds of shop (48e), own shops (48f), the native
app's screens (18c), moving 11c and #159 to market ids.
