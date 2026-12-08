# 0064. Shopping together: a split of the trip on top of the live list, no new channel

- Status: accepted
- Date: 2026-12-08

## Context
Wish 42 ([big-directions.md](../plans/big-directions.md#42-shopping-together-live)): two
or more people shop the same list at the same time, in one market or in several, and see
each other's ticks live.

What exists today:
- **The list is already live.** `GET /einkauf/live` (`ShoppingLiveEndpoints`) is a
  Server-Sent Events stream that carries only the list's version; every change in
  `ShoppingListStore` bumps it and open lists reload in place (`js/app.js`, `armLive`).
  Ticks from two phones already show up on each other's screen within a second.
- **Ticks are explicit states** (ADR 0017): the offline script and the native outbox
  (ADR 0037) send `key → done`, the last word per line wins, a replay never flips back.
- **The trip** (`MarketTrip`, `shopping-trip.json`, plan `auto-2026-12-07-market-trip.md`)
  is one market per household, shared by everyone, shown as the card "Hier kaufst du ein"
  above the open lines. The list is grouped by department in the market's walking order
  (ADR 0024, own order per market #102).
- **Who is who:** a signed-in account may point to a person (`Account.ProfileId`,
  ADR 0015 point 5); with only the site password nobody is known. Lines already carry who
  added them (`ShoppingEntry.AddedBy`).
- **Several markets** per trip come with 48a/48b (`line-market`): each line gets a market;
  not built yet.

So "live" is solved. What is missing is **who takes which part** and seeing it while
walking: the open questions are where the split lives, what it is made of, how a phone
knows whose part is its own, and what the sync needs on top.

## Decision
1. **A split of the trip, not a new page or mode.** "Gemeinsam einkaufen" is a quiet button
   in the trip card. It opens a sheet: who shops along (chips of the household's people,
   this device's person preselected) and a suggested split; "Los geht's" stores it. While
   it runs, the trip card shows each person's part with their open count, a chip "Nur
   meinen Teil" and "Beenden". Without a chosen market the button is not shown (the trip is
   where shopping happens; choosing a market is one tap above it).
2. **Same market (42b): parts are departments, in walking order.** The suggestion cuts the
   departments that have open lines, in the market's walking order, into one contiguous run
   per person, balanced by open line count (`ShoppingSplit.Suggest`, pure, in
   `DAOlicious.Data`, deterministic: ties go to the earlier person). Each person walks one
   stretch of the store. Tapping a department chip in the sheet moves it to the next person.
   Departments are the unit because the list is already grouped by them; single lines are
   not assigned (a line in someone else's aisle is fetched by them; a person can still tick
   any line).
3. **Different markets (42c): parts are markets.** Each person picks their market from the
   trip's markets; lines go to the person whose market the line is in (48b's per-line
   market, defaulting to the item's usual market from 11c). Lines without a market stay with
   the person who started. 42c waits for 48b; it adds no split of its own.
4. **Stored with the trip, household-wide.** `shopping-together.json` next to
   `shopping-trip.json` in the household folder (ADR 0036 `HouseholdStores`): started at,
   and per shopper the person id, their departments (42b) or market id (42c). Saving it bumps
   the list version, so every open list reloads with the split. It ends with "Beenden",
   with "Liste leeren", when the trip's market is cleared, and on its own after 6 hours
   (a forgotten split must not shape tomorrow's list). Listed in `DataFiles` and the
   restore script (backup).
5. **This device's person.** An account with a person is that person. Without one (site
   password only), the first tap on "Gemeinsam einkaufen" asks "Wer bist du?" once and keeps
   the answer in a device cookie `dao-ich` (like `dao-fuer`, ADR 0006); it only chooses which
   part "Nur meinen Teil" shows and is never a permission.
6. **"Nur meinen Teil" is a view, per device.** A cookie for the length of the split;
   default on for every shopper. Other parts stay one tap away; their department headings
   carry the person ("Milchprodukte · Tom"). Search, adding a line and ticking work in both
   views.
7. **Who ticked it.** A tick records the person of the account that sent it
   (`ShoppingEntry.DoneBy`, display only, like `AddedBy`); ticked lines of other people say
   "Tom hat es". Offline ticks get it when the sync arrives. No new sync field: the server
   knows the account; the native outbox (ADR 0037) gets it the same way.
8. **No new channel, no new service.** The existing version stream carries the split's
   changes; ticks stay the explicit states of ADR 0017. One machine stays one machine
   (cost brake). Nothing evaluated on the device, no network or LLM at runtime (ADR 0001).

## Consequences
- 42b is one pure split function with tests, a small store, a sheet component on the trip
  card (`TogetherSheet.razor`, styles in `css/together.css`), the "Nur meinen Teil" filter on
  the department groups, and `DoneBy` on ticks. No schema change, no ingest change.
- A person who joins later appears as soon as they are picked in the sheet; editing the
  split is the same sheet.
- With one person in the household the button is hidden (nobody to split with).
- Sharing as text, print and Bring! stay the whole list; the split is for walking the store.
- Native app (18c): the sync routes return the split as part of the list (`/api/app/v1`),
  later; the web stage does not block it.

## Rejected alternatives
- **Websockets, SignalR or a Blazor circuit for live ticks:** the version stream already
  does it with one idle connection per open list and works with the offline sync; a second
  live path would double the code and the failure modes.
- **A separate "shopping together" page or tab:** the trip card is where the household
  already says where and how it shops; a page would split the list in two places.
- **Assigning single lines to people:** dozens of taps before leaving; departments are what
  people actually split ("du nimmst Gemüse und Milch").
- **Claiming lines live ("Ich nehm's")**: a race between two phones in the same aisle that
  ticking already settles; revisit if people ask.
- **Splitting by recipe:** a recipe's lines are spread over the whole store; walking it
  twice is what splitting should avoid.
- **Location tracking to suggest parts:** privacy cost for a choice people make in a second.
