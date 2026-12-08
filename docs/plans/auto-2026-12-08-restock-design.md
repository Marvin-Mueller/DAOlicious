# Restock the basics: design (wish 47a)

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 47a
(`restock-design`), direction 47 of [big-directions.md](big-directions.md#47-restock-the-basics).
Decision: [ADR 0068](../adr/0068-restock-staples-as-a-pantry-flag.md).
Mock-up: [`docs/design/mockups/restock.js`](../design/mockups/restock.js).

## Problem and benefit
Special products are the backbone of cooking with intolerances: lactose-free milk, oat
cream, rice noodles. When one runs out, the dinner plan breaks, and these products are not
in every shop. The app already knows when one is used up (pantry, cooking); it only has to
put it back on the list, once, quietly.

## Alternatives considered
- **Flag on the pantry row**, **scheduled checks**, **learned staples**, **a "Basics"
  page**: see ADR 0068, "Rejected alternatives".
- **A recurring list line ("every week oat cream"):** buys whether needed or not, and the
  household has the pantry precisely to know.

## Fit (developer.md 4b)
Walked against `/einkauf` (list, item sheet, "Erledigt"/"Einräumen") and `/einkauf/zuhause`
(item sheet, "aufgebraucht", "Was ist aufgebraucht?" after cooking).
1. **Flow and navigation:** marking happens in the two sheets where an item is handled
   already (the pantry item sheet `PantryItemSheet`, and the list's item sheet `ShopMoveAisle`, which already holds what the household remembers per item: product and aisle); the effect appears in the list. No new
   page, tab, header button or settings section.
2. **Concepts:** the item key (`ShoppingList.KeyOf`), departments and list origins
   (`Batch`) are reused; the only new concept is "staple" (de: "Immer im Haus", short tag
   "Nachkaufen"). Reminders stay ADR 0049's opt-in digest.
3. **Design system:** `.toggle` switch, `.field`/`.input` for the threshold, a
   `shop-item__note` for the "Nachkaufen" tag, a muted `shop-item` state for
   staples not at home (new modifier `shop-item--absent`, added to `/design` in 47b with its
   contrast check).
4. **Code architecture:** pure `Restock` next to `Pantry` in `DAOlicious.Data`;
   `StapleStore` next to `PantryStore` in `Web/Shopping/`, wired in `HouseholdStores`;
   `PantryStore` writes call `Restock.Due` and hand due staples to `ShoppingListStore`
   (one new method `AddRestock`). No ingest, no schema change, no network.

## Design
- **Item sheet ("Zu Hause")**: below "Geöffnet am", a switch "Immer im Haus" with the hint
  "Kommt auf die Liste, sobald es aufgebraucht ist." When on and the row has one amount, a
  field "Nachkaufen ab" with the row's unit ("1 l"), hint "Leer lassen: erst wenn es
  aufgebraucht ist."
- **Item sheet of the list** (`ShopMoveAisle`, under the product): the same switch, without the threshold (no amount at home yet).
- **List**: a restock line reads like an own line with a quiet note "Nachkaufen"
  (`shop-item__note`, as the swap and price notes); ticking and "Einräumen" work as for
  every line.
- **"Zu Hause"**: a staple not at home is a muted row at the end of its department, name
  plus "Nicht da · steht auf der Liste" (or "Nicht da" after the line was removed); tapping
  it opens the sheet with "Auf die Liste" and the switch.
- **After cooking** ("Was ist aufgebraucht?"): a staple that just ran out gets a one-line
  confirmation in the success notice: "Hafercreme steht wieder auf der Liste."

Texts (draft wording, de): "Immer im Haus", "Kommt auf die Liste, sobald es aufgebraucht
ist.", "Nachkaufen ab", "Leer lassen: erst wenn es aufgebraucht ist.", "Nachkaufen",
"Nicht da", "Nicht da · steht auf der Liste", "Auf die Liste", "{0} steht wieder auf der
Liste." All as keys in de, en, es, gsw-zh, gsw-be in 47b.

## Stage (47b `restock`)
One PR: `Restock` (pure) + `StapleStore`, the crossing hook in `PantryStore` (use up, take
out after cooking, amount change), `ShoppingListStore.AddRestock`, both sheet switches,
the threshold field, the list tag, the muted rows, the cooking notice line, offline outbox
operations, `DataFiles` + backup + export, help answer under "Zu Hause", changelog with a
short tour on the switch, feature map. Depends on `pantry-store` (merged).

## Test strategy (for 47b)
- Unit `Restock.Due`: removed row, amount below threshold in the same unit, other unit
  ignored, already below before (no second line), not a staple, staple without threshold
  only on removal.
- Unit store: no duplicate when an open line exists; a removed restock line is not re-added
  until the next crossing; limits; backup round-trip includes `staples.json`.
- Web: endpoints with antiforgery, household boundary (17d suite gets the new file).
- E2E (phone, fresh household): mark an item "Immer im Haus" on "Zu Hause", tap
  "Aufgebraucht", see the muted row and the "Nachkaufen" line on the list; tick and put it
  away, the row is back to normal. Add the sheet to `sheets.spec.ts` if the page list
  changes.

## Risks
- Surprise lines on the list: always tagged "Nachkaufen", only ever one per crossing, and
  removing them sticks.
- Shared lists while shopping (42): a restock line added mid-trip appears for everyone,
  like any line; acceptable.

## Acceptance criteria (design stage)
ADR 0068 accepted, this plan with fit, stage and tests, mock-up of the item sheet, the
muted row and the list line in light and dark with live tokens.

## Out of scope
Learned staples, recurring lines, push notifications (30b), per-market availability, a
staples overview page.
