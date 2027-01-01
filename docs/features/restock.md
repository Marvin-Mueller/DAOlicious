# Restocking the basics

Live since wish 47b (2026-12-09), learned restocking since 2026-12-25. Extends [pantry.md](pantry.md) and
[ADR 0049](../adr/0049-reminders-one-daily-digest.md) (reminders); offline as in
[ADR 0017](../adr/0017-offline-mode.md). Mock-up: [`docs/design/mockups/restock.js`](../design/mockups/restock.js).

A household with intolerances depends on a few special products (lactose-free milk, oat
cream, a histamine-safe stock) that not every shop has and that run out at the worst moment.
What the household buys regularly comes back on the shopping list by itself, once and quietly
(point 7). An item can also be marked as "Immer im Haus"; then it comes back as soon as it runs
out at home.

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

7. **Learned from what is bought.** Most households never switch anything on, so the app
   notices what they buy regularly and how often.
   - **Memory:** `purchases.json` (household folder, gate, `DataFiles`, backup, export) keeps
     the last six purchases per item key, plus the last one only a recipe needed. A purchase is a
     line going from open to ticked off (page, scan, offline sync, native app; a tick the browser
     made offline counts on its own day), or an item of a saved receipt that is on the list at
     that moment, on the receipt's date (no usable date: nothing is learned). Neighbouring days
     are one trip. Opening the line again the same day restores what was known before the tick.
   - **Rhythm:** `BuyingHabits.Rhythm` (`DAOlicious.Data`, pure) needs four purchases of the item
     for its own sake, with similar gaps (one in four may differ, for a holiday) of 3 to 60
     days. Lines only a recipe needed do not count towards it, but they do restart the wait.
     The app does not learn from its own reminder: a purchase its offer brought forward or held
     back counts with the usual gap (`Purchase.Shift`). Buying before the offer or long after it
     still changes the rhythm.
   - **Due:** one day before the usual gap is over. An item still on "Zu Hause" waits half a
     gap longer, not for ever, because things like milk are rarely marked as used up; a staple
     at home follows its own rule (point 3). When it runs out at home, it comes at once, like a
     staple. Three gaps without a purchase end the habit.
   - **When it is worked out:** on reading the list (`ShoppingListStore.RunningLow`), from the
     day and the stored purchases. No background job, no request to anyone. If the
     line cannot be stored, the list is shown without it.
   - **Stocking up:** a line that stocks up at a shop abroad stands for several usual purchases
     (`Purchase.Packs`): it lasts that many gaps, and the gap after it is divided by them
     ([shopping-abroad.md](../plans/shopping-abroad.md), stage 4).
   - **By hand always wins:** a line taken off (or the list emptied) waits a whole gap again;
     after two restock lines removed in a row the app stops, until the item has been bought
     regularly anew. A receipt from before the removal changes nothing about it. Switching "Immer im Haus" off stops it too. An undo takes this back.
   - **In the history:** a line that came by itself is noted there ([history.md](history.md)) and can
     be taken back later, which counts like removing it by hand.
   - **Only what the household buys already:** the line repeats the item's own name, never a new
     product, and it carries no verdict, like a line typed by hand.

## Limits and consequences

- Learning starts with the first tick after the release; older ticks (`market-walks.json`) do
  not say whether a recipe needed the item, so they are not used.
- "Milch" and "Milch 1 l" are two items, as everywhere on the list.

- The list's file format is unchanged (a known `Batch` value); shopping cost counts restock
  lines like hand-added ones; the offline list renders them like own lines.
- "Cook with what is there" ignores muted staple rows: they are not at home.

## Rejected alternatives

- **A staple flag on the pantry row:** lost when the row is used up, the moment that matters.
- **Checking the pantry on every page view or on a schedule:** repeats lines the household
  removed, or needs a background job. Point 7 reads the clock, but remembers removals.
- **Asking before a learned line is added:** one more question per item; a wrong line is one
  swipe. (Learning was rejected here at first as guessing; the maintainer decided for it on
  2026-12-25, with the careful rules of point 7.)
- **A separate "Basics" page or tab:** the tab bar is full and staples belong to the item.
- **A recurring list line ("every week oat cream"):** buys whether needed or not.
