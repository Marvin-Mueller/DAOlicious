# 0027. Household data: plain JSON files in one household folder behind one gate

- Status: accepted
- Date: 2026-12-07

## Context

The household's state (people, groups, accounts, shopping list and trip, share link,
week plan, diary, markets, favourites, market notes, walking orders, recipe extras) lives
in eleven JSON files next to the profiles. Each file has its own store class with its own
lock and cache (`JsonListFile<T>`), and `Program.cs` built every path by hand. Three
things follow from that (architecture review 2026-12-07):

- **No step across stores.** Deleting a person changes the profiles, the diary and the
  accounts under three different locks; a parallel request can see the half-done state.
- **One household only.** Every path is "next to the profiles"; a second household has
  nowhere to go.
- **No schema version.** A format change can only be handled by tolerant reading.

Two directions were on the table: an own SQLite file `household.db`, or keeping the JSON
files behind one shared abstraction.

## Decision

The JSON files stay. They are grouped in a **household folder** (`HouseholdFolder`, in
`DAOlicious.Web/Household/`):

- The folder knows its directory and builds every data file path (`PathOf`), so the file
  names stay the ones `DataFiles`, the backup, the export, the ZIP restore and
  `deploy/restore-data.sh` already know. Today the folder is the directory next to the
  profiles; nothing on the volume moves.
- The folder owns **one gate** (a re-entrant `Lock`). Every store of the household takes
  it instead of a lock of its own, so a step that changes several stores (delete a person)
  can hold the gate around all of them.
- A **second household** later gets a folder of its own (e.g. `households/<id>/`) with the
  same file names; the existing folder becomes the first household. Stores are then
  resolved per household instead of as singletons.
- A **schema version** comes with the first format change that needs it: a small
  `household.json` in the folder (`{"schemaVersion": n}`) and migrations that run once on
  start, oldest first. Until then the files keep their tolerant reading.

The stores move onto the folder one per pull request (week plan first), so each move stays
small and reviewable and parallel work keeps compiling.

## Consequences

- Backup, export, restore and the Python reader of `recipe-extras.json` (`trash.py`) need
  no change: the files and their format stay.
- All writes of a household are serialised by one lock. For one household with a handful
  of people that is not a bottleneck; reads are served from the per-file cache.
- A crash between two file writes of one step can still leave the second file unchanged
  (no transaction on disk). Steps that span stores should write the file that makes the
  step visible last (when deleting a person: diary and accounts first, the person last),
  and readers keep tolerating dangling ids.
- New stores take a `HouseholdFolder` and their file name, never a full path.

## Rejected alternatives

- **`household.db` (SQLite)**: real transactions and a `household_id` column, but every
  store, the backup, the export, the ZIP restore, `restore-data.sh` and the Python reader
  would change at once, and the data would no longer be readable as files. The write volume
  of a household does not need it. Worth revisiting if households share data with each other
  or the files grow past a few MB.
- **A generic `JsonStore<T>` with a version envelope in every file**: changes every file
  format (export and restore read them as plain arrays) for a version that one manifest
  file per folder gives as well.
