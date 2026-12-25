# The list learns the way through each store

> Live since 2026-12-10. The structural decision (tick log, "how long ago" in the sync,
> learning on the runtime path) is [ADR 0079](../adr/0079-learned-walking-order.md).

## What it does
The shopping list (`/shopping`) learns how each store is laid out from the order in which the
household ticks lines off, and shows the lines in that order the next time, one after the
other inside each department heading. It needs no setup and works for the whole household.

## Where it lives
- **Nothing new on the list.** The list simply comes in a better order. An aisle written down
  is no note on the row (market and aisle only as headings, declutter 2026-12-10); it keeps
  the items of one aisle together and shows in the item sheet.
- **Item sheet** ("⋯" > "Artikel anpassen", then the
  button on a line, `ShopMoveAisle`): with a market chosen for the
  trip, one field "Gang bei <market>" (`ShopItemAisle`). Empty clears it.
- **"Laufweg" sheet** on the trip card (`WalkOrderSheet`): shows the order the list follows (up, down, or dragged by the grip),
  says how many trips it learnt from, and offers "Gelerntes vergessen". Moving a department
  by hand starts from the learnt order and then wins; "Gelernte Reihenfolge" goes back to it.
- **Without a market chosen** the household's ticks still teach one general order, used only
  while no market is chosen.

## Rules
- Offline trips count: the phone notes when each line was ticked and sends how long ago with
  the next sync (ADR 0017, ADR 0079).
- Items move after one trip, departments after two. Quick ticks at home (under 2 minutes or
  fewer than 3 lines) teach nothing; ticking a line back drops its tick.
- A store never walked uses the default order: fruit and vegetables first, shelf goods in
  the middle, chilled and frozen last.
- "Shopping together" (42b) cuts the departments in the same learnt order.

## Limits
- No map and no positions inside the store: the order is a sequence, not metres (which store it
  is can come from the phone, [in-store.md](in-store.md)). A sketch map from motion
  sensors is wish 18h for the native app.
- Aisles need a connection to be written down; ticks do not.
- The native app's outbox (`/api/app/v1`) sends no tick times yet, so its trips teach nothing
  until it does.
