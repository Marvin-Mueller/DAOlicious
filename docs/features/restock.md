# Restocking the basics

Live since wish 47b (2026-12-09). Extends [pantry.md](pantry.md) and
[ADR 0049](../adr/0049-reminders-one-daily-digest.md) (reminders); offline as in
[ADR 0017](../adr/0017-offline-mode.md). Mock-up: [`docs/design/mockups/restock.js`](../design/mockups/restock.js).

A household with intolerances depends on a few special products (lactose-free milk, oat
cream, a histamine-safe stock) that not every shop has and that run out at the worst moment.
The household marks them once as "Immer im Haus"; when one runs out at home, it goes back on
the shopping list by itself, once and quietly.

## How it works

1. **Staples are their own small household file, keyed like everything else.** A pantry
   row disappears when it is used up, so the mark cannot live on the row. `staples.json`
   (household folder, gate, `DataFiles`, backup, export) holds per item key
   (`ShoppingList.KeyOf`): display name, department, optional "Nachkaufen ab" amount with
   unit. At most 100 staples.
2. **Marked where the item is handled.** The pantry item sheet (`PantryItemSheet`) has the
   switch "Immer im Haus" and, when the row has one known amount, "Nachkaufen ab" in that
   unit. The list's item sheet (`ShopMoveAisle` → `ShopItemStaple`) has the same switch
   without a threshold, so a staple can be marked before it was ever at home; switching it
   on there keeps a threshold set at home. No settings page.
3. **A restock line comes from a change, not from a timer.** The pure
   `Restock.Due(staples, before, after)` (`DAOlicious.Data`) compares the pantry before and
   after one change and returns the staples that just crossed into "low": the row was
   removed (used up, taken out after cooking) or its amount in the staple's unit dropped
   below the threshold. `PantryStore` calls it inside the same write and
   `ShoppingListStore.AddRestock` adds one line per due staple with `Batch = "restock"`,
   unless an open line with that key is already there. A removed restock line stays removed
   until the next crossing. Nothing runs in the background.
4. **Shown quietly.** A restock line carries the note "Nachkaufen". On "Zu Hause" a staple
   that is not at home is a muted row at the end of its department (`shop-item--absent`,
   "Nicht da" or "Nicht da · steht auf der Liste"); its sheet (`PantryAbsentSheet`) offers
   "Auf die Liste" and the switch. After cooking, a staple that ran out gets one line in the
   success notice. Staples never change a verdict.
5. **Reminders only by opt-in.** When the daily digest (ADR 0049, stage 30b) exists, it may
   name restock lines for people who opted in; nothing else ever notifies.
6. **Offline.** The list sheet's switch works without a connection: `js/offline.js` keeps
   it per line key as an explicit state (an entry of the outbox, `js/outbox.js`; last switch wins) and sends it
   with the next shopping-list sync (`stapleName`/`stapleDepartment`/`stapleOn` on
   `/shopping/sync`; `Staples` in the native app's `/shopping-list/sync`), applied by
   `ShoppingSync` with the same rule as the online switch, so a replay changes nothing. The
   pantry sheets (switch and threshold) post online only, like every pantry change; they
   move to the outbox together with the pantry when the pantry gets an offline path.

## Limits and consequences

- The list's file format is unchanged (a known `Batch` value); shopping cost counts restock
  lines like hand-added ones; the offline list renders them like own lines.
- "Cook with what is there" ignores muted staple rows: they are not at home.

## Rejected alternatives

- **A staple flag on the pantry row:** lost when the row is used up, the moment that matters.
- **Checking the pantry on every page view or on a schedule:** repeats lines the household
  removed, or needs a background job and a clock; the crossing rule needs neither.
- **Learning staples from purchase frequency:** guesses; the household knows its basics.
  May come later as a suggestion, never automatically.
- **A separate "Basics" page or tab:** the tab bar is full and staples belong to the item.
- **A recurring list line ("every week oat cream"):** buys whether needed or not.
