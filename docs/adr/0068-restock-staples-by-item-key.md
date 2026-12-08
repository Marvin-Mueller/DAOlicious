# 0068. Restocking: staples are a household list of item keys, restock lines come from pantry changes

- Status: accepted
- Date: 2026-12-08
- Extends: [ADR 0040](0040-pantry-as-the-shopping-lists-third-state.md) (pantry),
  [ADR 0049](0049-reminders-one-daily-digest.md) (reminders)

## Context
Wish 47 (direction 47 of [big-directions.md](../plans/big-directions.md#47-restock-the-basics)):
a household with intolerances depends on a few special products (lactose-free milk, oat
cream, a histamine-safe stock) that ordinary shops do not always have and that run out at
the worst moment. The pantry ("Zu Hause", ADR 0040) already knows what is at home, takes
amounts out after cooking and removes a row when it is "aufgebraucht". The shopping list
already carries lines from several origins (`ShoppingEntry.Batch`), and items share one key
(`ShoppingList.KeyOf`) across list, pantry, prices and products. Reminders (ADR 0049) are a
daily digest that is opt-in per person; the push part (30b) is not built yet.
Plan: [auto-2026-12-08-restock-design.md](../plans/auto-2026-12-08-restock-design.md).

## Decision
1. **Staples are their own small household file, keyed like everything else.** A pantry
   row disappears when it is used up, so the mark cannot live on the row. `staples.json`
   (household folder, gate, `DataFiles`, backup, export, 17d isolation) holds per item key:
   display name, department, optional "restock below" amount with unit, and the date the
   last restock line was added. Max 100 staples.
2. **Marked where the item is handled.** The item sheet of "Zu Hause" gets one switch
   "Immer im Haus" and, when the row has a single known amount, an optional "Nachkaufen ab"
   amount in the same unit. The list's item sheet (`ShopMoveAisle`, which already holds product and aisle per item)
   gets the same switch, so
   a staple can be marked before it was ever put away. No settings page.
3. **A restock line comes from a change, not from a timer.** A pure function
   `Restock.Due(staples, before, after)` (in `DAOlicious.Data` next to `Pantry`, no I/O)
   compares the pantry before and after one change and returns the staples that just
   crossed into "low": the row was removed ("aufgebraucht", taken out after cooking), or its
   amount in the staple's unit dropped below "Nachkaufen ab". `PantryStore` calls it inside
   the same write (same gate) and the shopping list store adds one entry per due staple with
   `Batch = "restock"`, no recipe, the staple's department, unless an open line with that
   key is already on the list. Removing that line from the list is respected: the next line
   only comes with the next crossing. Nothing runs in the background; same input, same
   result (dates come in as input).
4. **Shown quietly.** On the list a restock line carries a quiet "Nachkaufen" note, like the
   swap and price notes. On "Zu Hause", a staple that is not at home stays as a
   muted row at the end of its department ("Nicht da · steht auf der Liste" or "Nicht da"),
   so it can be found, put on the list by hand or unmarked. Staples never change a verdict.
5. **Reminders only by opt-in.** When the daily digest (ADR 0049, stage 30b) exists, a
   person who opted in for "Nachkaufen" sees "2 Basics stehen auf der Liste" in it; nothing
   else ever notifies. 47b does not depend on 30b.
6. **Offline.** The switch and the threshold change through the same explicit-state outbox
   as other pantry changes (ADR 0017: "set staple on/off", never "toggle"); restock lines
   are added by the server when the queued pantry change is applied.

## Consequences
- One more household file; the list's file format is unchanged (a known `Batch` value).
- Shopping cost (ADR 0044) counts restock lines like hand-added lines.
- The offline list renders restock lines like own lines; the tag is a known batch.
- "Cook with what is there" (20d) is unaffected: a muted staple row is not "at home".

## Rejected alternatives
- **A staple flag on the pantry row:** lost when the row is used up, which is exactly the
  moment that matters.
- **Checking the pantry on every page view or on a schedule:** either repeats lines the
  household removed or needs a background job and a clock; the crossing rule needs
  neither.
- **Learning staples from purchase frequency:** guesses; the household knows its basics and
  marks them with one tap. May come later as a suggestion, never automatically.
- **A separate "Basics" page or tab:** the tab bar is full and staples belong to the item,
  which already has two sheets.
