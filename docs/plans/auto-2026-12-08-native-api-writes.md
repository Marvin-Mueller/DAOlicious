# Native app API: writes and sync (wish 18b, part 2)

- Status: built, automatic (developer agent)
- Date: 2026-12-08
- Origin: Marvin's wish 18b· (part 2 of #264); ADR 0037 point 4;
  part 1: [auto-2026-12-08-native-api.md](auto-2026-12-08-native-api.md)

## Problem and benefit

Part 1 gave the native app (18c) a sign-in and read-only recipes, people and groups. The
app's main screens also include the shopping trip, the week plan and a diary entry, and
ADR 0037 point 4 wants them to work offline: ticks, plan changes and diary entries go into a
local outbox and sync later. Without write routes, 18c could only show recipes.

## Alternatives considered

- **One generic sync endpoint for every store** (a change log with entity names): a second
  write path next to the stores' own rules (window of the plan, diary access, merged
  shopping keys); each route would re-implement them behind a switch on strings.
- **Single-change REST routes** (`PUT /shopping-list/lines/{key}`, …): an outbox of 40
  ticks would need 40 round trips on a weak connection in the shop; a batch per area keeps
  the order and costs one request.
- **Last-write-wins by device timestamps**: device clocks drift; the PWA sync already
  settled on explicit states in order of sending (ADR 0017), which the app reuses.

## Fit

1. **Flow and navigation:** no page changes; the routes sit under the existing
   `/api/app/v1` group with its device-token filter.
2. **Concepts:** no new store or setting. The shopping sync is the PWA's offline sync
   (ADR 0017), moved into `Shopping/ShoppingSync.cs` and used by both callers. Plan changes
   go through `MealPlanStore` with the page's rules (`CanPlan`, `MealPlan.MaxPerDay`, party
   keys resolved by `AudienceResolver`). Diary entries go through `DiaryAccess` (ADR 0025)
   and `DiaryStore.Restore`, which already adds each id once for visible people only.
3. **Design system:** n/a (no UI).
4. **Code architecture:** `Api/AppApiSync.cs` (shopping list, week plan),
   `Api/AppApiDiary.cs` (diary), contracts in `Api/AppApiSyncContracts.cs`. The device-token
   filter now also fixes the request's account and household
   (`HouseholdRegistry.Pin`), so the stores resolved after it belong to the token's
   household and `DiaryAccess` sees the account; this closes a gap of part 1 where
   `/household` took its stores before the token check. Runtime stays read and write of
   stored data only: no import, scoring or network (ADR 0001).

## Design

Every sync answers with the fresh state of its area, so the app replaces its cache in the
same round trip.

- `GET /shopping-list`: `{version, tripMarketId, lines}` with the merged lines of the web
  page (`ShoppingList.Merge`). `POST /shopping-list/sync`
  `{ticks: [{key, done}], own: [{id, name, department}]}`: own lines added once per device
  id, then explicit states per line key. At most 500 changes.
- `GET /week-plan`: `{today, lastDay, meals}`. `POST /week-plan/sync`
  `{changes: [{kind: Plan|Remove|Leftovers, id, day, meal, recipeId, party, leftovers}]}`
  applied in order; the answer lists the positions it could not apply (past or outside the
  window, unknown recipe, day full). Removing or marking a meal that is already gone counts as
  done, so a replay reports nothing. At most 200 changes.
- `GET /diary`: `{people, entries}`, only the people `DiaryAccess` shows this account (its
  own person first). `POST /diary/sync` `{add: [...], remove: [ids]}`: meals (recipe or
  free text, the server takes foods and nutrition like the web diary) and complaints; ids
  made on the device are stored as `a-<id>`; a time in the future counts as now. Phases,
  test meals and threshold answers stay on the web page.

## Test strategy

`AppApiSyncTests`: 401 without a valid token on every new route; shopping own line added once
over a replay, tick kept, `AddedBy` from the token's account, version stable, too many
changes 400; week plan in order with rejected positions (past, unknown recipe, beyond the
window), replay of plan/leftovers/remove; diary only for visible people (another account's
person is neither listed nor written), each id once, removal. The PWA sync keeps its tests
(`ShoppingListStore`, offline E2E).

## Risks

- A second household cannot be tested end to end yet (the registry knows only home and the
  demo household until 17c); `Pin` uses the same `Find` as the cookie path.
- Item names come in German, as in part 1; translations follow with the app's screens.

## Acceptance criteria

- With a device token the app reads and changes the shopping list, week plan and diary;
  every sync is safe to send twice.
- No token or a wrong token gets 401; the diary never shows or takes another account's person.
- The web pages and the PWA's offline sync behave as before.

## Out of scope

- Moving a meal, notes and repeat in the plan (their own wishes; the app gets them when the
  web has them).
- Phases, test meals and threshold answers from the app.
- The list of signed-in apps on the person page, `.well-known` files (with 18c).
