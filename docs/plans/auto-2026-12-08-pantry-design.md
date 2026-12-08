# Pantry: design (wish 20a)

- Status: design done (docs only), automatic (developer agent)
- Date: 2026-12-08
- Origin: Marvin's wish 20a ([big-directions.md](big-directions.md#20-pantry)); decision in
  [ADR 0040](../adr/0040-pantry-as-the-shopping-lists-third-state.md); mock-up
  `docs/design/mockups/pantry.js`

Docs only, no code. This stage fixes where the pantry lives and how items get in and out,
so 20b to 20d (and meal prep 24, restock 47) can be built without re-deciding.

## Problem and benefit

The household wants to know what is at home, cook from it and not keep an opened fish can
or cheese too long (histamine rises). Today the app forgets everything the moment a line is
ticked off and removed. A separate inventory would mean typing the shop twice.

## Alternatives considered

Pantry as its own tab or settings page, pantry rows inside `shopping-list.json`, guessing
stock from every tick, exact amounts everywhere, best-before dates per item. Reasons in
ADR 0040, "Rejected alternatives".

## Fit

Walked the shopping flow in the running app with demo data (two recipes on the list, lines
ticked off, the "Erledigt" block, markets, prices).

1. **Flow and navigation:** the pantry is the end of the shopping flow, so it lives in the
   Shopping tab: a `.segmented` "Liste · Zu Hause" under the title of `/einkauf`, "Zu Hause"
   on `/einkauf/zuhause` with the same tab active. Items come in where the trip ends (the
   "Erledigt" block gets "Einräumen" next to "Preise notieren"), go out where cooking ends
   (cooking mode, "Gekocht"). No new tab (the bar is full), no settings section.
2. **Concepts:** no second item model: the item key (`ShoppingList.KeyOf`, `PerItem`), the
   department (ADR 0024) and the product (11c) are reused; storage rules are one knowledge
   file shared with meal prep (24). "Opened" is the only new idea, and frozen portions (24c)
   reuse the same row with a frozen date instead of a freezer list.
3. **Design system:** existing blocks carry it: `.segmented` (2 equivalent views), `.shop-add`,
   department groups `.shop-group`, rows like `.shop-item` with a chevron (they open a
   sheet instead of ticking), the bottom sheet for "Was ist aufgebraucht?". One new pattern:
   a **quiet hint line** with a clock icon in `--color-text-2` (opened too long). It goes into
   `docs/design/README.md` and `/design` when 20d builds it, so it is never coloured like the
   traffic light.
4. **Code architecture:** `PantryStore` (`Web/Shopping/`, household folder, gate) like the
   other per-household JSON stores; pure rules (`Pantry.TakeOut`, `OpenedTooLong`) in
   `DAOlicious.Data` next to `ShoppingList`; storage rules exported by the ingest into the
   recipe DB (contract change, `change-schema`, ADR 0026) and read through `IRecipeQuery`
   like departments. The runtime stays a lookup over stored data with today's date as input
   (ADR 0001).

## Design

- **Liste** (mock-up state `list`): the switch shows "Zu Hause · 9"; the "Erledigt" block
  gets "Einräumen" (secondary) with one hint line and "Nur entfernen" (quiet). The success
  notice "Alles erledigt" points to "Einräumen" instead of "entfernen".
- **Zu Hause** (state `home`): title "Zu Hause", subtitle "9 Sachen, 2 davon offen"; add
  field "Was ist zu Hause?"; a row "Kochen mit dem, was da ist · 3 Rezepte passen für
  Standard, 1 fast" (20d); items by department with amount and "seit Mo" or "offen seit
  Do"; opened items with a rule show one quiet hint ("Seit 5 Tagen offen: gereift und
  offen steigt Histamin. Bald aufbrauchen."). Empty state: basket drawing, "Noch nichts zu
  Hause. Nach dem Einkauf: Erledigtes einräumen."
- **Nach dem Kochen** (state `cooked`): sheet "Was ist aufgebraucht?": recipe and portions,
  rows with what was taken out automatically, checkbox = "ganz aufgebraucht", "Speichern"
  (primary) and "Nichts ändern".
- **Item sheet** (20b): amount, "Geöffnet am" (date, default today), "Aufgebraucht",
  department; the same sheet pattern as the list's item sheet.

Data, rules and offline: ADR 0040 points 1, 4, 5, 7.

## Stages (unchanged order)

| Stage | What it builds |
|---|---|
| 20b `pantry-store` | `pantry.json` + `PantryStore`, "Liste · Zu Hause", "Einräumen", add by hand, item sheet, take out after cooking, export/restore, offline read |
| 20c `pantry-scan` | scanned product without a list line goes in |
| 20d `pantry-recipes` | "Kochen mit dem, was da ist" filter; `storage-rules.json` with sources, export at ingest, opened hint |

## Visual check (mock-up)

Rendered with `docs/design/mockups/pantry.js` on demo data at 390 px, light and dark, all
three states: no horizontal scroll, no console error, tap targets ≥ 44 px. Self-critique
applied: the first draft showed opened hints in the red "no substitute" style, which read
as a verdict; now they are a quiet `--color-text-2` line with a clock icon. Rows first had
the chevron right after short names; now it sits at the right edge. The cooked sheet first
left the checkbox meaning open; the hint now says "Haken heisst: ganz aufgebraucht".

## Test strategy

Docs only (links checked in CI). For 20b to 20d: unit tests for the pure rules (take out
same-unit amounts, never below zero, opened-too-long by date), store tests (household gate,
restore), a phone E2E for "Einräumen", the item sheet and the cooked sheet, and the a11y
gate on `/einkauf/zuhause` light and dark.

## Risks

- Amount matching between recipe units and pack units is coarse; the cooked sheet asks
  instead of guessing, which can feel like a chore if it asks too much. 20b caps it to the
  items the recipe really used and remembers nothing else.
- Storage rules need sources per food; without enough rows the hint is rare. That is
  accepted: no rule without a source.

## Acceptance criteria

- ADR 0040 fixes the place (Shopping tab switch), the model (third state, own household
  file, shared item key), in and out flows, storage rules and offline behaviour, with
  alternatives.
- The mock-up shows list, at home and after cooking in light and dark.
- For 20d: every row of `storage-rules.json` carries a source, the stricter
  histamine-sensitive value included; a row without one fails the knowledge base tests.
- No code, no new account, no cost.

## Out of scope

Any code; best-before dates; stock levels shared with other households; automatic
re-ordering (restock 47 decides that on this model).
