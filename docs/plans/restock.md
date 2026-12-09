# Restocking: staples are a household list of item keys, restock lines come from pantry changes

> Feature design, formerly ADR 0068 (2026-12-08). Open stages are in [`ideas.md`](../automation/ideas.md); once the feature is live, this plan is deleted and what lasts moves to `docs/features/`.

- Extends: [features/pantry.md](../features/pantry.md) (pantry),
  [ADR 0049](../adr/0049-reminders-one-daily-digest.md) (reminders)

## Context
Wish 47 (direction 47 of [big-directions.md](../plans/big-directions.md#47-restock-the-basics)):
a household with intolerances depends on a few special products (lactose-free milk, oat
cream, a histamine-safe stock) that ordinary shops do not always have and that run out at
the worst moment. The pantry ("Zu Hause", [features/pantry.md](../features/pantry.md)) already knows what is at home, takes
amounts out after cooking and removes a row when it is "aufgebraucht". The shopping list
already carries lines from several origins (`ShoppingEntry.Batch`), and items share one key
(`ShoppingList.KeyOf`) across list, pantry, prices and products. Reminders (ADR 0049) are a
daily digest that is opt-in per person; the push part (30b) is not built yet.
Plan: [restock.md](restock.md).

## Design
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
- Shopping cost ([features/budget.md](../features/budget.md)) counts restock lines like hand-added lines.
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

## Design stage plan

From the design stage (Restock the basics: design (wish 47a)).

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 47a
(`restock-design`), direction 47 of [big-directions.md](big-directions.md#47-restock-the-basics).
Decision: [plans/restock.md](#design).
Mock-up: [`docs/design/mockups/restock.js`](../design/mockups/restock.js).

### Problem and benefit
Special products are the backbone of cooking with intolerances: lactose-free milk, oat
cream, rice noodles. When one runs out, the dinner plan breaks, and these products are not
in every shop. The app already knows when one is used up (pantry, cooking); it only has to
put it back on the list, once, quietly.

### Alternatives considered
- **Flag on the pantry row**, **scheduled checks**, **learned staples**, **a "Basics"
  page**: see [plans/restock.md](#design), "Rejected alternatives".
- **A recurring list line ("every week oat cream"):** buys whether needed or not, and the
  household has the pantry precisely to know.

### Fit (developer.md 4b)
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

### Design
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

### Stages
| Stage | What | State |
|---|---|---|
| 47b part 1 | `Restock` (pure: `Due`, `Lines`, `Set`), `StapleStore` (`staples.json`, `DataFiles`, restore script), the crossing hook in `PantryStore` (every pantry write: use up, take out after cooking, amount change) with `ShoppingListStore.AddRestock` under the household's gate, the switch and threshold in the pantry item sheet, the "Nachkaufen" note on the list, help answer, E2E | built (`auto/restock`) |
| 47b part 2 | The same switch in the list's item sheet (`ShopItemStaple` in `ShopMoveAisle`), the muted "Nicht da" rows on "Zu Hause" with their sheet (`Restock.Shelf`, `PantryAbsentSheet`, `shop-item--absent` in `/design`), "Auf die Liste", the cooking notice line (`PantryCookedEndpoints.Restocked`) | built (`auto/restock-part2`) |
| 47b part 3 (`restock-offline`) | The offline outbox operation "set staple on/off" (ADR 0017, explicit state). Split off in part 2: the pantry itself has no offline path yet (its sheets post online only), so the staple switch needs the pantry's offline sync first, or a list-only operation in `ShoppingSync` for the list sheet's switch | next |

Part 1 already carries the whole loop (mark, run out, line on the list) for items that are at
home; part 2 adds the ways in and out for items that are not at home and the offline path.
Offline until part 3: the switches post online, like every pantry sheet today.

### Stage (47b `restock`, as designed)
One PR: `Restock` (pure) + `StapleStore`, the crossing hook in `PantryStore` (use up, take
out after cooking, amount change), `ShoppingListStore.AddRestock`, both sheet switches,
the threshold field, the list tag, the muted rows, the cooking notice line, offline outbox
operations, `DataFiles` + backup + export, help answer under "Zu Hause", changelog with a
short tour on the switch, feature map. Depends on `pantry-store` (merged).

### Test strategy (for 47b)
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

### Risks
- Surprise lines on the list: always tagged "Nachkaufen", only ever one per crossing, and
  removing them sticks.
- Shared lists while shopping (42): a restock line added mid-trip appears for everyone,
  like any line; acceptable.

### Acceptance criteria (design stage)
[plans/restock.md](#design) accepted, this plan with fit, stage and tests, mock-up of the item sheet, the
muted row and the list line in light and dark with live tokens.

### Out of scope
Learned staples, recurring lines, push notifications (30b), per-market availability, a
staples overview page.
