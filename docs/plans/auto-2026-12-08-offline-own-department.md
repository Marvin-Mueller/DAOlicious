# Plan: keep the picked aisle of own items typed in offline

- Status: in progress
- Date: 2026-12-08
- Origin: automatic (developer agent), "Ideas for later" of #155

## Problem and benefit

On the shopping list, an own item can be added with a department picked by hand
("Dairy", "Bakery", ...). Without a connection, `js/offline.js` keeps the line on the phone
and sends it to `/einkauf/abgleich` later, but only with `ownId` and `ownName`: the picked
department is lost and the server guesses again. In a shop with bad reception the line then
lands in the wrong aisle, and the household's aisle memory (#155) does not learn the pick.

## Design

- `js/offline.js`: when an own line is queued offline, also keep the form's `department`
  value (`""` = automatic). On sync, send `ownDepartment` once per own line (lines queued
  by an older version send `""`).
- `/einkauf/abgleich`: optional field `ownDepartment`. Absent (old phones) = automatic for
  all; present, its count must equal `ownId`'s, else 400. Each line gets
  `OwnEntryDepartment.For(chosen, name)`, exactly like the online form.
- `ShoppingListStore.AddOwnOffline` takes the department per item and returns the device
  ids it really added, so the endpoint remembers a hand-picked aisle
  (`ShoppingAisleMemory.Remember`) only for new lines, never on a replay.

## Architecture

Web layer only (`DAOlicious.Web/Shopping`, `wwwroot/js/offline.js`), runtime path stays
read-only and offline; no new store, no contract change.

## Alternatives

- Store the department in the device id: hacky, mixes two meanings.
- Do nothing, let the person move the line afterwards: the move sheet exists, but the bug
  is silent data loss of what was picked.

## Tests

- Store: department per offline item, returned ids, replay adds and returns nothing.
- Endpoint: picked department kept, missing field = guess, count mismatch = 400, aisle
  memory learns the pick once.
- E2E (phone): pick a department offline, come back online, the line sits in that
  department.

## Acceptance criteria

A line typed in offline with a picked department lands in that department after the sync,
and the next "automatic" add of the same item uses it.

## Out of scope

Moving lines while offline (the move sheet needs the server).
