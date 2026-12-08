# 0065. One trip, several markets: a market per line and an ordered trip

- Status: accepted
- Date: 2026-12-08

## Context
Wishes 48a to 48f (Marvin, 2026-12-08): one shopping trip across several markets, for
example Migros for most things, dm for the lactose-free products and an Asian shop for rice
noodles. It must extend what exists instead of adding a second shopping flow.

What exists today:
- **One list** (`shopping-list.json`, `ShoppingEntry`), merged into lines by name key
  (`ShoppingList.KeyOf`), grouped by department (ADR 0024).
- **One trip market** (`shopping-trip.json`, `TripMarketId`; plan
  `auto-2026-12-07-market-trip.md`): the trip card "Hier kaufst du ein" with status, notes,
  own-brand lines and the walking order of that market (`MarketWalkOrderStore`, #102).
- **The item sheet** (`ShopMoveAisle`, opened from every open line) holds what the household
  remembers per item: the usual product and the market it is bought at (11c,
  `ShoppingProductStore`, keyed by item, market **name**) and the department
  (`ShoppingAisleMemory`).
- **Prices** paid per item and market (#159, receipts 11a, `ShoppingPriceStore`, market
  **name**), the trip cost (#166).
- Share as text, print, Bring! and the offline sync (ADR 0017) all read the one list.
- Shopping together (ADR 0064) splits the trip by department today and by market in 42c.

## Decision
1. **A line may carry a market; empty means "anywhere".** `ShoppingEntry.MarketId` (favourite
   market id, nullable). All entries of a merged line share it: setting it sets every entry
   of the key, and a new entry with the same key takes the line's market. Ids, not names:
   names change and two branches of a chain share one; the name-keyed stores of 11c and #159
   are matched by the market's current name when read (as today).
2. **Where a new line's market comes from:** the item's usual market from 11c (the newest
   product entry with a market, if that market is a favourite), else empty. Never a guess:
   no stock, shelf or price claim (48c adds suggestions from the household's own data, shown
   with their reason, accepted by tap).
3. **The trip is an ordered list of markets.** `shopping-trip.json` holds
   `{ "markets": ["id1", "id2"] }`; the old single-id format is read as a one-element list
   (no migration step). "Hier einkaufen" puts a market first (where you are now), "Auch hier"
   appends it. The first market is the **current** one: the trip card shows it exactly as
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
