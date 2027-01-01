# One trip, several markets

> Live since 2026-12-09 (wishes 48a to 48f, formerly ADR 0065 and `docs/plans/multi-market-trip.md`).
> Mock-up: [`docs/design/mockups/multi-market.js`](../design/mockups/multi-market.js).
> Shopping together by market: [shopping-together.md](shopping-together.md).

One shopping trip across several markets, for example a supermarket for most things, a
drugstore for the lactose-free products and an Asian shop for rice noodles. It extends the
one list, the trip card and the item sheet instead of adding a second shopping flow.

## Design
1. **A line may carry a market; empty means "anywhere".** `ShoppingEntry.MarketId` (favourite
   market id, nullable). All entries of a merged line share it: setting it sets every entry
   of the key, and a new entry with the same key takes the line's market. Ids, not names:
   names change and two branches of a chain share one; the name-keyed stores of 11c and #159
   are matched by the market's current name when read (as today).
2. **Where a new line's market comes from:** the item's usual market from 11c (the newest
   product entry with a market, if that market is a favourite), else empty. That product may also be
   learned from repeated purchases ([learned-market.md](learned-market.md)). Never a guess about the shop:
   no stock, shelf or price claim (48c adds suggestions from the household's own data, shown
   with their reason, accepted by tap).
3. **The trip is an ordered list of markets.** `shopping-trip.json` keeps its record and adds
   `next: ["id2", …]` after the current `marketId`; the old single-id format is read as a
   one-element list (no migration step). "Hier einkaufen" replaces the current market (later
   stops stay, so the single-market trip behaves as before), "Auch hier" appends it. The first market is the **current** one: the trip card shows it as one
   line ("+1" for further stops) and, unfolded, with status, notes, own-brand lines, walking order and route; the next stops follow under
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
8. **Costs and prices:** each market section adds what its open lines come to from the
   household's last paid prices (that market's own first, `SectionCost`), the trip card the
   whole round (on-trip sections only); partial sums say for how many items. No shop data.
9. **Builds on it:** 48b (line market, sections, item sheet, trip list), 48c (suggestions
   from own data), 48d (route through the markets, see point 10), 48e (kind
   of shop on markets), 48f (own shops that are no chain, as household markets with the same
   id space), 42c (shopping together splits by these sections). Runtime only compares stored
   ids, intervals and distances; no network or LLM (ADR 0001).
10. **Route (48d):** "Nach Öffnungszeiten ordnen" on the trip card (only when it would change
   the order) sorts the stops by `TripRoute.Order`: open markets first, the one closing
   soonest leading (open around the clock last among them), then unknown hours, then closed
   ones by when they open; equal ranks keep their order except that the nearest to the stop
   before goes next. The post computes the order again at the household's local time; the
   first stop becomes the current one. "Weg über alle Märkte" is one Apple Maps link
   (unified maps URL, iOS 18.4 and later) from where the person is: every stop as `waypoint`,
   the last as `destination`, coordinates when the market has a place, else its address.
   The glossary keeps "Runde" for the stops and "Weg" for the way there (no "Route" in texts).

## What was built where
- 48b (#385): `ShoppingEntry.MarketId`, `ShoppingSections.Build`, `ShopMarketSection`,
  "Wo kaufen?" (`ShopLineMarket`), the sheet of markets behind "+" in the opened
  market line (`TripMarkets`), ordered trip (`TripNextStops`, "Auch hier" in
  `TripMarkets`), usual market for new lines (`ShoppingListStore.UsualMarket`), share text and
  print by market. Form field `step` (not `action`: a control named `action` shadows
  `form.action` and breaks enhanced posts). "Wo kaufen?" appears with two or more markets.
- 48b2: offline market move (`marketKey[i]` / `market[i]`, an entry of the outbox, `js/outbox.js`);
  "Immer dort kaufen" hidden offline; the native outbox does not carry it yet (18c).
- 48c: `MarketSuggestions` (household product, lower final price (`FinalPrices`: packs per kilogram, export slip and VAT at the border),
  drugstore or organic shop for free-from items, lines that lift a shop abroad over the export slip's limit:
  [shopping-abroad.md](../plans/shopping-abroad.md), 2b), `ShopMarketSuggest`; below it `ShopStockUp` for larger amounts from abroad (stage 4 there).
- 48e: kind of shop from the ingest's chain list (`kind_of`, fallback `MarketKinds`).
- 48f: own shops (`OwnMarket`, id `own/<hex>`, at most 20 per household, no geocoding).
- 48d: `TripRoute`, `SectionCost`, `TripRouteBar`.

## Limits
- The 11c and #159 stores stay name-keyed: renaming a favourite loses the link to old prices
  and products (backlog `market-ids-links`).
- The order uses only stored opening hours and coordinates: no travel times, no traffic.
- The native API carries `marketId` on lines and the trip list later (18c).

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
