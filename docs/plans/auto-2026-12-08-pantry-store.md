# Pantry: "Zu Hause" in the Shopping tab (wish 20b, part 1)

- Status: built (part 1), automatic (developer agent)
- Date: 2026-12-08
- Origin: Marvin's wish 20b ([big-directions.md](big-directions.md#20-pantry)); design in
  [auto-2026-12-08-pantry-design.md](auto-2026-12-08-pantry-design.md) and
  [ADR 0040](../adr/0040-pantry-as-the-shopping-lists-third-state.md)

## Problem and benefit

The app forgets an item the moment it is ticked off and removed from the list. The household
wants to know what is at home, how much is left and since when a pack is open (histamine
rises in opened fish, cheese and sauces), without typing the shop twice.

## Alternatives considered

Everything in ADR 0040 ("Rejected alternatives"). For this stage also: one shared item sheet
filled by script (like the list's move sheet) instead of one small sheet per row. Rejected
for now: a pantry has tens of rows, server-rendered sheets need no script, work with enhanced
navigation and keep the values right after each save; if pantries grow large, the shared
sheet is the later optimisation.

## Fit

1. **Flow and navigation:** no new tab. `/einkauf` gets a `.segmented` link switch
   "Liste · Zu Hause" under the title; "Zu Hause" is `/einkauf/zuhause`, the Shopping tab stays
   active (prefix match in `NavMenu`). Items come in where the trip ends: the "Erledigt"
   block's "Erledigtes entfernen" becomes "Einräumen" (secondary) plus "Nur entfernen" (quiet).
2. **Concepts:** no second item model: the row key is `ShoppingList.KeyOf`, the department is
   the list's (ADR 0024) and own entries use the same `OwnEntryDepartment` guess and
   `ShopAddDepartment` picker. "Opened" is the only new idea.
3. **Design system:** reuses `.segmented` (link variant as on the home page), `.shop-add`,
   `.shop-group`, `.shop-item`, the bottom sheet with `data-close-sheet`, `EmptyState`.
   New: a `home` icon and one small CSS file (`css/pantry.css`) for the row chevron and the
   sheet's amount/unit grid.
4. **Code architecture:** pure rules in `DAOlicious.Data/Pantry.cs` next to `ShoppingList`
   (put away, add, update, use up, group, format; dates as input). `Web/Shopping/PantryStore`
   writes `pantry.json` in the household folder under its gate, resolves per request
   (`HouseholdStores`, ADR 0036) and is in `DataFiles` (backup, export, restore) and
   `deploy/restore-data.sh`. Endpoints in their own `PantryEndpoints`. Runtime stays file
   reads and writes only.

## Design

- **Model:** `PantryItem(Key, Name, Amounts, Department, Added, Opened, Source)`, amounts as a
  list of `PantryAmount(Amount, Unit)` so "500 g + 1 Stück" from two recipes stays exact.
  Putting an item away that is already at home adds same-unit amounts, sets `Added` to today
  and keeps `Opened` (the open pack is still there).
- **List:** `ShopViewSwitch` (with the count at home), `ShopDoneActions` in the "Erledigt"
  block. `ShoppingListStore.TakeDone()` removes and returns the ticked entries in one step.
- **Zu Hause:** title and subtitle ("9 Sachen zu Hause · 2 davon offen"), add field with
  department, rows by department with amount and "seit Mo" / "offen seit 3. Dez.", each row
  opens `PantryItemSheet`: amount + unit, "Geöffnet am" (date, max today), Save, "Aufgebraucht".
  Empty state with a way back to the list.
- **Offline:** `/einkauf/zuhause` is kept by the service worker like the list (read offline).
  Changes offline are not queued yet (see "Out of scope").

## Test strategy

- `PantryTests` (Data): merge and sum per unit, re-stock keeps opened date, unknown amounts,
  add by hand ignores doubles, update/clear, use up, grouping order, culture formatting.
- `PantryEndpointsTests` (Web): put away moves only ticked lines, add + edit + page text +
  use up, unreadable amount changes nothing, empty state and the switch link.
- `DataFilesTests` covers `pantry.json` in the backup automatically.
- E2E `pantry.spec.ts` (phone): add, tick, "Einräumen", row at home, sheet with amount and
  opened date, "Aufgebraucht", back to the list; `sheets.spec.ts` gets the new page.

## Risks

- Amount units are free text from recipes; summing is per unit spelling (case-insensitive).
  Good enough for display; 20b part 2 asks instead of guessing when units differ.

## Acceptance criteria

- Ticked lines go home with one tap and leave the list; untouched lines stay.
- "Zu Hause" lists items by department with amount and date; the sheet edits amount and
  opened date and removes used-up items.
- `pantry.json` is per household and in backup, export and restore.

## Out of scope (next stages)

- **20b part 2:** "Was ist aufgebraucht?" after cooking (cooking mode end, "Gekocht" in the
  diary) and offline changes through the outbox (ADR 0017).
- 20c scan into the pantry, 20d "cook with what I have" and storage-rule hints.
