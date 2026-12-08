# Shop across markets: design (wish 48a)

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), Marvin's wish 48a
(`multi-market-design`).
Decision: [ADR 0065](../adr/0065-one-trip-several-markets.md).
Mock-up: [`docs/design/mockups/multi-market.js`](../design/mockups/multi-market.js).

## Problem and benefit
Many households shop in two or three places on one trip: the supermarket for most things, a
drugstore or organic shop for lactose-free and free-from products, an Asian shop for rice
noodles and coconut milk. Today the list knows one market per trip, so the second shop's
items sit in the wrong aisles and are easily forgotten. One list that knows where each item
is bought, shown market by market in each market's walking order, makes the round trip one
pass per shop.

## What already exists (checked in the code)
- One list, merged by name key, grouped by department (ADR 0024), own walking order per
  market (#102, `MarketWalkOrderStore`).
- One trip market (`shopping-trip.json`, `TripMarketCard`, `TripMarkets`), shared by the
  household, live via the version stream.
- The item sheet (`ShopMoveAisle`) with the usual product and its market (11c,
  `ShoppingProductStore`, market name) and the department memory (`ShoppingAisleMemory`).
- Prices per item and market name (#159, receipts 11a), trip cost (#166).
- Share text, print, Bring!, offline sync (ADR 0017), native API (ADR 0037).

## Alternatives considered
See ADR 0065, "Rejected alternatives" (one list per market, market only on the trip,
"anywhere" as its own last section, guessed availability). The backlog row suggested
"anywhere lines last"; the design puts them into the **current** market's section instead,
because a separate last section makes you walk the first shop twice or carry them to the last
stop. Also considered: **the market as one more department-like group inside one walking
order** — a market is a place you walk to, not an aisle; mixing both would break each
market's own walking order.

## Fit (developer.md 4b)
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

## Design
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

## Stages
- **48b `line-market`:** field, sections, item sheet chips, ordered trip, share and print,
  offline state; tour on "Wo kaufen?" (`tour:` in the fragment). Changelog fragment `new`.
- **48c** suggestions from own data, **48d** route and totals per market, **48e** kind of
  shop, **48f** own shops; **42c** shopping together by market. Each reads `MarketId` and the
  trip list; none adds its own market field.

## Test strategy (for 48b)
- Data: `ShoppingSectionsTests` — one market: no sections; two markets: trip order, each in
  its walking order; "anywhere" in the current section and moving on when the order changes;
  lines for a market off the trip last; ticked lines; merge keeps the market.
- Web: trip file old format read as one market; "Auch hier", "Jetzt hier", "Nicht mehr hier";
  a new line takes 11c's usual market only if it is a favourite; "Immer dort kaufen" writes
  11c; sync with `marketKey[i]` (replay safe, unknown keys and markets skipped); household
  isolation; share text sections.
- E2E (phone): put a second favourite on the trip, move a line there in the item sheet, see
  it in the second section, "Jetzt hier" swaps the order, offline move syncs.

## Risks
- The list page grows: the section loop goes into `ShopMarketSection.razor`, the page keeps
  one loop.
- Name-keyed 11c and #159 data: matched by current market name; renaming a favourite loses
  the link (as today). Moving them to ids is a separate cleanup.
- Many markets on one trip: no cap needed beyond the favourites cap; the card shows at most
  the next three stops and "+n" for more.

## Acceptance criteria (48b)
- A line can be given a market from the item sheet; it moves to that market's section.
- With two markets on the trip the list is one section per market in trip order, each in its
  own walking order; with one market nothing changes visibly.
- "Anywhere" lines are bought at the current stop; "Jetzt hier" moves the current stop.
- Share and print follow the sections; ticks and moves made offline sync once.

## Out of scope
Suggestions (48c), route and totals (48d), kinds of shop (48e), own shops (48f), the native
app's screens (18c), moving 11c and #159 to market ids.
