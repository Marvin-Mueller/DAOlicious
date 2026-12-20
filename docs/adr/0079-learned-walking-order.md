# 0079. Walking order learnt from ticks, kept as a household tick log

- Status: accepted
- Date: 2026-12-10

## Context
The maintainer wants the shopping list to follow the way through each store without setting it up
(2026-12-10). A real in-store map with positions is out of reach for a web app: GPS is far
too coarse indoors, and an installed PWA on iOS may use neither Bluetooth nor Wi-Fi for
location; the retailers publish no floor plans (research in the project notes, ADR 0024
"Rejected alternatives"). What the app does see is the order and the timing in which a
household ticks lines off, online and offline (ADR 0017). Until now the list knew only one
default department order and a walking order per market set by hand (ADR 0024, wish 6).

## Decision
How it looks and works for people: [features/learned-walk.md](../features/learned-walk.md).

1. **A tick log per household**, `market-walks.json` next to `market-walk-orders.json`
   (`MarketWalkOrderStore`, in the backup and the export): market id, item key, department
   and time of every line ticked off. The market is the line's own market when it is one of
   the household's, else the trip's current market, else none (empty id: the list's order
   when no market is chosen). At most 400 ticks per market, 4000 in all. Ticking a line back
   to open within 20 minutes drops its latest tick. Aisles written down per item and market
   ("4", "Kühlregal") live beside it in `market-aisles.json` (at most 1000).
2. **The device sends how long ago**, not a time: `js/offline.js` notes when each line was
   ticked and sends `walkKey[i]`/`walkAgo[i]` (milliseconds) with the ticks in the same
   sync post. A phone with a wrong clock and a trip ticked offline in a basement keep their
   spacing. Replays within a minute are skipped.
3. **Learning is a pure function on the runtime path** (`WalkLearning`, DAOlicious.Runtime,
   shared with the app): the log is split into trips at pauses over 20 minutes; a trip counts
   with at least 3 lines over at least 2 minutes (quick ticks at home are no trip). A line's
   position in a trip is the mean of its place in the order and the share of the trip's time
   passed, so a long wait at the counter does not push everything after it to the end. The
   latest 8 trips count, each older trip weighing 0.75 of the next. Items move after one trip,
   departments after two. A few hundred ticks are read per page render: no scoring, no
   knowledge base, no network (ADR 0001 holds).
4. **Precedence**: an order set by hand wins over the learnt one for the departments; inside
   a department lines always follow the learnt positions, then the aisle written down (an
   item never ticked there takes the mean position of its aisle), then the list's order.
   Moving a department by hand starts from the order the list shows. "Gelerntes vergessen"
   drops a market's ticks.
5. **A better default for an unwalked store**: produce, bakery, shelf goods (pantry, spices,
   drinks), then meat and fish, dairy, chilled, frozen. Cold things last. Same list in
   `ShoppingDepartments.Order` and `departments.json` (ADR 0024 test on both sides).

## Consequences
- The list gets better with every trip without a setup step, for everyone in the household,
  also on phones that were offline in the store.
- The tick log is household data like the market notes; it says when the household shopped
  where. It never leaves the household's folder and is cleared with the household.
- Older phones without the new script send no times: their ticks teach nothing until the
  service worker updates them (at least daily).
- A household that ticks lines in the wrong order teaches a wrong order; the hand-set order,
  "Gelerntes vergessen" and the decay of old trips correct it.
- The department order change re-rates stored recipes once on deploy (ingest rules stamp,
  ADR 0019); the department of every line stays the same.

## Rejected alternatives
- **A real map with positions** (motion sensors, Bluetooth beacons, Wi-Fi): not reachable from
  an iPhone web app; noted as a wish for the native app ([big-directions](../plans/big-directions.md)).
- **Server time at arrival instead of "how long ago"**: an offline trip would arrive as one
  burst and teach nothing.
- **Storing only a running average per item instead of the log**: a slip of the finger could
  not be taken back, and changing the rule later would need the raw ticks anyway.
- **One learnt order per chain**: branches of one chain differ; per store is what people walk.
- **An LLM or a guessed per-chain floor plan**: no source, non-deterministic, and a guessed
  order would mislead (ADR 0024).
