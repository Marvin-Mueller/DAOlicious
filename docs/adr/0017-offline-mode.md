# 0017. Offline mode: stored pages and a shopping list that syncs later

- Status: accepted
- Date: 2026-12-07

## Context
The app is a server-rendered Blazor app (static SSR, form posts). Without a connection
nothing opened, which hurts exactly where the app is used most: in the supermarket
(basement, poor reception) with the shopping list, and in the kitchen with a recipe.
ADR 0004 already planned "a service worker for offline reading". The question was
whether this needs a native app. It does not: a service worker plus a few lines of
script cover both cases in the browser and in the installed app on iOS and Android.

## Decision
1. **Service worker** `wwwroot/sw.js`, registered by `js/offline.js`:
   - Pages worth keeping (`/`, `/recipe/*`, `/shopping`, `/offline`) are loaded from the
     network first and stored; without a connection, after a server error or after
     6 seconds of waiting, the stored copy is shown. At most 80 pages (oldest go first;
     list, shopping list and offline page are pinned).
     *Amended 2026-12-21:* a stored page that is still current opens at once and is checked
     behind it ([ADR 0089](0089-instant-by-default.md) point 5); older ones as described here.
     *Amended 2026-12-22:* opening the app shows an older stored page at once as well, within
     the limits named there.
     Pages loaded ahead of a tap (point 6) live in a second store of at most 30, so a guess
     never pushes out a page someone read; opening one moves it to the first store.
   - Static files (CSS, JS, fonts, icons, recipe photos) come from the cache and are
     refreshed in the background, fingerprinted files are never refreshed. At most 200.
   - A page without a stored copy that gets no answer for 4 seconds shows the "Reconnecting"
     pill until one arrives: when Fly moves the machine to another host (about a minute), its
     proxy holds every request for half a minute before it answers 502.
   - A page that was never stored falls back to `/offline`: link to the shopping list
     and the recipes stored on this device (a small index the service worker keeps). That page is
     fetched again after an update, so its copy always matches the scripts.
   - Favourites and the recipes on the shopping list are stored ahead of time
     (`a[data-offline-keep]`, only missing pages, at most 30 per page view).
   - POSTs, `/api`, `/ops`, `/share`, the Blazor circuit and other origins are never
     touched. Verdicts shown offline are the ones rendered when the page was stored;
     the runtime rule (ADR 0001) is unchanged, nothing is evaluated on the device.
2. **Shopping list offline**: tapping a line ticks it off on screen at once. The change
   is kept in `localStorage` as an explicit state (line key → done) and sent to
   `POST /shopping/sync` (antiforgery-protected, `key[i]`/`done[i]`, 204) as soon as
   the server answers; then the list reloads in place. A stored page with an old
   antiforgery token gets a fresh one once. Without script the old form post still works.
3. **Conflicts**: explicit states instead of "toggle", so a change sent twice after a
   flaky connection never flips back. The last word per line wins; lines that someone
   else removed meanwhile are skipped. For a household list this is enough. Removing lines
   offline is not offered (needs a connection, the form says so).
   *Amended 2026-12-07:* own lines typed in offline wait in `localStorage`
   (`dao-shop-own`) with an id made on the device (`ownId[i]`/`ownName[i]` in the same
   sync post). The server stores them as `o-<id>` and skips ids it already has, so a
   replay adds each line once. They show as quiet, not yet tickable rows until synced.
   *Amended 2026-12-10:* each tick also notes when it was made (`dao-shop-walk`); the sync
   sends how long ago (`walkKey[i]`/`walkAgo[i]`), so trips ticked offline teach the walking
   order too ([ADR 0079](0079-learned-walking-order.md)).
   *Amended 2026-12-21:* these changes are entries of the one outbox for every instant
   action (`dao-outbox`, [ADR 0089](0089-instant-by-default.md) point 3); the fields of the sync
   post stay the same.
4. **Privacy**: stored pages stay on the device. Signing out must clear them
   (`Clear-Site-Data: "cache", "storage"` on the sign-out response, or the service
   worker message `{ type: 'clear' }`), so a shared device does not keep a household's
   list (to be wired into the sign-out of ADR 0015).
   *Amended 2026-12-22:* a sign-in can also end elsewhere (removed passkey, deleted household).
   When the server then answers a page with 401 or leads to the sign-in page, the service worker
   empties its store the same way; changes waiting in `localStorage` stay.

## Consequences
- Recipes once opened, favourites and the shopping list work without a connection, in
  the browser and in the installed app. No app store, no extra build path.
- A stored page can be older than the server's. The "offline" pill says so.
- The service worker is cached by the browser; changes to `sw.js` reach phones on the
  next visit (browsers check it at least daily). Cache names carry a version: bump it
  when the stored format changes.
- E2E test `e2e/tests/offline.spec.ts` covers reading offline, ticking off offline and
  syncing back.

## Rejected alternatives
- Native app for offline use: not needed for this, see ADR 0018.
- Blazor WebAssembly or an interactive render mode for offline: a second runtime path
  and a large download for a feature a service worker covers.
- IndexedDB with a full client copy of the list: more code; `localStorage` with a small
  map of pending states is enough because the server stays the source of truth.
- Background Sync API: not available in Safari; syncing on "online", on page load and
  after each tap covers the same cases everywhere.
