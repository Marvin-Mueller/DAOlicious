# Plan: one store for household data

Status: stage 1 in review · Date: 2026-12-07 · Origin: automatic (backlog entry
`household-store`, architecture review 2026-12-07) · Decision: [ADR 0027](../adr/0027-household-data-folder.md)

## Problem and benefit

Household data lives in eleven JSON files, each behind its own store, lock and cache,
with no step across files and room for only one household. Before a second household
(or any feature that changes several stores in one step) the data needs one owner.
Benefit: consistent multi-store changes (delete a person), one place that knows the
household's files, a clear path to more than one household and to schema versions.

## Alternatives considered

- Own `household.db` (SQLite): rejected for now, see ADR 0027 (changes backup, export,
  restore, Python reader at once; write volume does not need it).
- Version envelope in every file: rejected, changes every file format for nothing a
  manifest file cannot give.

## Design

- `DAOlicious.Web/Household/HouseholdFolder.cs`: directory, `PathOf(fileName)` (plain
  file names only), one re-entrant `Gate`, `ListFile<T>(fileName)` for stores.
- `Program.cs` registers the folder once (directory next to the profiles, as before) and
  builds every household file path through it.
- Stage 1 moves the **week plan** (`MealPlanStore`) onto the folder and its gate. Its
  file name and format stay.

## Stages

| Stage | Content | Status |
|---|---|---|
| 1 | ADR 0027, `HouseholdFolder`, paths in `Program.cs`, week plan on the gate | this PR |
| 2 | People, diary and accounts on the gate; "delete a person" as one step under the gate | [plan](auto-2026-12-08-household-gate-people.md) |
| 3 | Remaining stores (shopping list and trip, share link, markets, notes, walking orders, groups, recipe extras) | idea for later |
| 4 | `household.json` with a schema version and start-up migrations, with the first format change | when needed |
| 5 | Second household: folder per household, stores resolved per request | with multi-household |

## Architecture

All in `DAOlicious.Web` (household state is web-app state, `docs/architecture.md`). No new
project, no new dependency, no change to the data contract or the runtime path; nothing
in the ingest changes. The data files and their format stay, so the existing volume works
unchanged (no migration).

## Test strategy

`HouseholdFolderTests`: paths stay inside the folder (no `..` or sub-directories), the week
plan writes into the folder, and a change of the week plan waits while another thread holds
the household gate (and the gate is re-entrant). Existing week plan and diary tests run
against the folder.

## Risks

- One lock for all stores: a slow store could hold up others. Stores only do small file
  I/O under the lock; no network or recipe DB inside.
- Re-entrancy: `System.Threading.Lock` is re-entrant on the same thread, so holding the gate
  around several stores cannot deadlock.

## Acceptance criteria

- ADR 0027 accepted, architecture page updated.
- Week plan reads and writes `meal-plan.json` exactly as before, under the household gate.
- All suites green.

## Out of scope

Moving the other stores, a schema version file, more than one household.
