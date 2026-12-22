# 0089. Instant by default: answer on the device, confirm with the server

- Status: accepted
- Date: 2026-12-20
- Extends: [ADR 0017](0017-offline-mode.md) (service worker, offline shopping ticks),
  [ADR 0001](0001-ingest-and-runtime.md) (the runtime split is unchanged)
- Relates to: [ADR 0084](0084-native-app-screens-with-blazor-hybrid.md) and
  [ADR 0088](0088-native-frame-around-shared-content.md) (the app's local cache)

Design, measurements and stages: [docs/plans/instant.md](../plans/instant.md).

## Context
The maintainer wants the app to feel instant everywhere: no tap that waits for the server.
Measured on the live app on 2026-12-20 (phone profile): the server renders a page in
0 to 20 ms, yet every tap waits for the network. A tab or a recipe is one round trip plus
the DOM patch (250 to 480 ms; the recipe list alone spends about 260 ms patching). A heart
or a star is a form post, a redirect and a full re-render (about two round trips, 410 to
430 ms). The first visit loads 42 CSS and JS files. On a phone in a basement the same taps
take seconds, and the first tap after a quiet hour also wakes the suspended Fly machine.

So the slowness is not the server's work but where the answer is made: always on the
server, always after the tap. The fix is to answer on the device and let the server confirm.

## Decision
1. **Budget.** Every tap shows its effect within one frame (under 100 ms) whatever the
   network does. A page that was seen or prefetched opens in under 150 ms. Pages the device
   has never seen are the only ones that wait for the network. An E2E spec with a simulated
   slow network checks both numbers (stage 53i), next to the existing file and LCP budget.
2. **Instant actions.** Small actions with an explicit target state (favourite on or off,
   stars, "tolerated", "substitute worked", ticks in cooking mode and shopping list, diary
   quick marks, portions count) are marked `data-instant` on their form. The client shows
   the new state at once and sends the post in the background with `X-DAO-Instant: 1`; the
   server stores it and answers `204` with the new data stamp (point 4) instead of
   redirecting and re-rendering. A failure puts the old state back and says so in a toast.
   Without script the plain form post works as before.
3. **One outbox.** Instant posts that cannot reach the server wait in the device's outbox
   and are replayed in order when the server answers again. This generalises the shopping
   sync of ADR 0017: explicit states, ids made on the device, so a replay never flips or
   duplicates anything. Actions that change verdicts (profile settings, "Today for", import)
   are not instant: they need the runtime rule on the server and stay network-first.
4. **A data stamp per household.** Every write to a household store raises the household's
   stamp. Pages carry it in a response header, and the live stream that today only serves
   the shopping list carries it for every page. The device then knows whether a stored page
   is still current without asking.
5. **Pages from the device.** The service worker answers navigations to stored pages at once
   from its cache when the page's stamp, app version and party ("Today for") match the
   newest the device knows, and revalidates in the background. When a newer stamp arrives,
   the open page refreshes itself in place, the way the shopping list already does. Pages
   with an older stamp, other versions or another party go to the network first, as today.
   *Amended 2026-12-22:* **opening the app** is the exception. Until the first paint iOS shows
   an empty screen, so a full load with no window of the app on screen shows a stored page also
   with an older stamp or version, and the check behind it corrects the page. When the scripts
   running are from before a deploy that is a full load, because they must not go on running on
   new markup: it stays due across tab changes until the person is not busy. Accepted for that
   moment, and without a connection until there is one: someone else's change to settings or
   recipes made while the app was closed is not in the verdicts yet. Limits: never a page made
   for people or guests chosen for a day that is over, another look, older than an own post or
   than a week; and buttons that store something for "today" stay off on a copy from an earlier
   day. Nothing old is sent back either: a sheet with a form opens only once the check has
   answered (the tap is kept, also over that full load, and its button shows as busy; after 6 s,
   or without a connection, the stored page has to do, as with the slow-connection copy of ADR
   0017). That goes for a copy with the newest stamp the device knows as well: while the app was
   closed it heard of nothing. And the settings pages, whole forms by themselves, wait for the
   server.
6. **Prefetch.** After a page settles and the device is idle, the service worker warms the
   tab pages and the recipes visible on screen, and a press on a link starts its fetch before
   the finger lifts. Prefetches are capped per page view, marked `Purpose: prefetch` (the
   usage counters skip them) and never run with Save-Data or while offline.
7. **Fewer, lighter files.** Scripts get bundled like the styles (target 10 files for a page,
   the ratchet in `e2e/perf-budget.json`), and long pages render below the fold lazily so a
   patch costs little on a phone.
8. **Local data in the app.** The native app (ADR 0084, stage 18c-2b) reads list, recipes,
   household, plan and diary from its local cache first and rates on the device with the
   same C# rule as the server; it syncs with the same stamp and outbox. The web app keeps
   rating on the server: it stores rendered pages, not data, and needs no client runtime.

## Consequences
- Taps feel instant online and offline; the server stays the one place that rates for the
  web. The runtime rule (ADR 0001) is untouched: nothing new is computed on the device
  except showing an already chosen state.
- A stored page can be briefly older than the server's after another person's change; the
  stamp makes it refresh in place within the live stream's delay. The shopping list has
  worked this way since ADR 0017 without complaints.
- Prefetching adds requests to the single machine. Pages cost 0 to 20 ms each and are
  capped per view; the Fly machine size and count stay as they are (no cost change).
- The first tap after the machine was suspended still waits for a stored page's revalidation
  only, not for the page: the cached copy shows at once.
- Each instant action needs a test that the shown state equals the stored state after the
  answer, and that a failure reverts it.

## Rejected alternatives
- **Blazor WebAssembly or interactive server rendering** for the web app: a large download
  or a permanent circuit per tab. The first is slower to start on the phone, the second
  needs the network for every tap, the opposite of the goal.
- **Speculation Rules (`<script type="speculationrules">`)**: Blazor's enhanced navigation
  loads pages with `fetch`, which does not use the browser's prefetch cache, and Safari's
  support is partial. The service worker reaches the same result on every browser.
- **A keep-warm machine** so the first tap never waits for a wake: breaks the cost brake
  (one machine, suspended when idle). Cached pages hide the wake instead.
- **Rating in the browser** (domain compiled to WebAssembly): the web app would carry a
  second runtime and a large download for something the native app does on the device anyway.
