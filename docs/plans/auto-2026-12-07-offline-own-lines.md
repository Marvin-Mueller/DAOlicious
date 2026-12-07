# Add items to the shopping list offline

Status: done (PR) · Date: 2026-12-07 · Origin: automatic (backlog `offline-own-lines`, idea from #13)

## Problem and benefit

In the shop there is often no reception. Ticking off already works offline (ADR 0017), but
typing "Brot" into the shopping list fails with "No connection" and the item is gone unless
you remember it later. Adding own items offline closes this gap where it matters most.

## Alternatives considered

- **Queue the raw form post and replay it** (background sync): not idempotent, a flaky
  connection could add the line twice; Background Sync is also missing on iOS Safari.
- **Separate endpoint for queued lines**: a second request and token handling for the
  same moment the ticks are sent; one sync post keeps ordering and retry logic in one place.
- **Chosen:** extend the existing sync post with `ownId[i]`/`ownName[i]`; the id is made on
  the device (`crypto.randomUUID`), the server stores it as `o-<id>` and skips known ids.

## Design

- `ShoppingListStore.AddOwnOffline(items, addedBy)`: validates ids (8 to 64 letters,
  digits, hyphens), trims and cuts names like `AddOwn`, skips ids already on the list.
- `POST /einkauf/abgleich`: accepts the new fields next to `key`/`done`; mismatched counts
  or more than `MaxSyncChanges` in total are a 400 as before. The signed-in account is
  recorded as "added by" like for online adds.
- `js/offline.js`: while `navigator.onLine` is false, the add form is caught before
  `js/app.js` shows "No connection"; the line goes to `localStorage` (`dao-shop-own`),
  the field empties, and the line shows in `[data-shop-queued]` with the note
  "Goes on the list as soon as you are online". The existing "Not synced yet" notice covers
  both ticks and added lines. After a successful sync the sent ids are dropped.
- UI texts: `Shopping.Offline.Queued`, `Shopping.Offline.Queued.Note` in all locales; the
  pending notice text now mentions adding.

## Architecture

Runtime only, no ingest. Plain JSON file store as before; no network or LLM. ADR 0017
amended (point 3).

## Tests

- Store: replay adds once, bad ids, empty names and long names.
- Endpoint: offline lines added once on replay, `ownId` without `ownName` rejected.
- E2E `offline.spec.ts`: type an item offline, it shows as queued, lands once online,
  exactly once after reload (phone and desktop).

## Risks

- A line typed offline on two phones appears twice (different ids): same as online.
- Queued lines cannot be ticked off before they are synced (known limit).

## Acceptance criteria

- Offline, adding an item no longer shows an error; the item is visible as waiting.
- Back online, it appears on the list exactly once, for everyone.

## Out of scope

Removing lines offline; ticking off lines that are still queued.
