# Plan: remember the aisle of own items

Status: implemented in this PR · Date: 2026-12-08 · Origin: automatic (backlog
`own-item-department-memory`, idea from #149)

## Problem and benefit

Own lines on the shopping list ("Kerzen", "Hafermilch") get their department from a
plain guess over the ingredient names the ingest stored (#125). When the guess is wrong,
#149 lets you move the line, but the next week the same item lands in the wrong aisle
again. The household should teach the list once.

## Alternatives considered

- **Store the department on the shopping list entries only**: lost as soon as ticked
  lines are cleared, which is exactly when it would be needed next time.
- **Per market**: walking orders are per market (#102), but which department an item
  belongs to is the same in every store for a household. Kept global; simpler.
- **Learn from recipe lines too**: recipe lines take their department from the ingest;
  a move of such a line is remembered as well (same item key), but only own items added
  on "automatic" read the memory. Recipe lines keep the ingest's department so the
  runtime stays a plain read of stored fields.

## Design

- `Shopping/ShoppingAisleMemory.cs`: `shopping-aisles.json` next to the profiles,
  records `{item, department, at}`, one per item merge key (`ShoppingList.KeyOf`), newest
  500 kept (choosing the same department again refreshes the entry, so items in regular
  use are evicted last), unknown departments ignored. Built from the `HouseholdFolder` and
  its file name and locked on the household gate (ADR 0027); filtered again after save.
- Learnt in `POST /einkauf/gang` (move, only when a line with that key is on the list:
  `ShoppingListStore.Move` returns whether it matched) and in `POST /einkauf/eigener` when a department
  is picked by hand.
- Used in `OwnEntryDepartment.For`: picked department → remembered department → guess.
  That also covers own lines typed offline and synced later.
- Listed in `DataFiles.NextToProfiles` (backup, export ZIP, restore from the ZIP) and in
  `deploy/restore-data.sh`; `docs/architecture.md` table updated.
- No UI change: the existing department picker and move sheet behave as before; only the
  "automatic" result improves.

## Architecture

Web project, `Shopping/` next to the other shopping stores. Runtime path: one small JSON
read per add, no network, no DB scan. A new store, so it follows ADR 0027 right away
(household folder + gate), even before stage 3 moves the older shopping stores.

## Tests

- `ShoppingAisleMemoryTests`: per item ignoring case/spaces, survives a restart, last
  choice wins, re-picking refreshes, unknown departments and empty names ignored, cap of 500.
- `OwnEntryDepartmentTests`: remembered department beats the DB guess.
- Endpoint tests (`ShoppingAisleEndpointsTests`, isolated list): moved line → next
  "automatic" add lands there; a move of a line that is gone teaches nothing.
- E2E: the move sheet itself is covered by `shopping-move-aisle.spec.ts`. The round trip
  (move, clear, add again) stays in the endpoint tests: on the shared E2E list it would have
  to clear every ticked-off line, which races other phone specs.

## Risks

- One household only (like every store today).
- A typo'd item remembered: harmless, the next move overrides it.

## Acceptance criteria

- Moving an own item once is enough; it goes to that department every later time on
  "automatic".
- Backup, export and restore carry the memory.

## Out of scope

- A page to view or reset remembered departments.
- Department per market.
