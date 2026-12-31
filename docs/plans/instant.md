# Instant app: no tap waits for the server

> Feature design for wish 53 (maintainer, 2026-12-20): the app should feel instant
> everywhere, on the installed iPhone PWA first and later in the native app. Decision:
> [ADR 0089](../adr/0089-instant-by-default.md). Rows 53a to 53j in
> [ideas.md](../automation/ideas.md). Deleted once live; what lasts moves to
> `docs/features/instant.md`.

## Where the time goes today

Measured on the live app on 2026-12-20, Playwright with the iPhone 15 profile, demo
household. The cloud session sits about 100 ms further from Frankfurt than a phone in
Switzerland, so absolute numbers are high; the shape is what matters.

| What | Time | Round trips | Where it goes |
|---|---|---|---|
| Server render of any page (`/ops/status` timings) | 0 to 20 ms | | not the problem |
| First visit to `/` | DOMContentLoaded 1.9 s, LCP 750 ms | 1 + 42 CSS/JS files | file count (budget 43, target 10) |
| Repeat visit to a page (`goto`) | 220 to 300 ms | 1 | waits for the network although the service worker has the page |
| Tab change (Woche, Einkauf, Tagebuch) | 250 to 350 ms | 1 | network, then patch |
| Tab Rezepte | 480 ms | 1 | network 225 ms, patching the long list about 260 ms |
| Recipe from the list | 430 ms | 1 | network, then patch |
| Heart on a recipe | 410 to 430 ms | 2 (post, redirect) | post, redirect, full re-render of the recipe page |
| Search typed | 510 ms after the last key | 1 | network |
| First tap after a quiet hour | plus the Fly wake | | machine suspended (cost brake, stays) |

The existing pieces to build on: `wwwroot/sw.js` (stored pages, network-first with a 6 s
fallback), the offline shopping ticks and `POST /shopping/sync` (explicit states, outbox in
`localStorage`), the live version stream (`/shopping/live`, `/live` since 53d; `js/app.js` `liveCheck` refreshes
the page in place), `js/connection.js` (progress line after 300 ms) and the perf budget
(`e2e/perf-budget.json`, `e2e/tests/perf-budget.spec.ts`).

## Stages

| Row | Slug | What | Depends on |
|---|---|---|---|
| 53a | `instant-design` | this plan and ADR 0089 | |
| 53b | `instant-taps` | instant actions: `js/instant.js`, `204` answers, first actions | |
| 53c | `instant-outbox` | one outbox for every instant action, replayed in order | `instant-taps` |
| 53d | `instant-stamp` | household data stamp on every response and in a live stream for every page | |
| 53e | `instant-pages` | service worker answers stored pages at once, refresh in place on a newer stamp | `instant-stamp` |
| 53f | `instant-prefetch` | warm tab pages and visible recipes, fetch on press | `instant-pages` |
| 53g | `instant-scripts` | script bundle, 42 to at most 10 files per page | |
| 53h | `instant-patch` | cheap patches on long pages (list, week, diary) | |
| 53i | `instant-budget` | tap and stored-page budget in E2E and the scorecard | `instant-taps`, `instant-pages` |
| 53j | `instant-launch` | opening the home-screen app: start times from the phone, stored start page at once | `instant-pages` |

53b, 53d, 53g and 53h can run in parallel. The native app's local cache (point 8 of the ADR)
is part of 18c-2b and takes the stamp and outbox format from 53c and 53d.

### 53b `instant-taps`
Status: built. Heart, stars, "Wie war's?" (tolerated), "Hat der Ersatz geklappt?" (#736), the
diary's "Ohne Beschwerden" (day row and test check) and the people count (#760). Cooking-mode
ticks were already on the device (sessionStorage) and need no post. Two states came with the
last two: `"count"` (a stepper whose buttons carry the count they lead to, `POST /for/guests`)
and `"done"` (the button makes room for its done state, which replaces the redirect's toast).
The re-render that follows waits while a sheet is open or text is typed, and leaves out the
query keys of an earlier action, so an old toast does not play again. The guest count is a cookie
only the answer sets, so other forms and links wait for it (`data-instant-first`); a form whose
count was not saved is not sent. Posts go out url-encoded, so `sw.js` carries them through a
restart, and a slow re-render after a stored tap no longer falls back to the older stored page.
- `js/instant.js` (in the script bundle once 53g is live): on submit of `form[data-instant]`
  it applies the form's declared state before sending. The state is declared in markup,
  never computed: `data-instant="pressed"` flips `aria-pressed` on the submit button and
  the hidden field to the opposite explicit value; `"checked"` for checkbox rows; `"value"`
  for steppers and stars (the button's own value becomes the shown one). The visible effect
  is CSS on that state, so the redesign's motion (R7: heart fill, self-drawing ticks,
  odometer numbers) hangs on the same attribute.
- The post goes out with `fetch`, `X-DAO-Instant: 1` and the antiforgery token. Endpoints
  answer `204` with `X-DAO-Stamp` for such requests and keep their redirect for plain posts
  (one helper, `InstantResults.Done`, so endpoints do not repeat it); a post that stored
  nothing (recipe gone, unknown person, rejected value) answers `422`.
- Failure (non-2xx or a redirect): the state before the oldest unconfirmed tap of the form
  comes back, the control shakes once, a toast says "Nicht gespeichert" (keys in all
  Locales). No answer after 10 s: the tap waits in the outbox (53c); a form that
  needs a connection (the people count) re-renders from the server instead. A re-render a form asks for (`data-instant-refresh`) waits until no
  instant post of the page is on its way. The cooking mode's "Wie war's?" stays a full
  post, so its redirect to the recipe page keeps `#vertragen` and the learning step. Offline the
  action waits in the outbox (53c).
- Busy state: none. The control is never disabled while its post runs; a second tap sends
  the newer explicit state and the older answer is ignored (sequence number per control).
- First actions: favourite, stars, tolerated, substitute worked, cooking-mode step and
  ingredient ticks, diary quick marks, portions count. Portions shows the new count at
  once; the amounts follow with the answer (they are formatted on the server) and cross-fade.
  Shopping ticks already work this way (ADR 0017) and move onto the same module in 53c.
- The heart fill of the redesign (`js/app.js` sets `fav-btn--just` after `enhancedload`,
  `css/motion.css` `heart-fill`) moves onto the `aria-pressed` change: drop the flag and the
  class, so the fill plays at the tap, not after the answer.
- The portions count is the existing people stepper (it counts "Personen", guests come from
  the "Today for" sheet; decided 2026-12-20, no separate portions stepper is coming): make
  that stepper instant; the amounts follow with the answer.
- Tests: E2E per action with every request delayed by 800 ms (`page.route`): the new state
  is visible within 100 ms, the stored state after reload equals the shown one, a 500
  answer reverts it and shows the toast; without script the form post still works.

### 53c `instant-outbox`
Status: built.
- One outbox in `localStorage` (`dao-outbox`, `js/outbox.js`), oldest tap first. An entry is
  `{id, path, fields, at}`: an id made on the device, the form's path, its fields as
  `[name, value]` pairs (explicit states, no antiforgery token) and the time of the tap.
  Optional: `key` (a newer entry with the same path and key replaces the older one), `batch`
  (neighbours of the same path go out as one post) and `ago` (a field that gets the
  milliseconds since the tap). The native app's outbox (18c-2b2) takes the same format.
- A tap goes there when the device is offline, the connection fails, no answer comes within
  10 s, or older taps still wait there. It is sent on `online`, on every page load and after
  each new entry; a failed try repeats after 10, 30, then every 60 s. One tab sends at a time
  and tells the others. An entry the server cannot store now holds back only its own path.
- Each instant post carries `X-DAO-Action-Id`. `Pwa/InstantReplays` remembers the last 500
  stored ids per household and answers a repeat with `204` without running it (`409` while the
  first try still runs), so a tap sent again never undoes a later change of someone else. The
  set is in memory: after a restart a repeat stores the same explicit state again.
  `X-DAO-Action-Age` lets "tolerated on" keep the day of the tap; stars and "tolerated" of a
  later day are not replaced by an older tap that arrives after them: the server answers `422`
  and the page shows the newer ones. Known limit: a cleared answer leaves no day behind, so an
  older tap that arrives later brings its answer back.
- A refused tap (`422`, ...) leaves the outbox with "Nicht gespeichert", at once and in the tab
  in view, also while other taps wait. The message stays through refreshes for 7 s and goes with
  the next page or action; signed out, `409`, `429` and server errors keep the tap waiting; a `400` (old antiforgery token) gets five tries.
- A page that does not know the waiting taps (a stored copy) shows them: a button that would
  send exactly a waiting tap is shown as tapped. Once a path is through, the page re-renders if the
  form asks for it (`data-instant-refresh`) or a tap was refused, but never the cooking mode.
- The shopping sync of ADR 0017 is one user of the outbox (`js/offline.js`): each tick, own
  line, market and staple is a `batch` entry with the fields `/shopping/sync` always took. The
  "waiting" rows and the offline pill are unchanged. Changes kept in the old `dao-shop-*` keys
  move over once, and only go when the outbox holds all of them.
- Not offline: the people count (`data-instant-online`). Only the server scales the amounts, and
  a new count above old amounts would mislead the cook.
- Tests: `InstantReplaysTests`, `e2e/tests/outbox.spec.ts` and the offline spec of ADR 0017.

### 53d `instant-stamp`
Status: built.
- `HouseholdStamp` (on `HouseholdFolder`) is the change signal of a household: every store file
  is a `JsonListFile`, and a save that changes its content bumps the stamp. A save of the same
  content does not, so no page refreshes for nothing. A restored export bumps it too.
- `DataStamp` makes the opaque string a device sees: that signal (its prefix is new per process,
  so it also stands for the app version), size and write time of the recipe DB file, the party
  (both "Today for" cookies and the signed-in person) and the household's day, hashed. Import
  drafts and the loaded markets are not in it; their pages follow the running job.
- Every page behind the sign-in carries it as `X-DAO-Stamp` and as `data-live-version` in the
  layout. A `204` of 53b carries it too, plus `X-DAO-Stamp-Before`: a page that was at the stamp
  before the tap takes over the new one, so an own instant action causes no refresh. A page
  that answers a form post is rendered while the data changes; it has no stamp of its own and
  takes the next one from the stream.
- `/live` replaces `/shopping/live`: same rules (stamp only, pings, 5 minute streams, closed
  after 10 minutes without use). Changes without a signal (an import writing the recipe DB,
  midnight) are noticed with the next ping, within 25 s.
- `liveCheck` in `js/app.js` refreshes the page in place. It waits while text is typed (also in
  the floating search), a changed choice in a form is not sent yet, a sheet is open, a form is
  busy, an instant action is on its way, or a view that lives in the page only is open
  (`data-live-busy`: the full-screen kitchen card, a map popup). A sheet opened or text typed
  while the refresh is already on its way stays as it is when it lands. Pages marked `data-live-hold`
  never follow and open no stream: the cooking mode, the long edit forms (person, group,
  recipe, drafts, receipt) and a page that shows a secret once (invitation links, keys). The
  cooking mode still never follows, but it listens for its own news on a stream of its own
  (`js/cook-together.js`): the other person's steps, and whether the cooking moved to another device.
- The stream speaks for the cookies it was opened with. When a page arrives with another stamp
  than the stream last sent (other people chosen), `js/app.js` opens a new stream instead of
  comparing with the old one. A stamp the page has already passed, or that a refresh did not
  reach, causes no refresh.
- The `204` names the stamp before only when nobody else changed the household during the
  request (`HouseholdStamp.CountOwn`); otherwise the page refreshes and shows both changes.
- Tests: `LiveTests` (every store file carries the stamp, page, stream) and
  `live-pages.fresh.spec.ts`. All other specs share a demo household and run without the
  stream (`live` option in `e2e/tests/fixtures.ts`).

### 53e `instant-pages`
Status: built.
- Pages carry two headers: `X-DAO-Stamp` (53d) and `X-DAO-Look`, a hash of the cookies the
  device has after the answer (language, theme, accent, a dish being picked, hints seen, the
  form key; all but the sign-in, `Pwa/DeviceLook.cs`). All cookies instead of a list, so a new
  preference cannot be forgotten; nothing has to be dropped by hand when one changes.
- `sw.js` ("Current pages") remembers the newest stamp and look the device has heard of: from a
  page, from the live stream, or from the `204` of an own instant action. A stored page with the
  same two opens at once and is fetched again behind it, unless it is younger than 3 s.
- A page on screen reports itself to the worker ("shown"). When the fetch behind it brought
  something newer, the worker answers "newer" and the page refreshes in place, with the same
  waiting rules as a live change. So the message never meets a page that is still loading. With the
  same stamp the content decides (without form key, nonce and made-up ids), so what no stamp covers
  is corrected too: opening hours, a roadmap that was out of reach.
- A stamp stands for one day only: `X-DAO-Stamp-Seconds` says how long it still can (midnight, or
  04:00 when "Today for" starts anew), and a copy from before is not opened at once (except at an opening of the app, 53j).
- "When" fields of the diary carry the moment they were filled (`data-now`); `js/app.js` moves
  value and limit on when the page or its sheet opens. A time someone picked stays.
- Every post, and every address that only redirects (choose people, language, theme), makes the
  copies from before untrusted, also when the stamp stays: a page can show what the stamp does
  not cover (a running import). Pages that follow a running job (`data-autorefresh`) are never
  answered from the store.
- Everything else stays network-first with the 6 s fallback of ADR 0017: older or unknown copies (openings: 53j),
  a reload, the cooking mode and the edit forms (they hold refreshes back, so an old copy would
  stay), the kitchen card (full screen holds them back as well, and a waiter must not read a card
  without the newest allergy), a full load whose script files are no longer stored (after a
  deploy), and browsers without a live stream, which would not hear of changes.
- After a sign-out nothing asked for before it is stored, also when its answer comes later.
- A page answered with 401 or the sign-in page means the sign-in ended elsewhere: the store is
  emptied, so the diary does not stay readable on that device.
- What a check found before a post is not reported after it, and when the fresh copy cannot be
  stored (storage full), the old one is no longer trusted.
- An answer that comes after the 6 s fallback was shown is still stored, a slower answer never
  replaces a copy asked for later, and a copy from before an own instant tap does not end the wait
  for the page after it.
- Stored in addition, only without a query: `/diary`, `/profile` with groups, areas and
  language, `/help`, `/news`, `/roadmap`. Pages that create things (import, accounts) are not. A
  page that shows a secret once (`X-DAO-Once`) is never stored.
- The form key cookie now lives as long as the sign-in instead of the browser session, so forms
  on a stored page still work after the app was closed.
- Tests: `DeviceLookTests` and `instant-pages.fresh.spec.ts` (delay on the worker's own
  requests: a tab seen before opens at once, an older copy refreshes itself, after an own post,
  other people or another language the old copy does not come back; a copy from yesterday, the
  kitchen card, sign-out during a check, missing script files, answers that come late or out of
  order; no page refreshes for nothing).

### 53f `instant-prefetch`
Status: built.
- After `enhancedload` and `requestIdleCallback`, the page sends the service worker the tab
  paths and up to 8 recipe links in the viewport (`IntersectionObserver`); the worker fetches
  those it does not hold with the current stamp, `Purpose: prefetch`, at most 2 at a time.
- Pages loaded ahead live in a cache of their own (30 pages), so a guess never pushes out a
  recipe someone read or keeps for offline. Opening one fetches it once more behind the tap:
  that request is counted as the reading. The page moves to the read ones at once, so it is
  there offline even when the request fails.
- Only addresses whose GET changes nothing are loaded ahead (no query on the menu and shopping
  pages), and a one-time secret (a new guest link) waits for the real view.
- What a real view starts or uses up waits for it: a prefetch asks for no written version (a paid
  call) and leaves the "import is running" notice. A page that follows a running job is not kept.
- `pointerdown` on a same-origin link starts the fetch early; the navigation that follows
  takes the same promise from the worker.
- Off when `navigator.connection?.saveData`, offline, or the page is hidden. At most 20
  prefetches per page view; a refresh in place is still the same view.
- Tests: E2E counts the prefetch requests (cap, Save-Data off), and that a prefetched recipe
  opens in under 400 ms with a delayed network.

### 53g `instant-scripts`
Status: built (`ScriptBundle`, [ADR 0023](../adr/0023-conflict-free-parallel-prs.md) item 2).
- Bundle the page scripts like the style bundle (one fingerprinted file for the shell and
  every page's small modules, page-only heavy scripts such as the scanner and the market map
  stay separate and load on demand). Lower `files` in `e2e/perf-budget.json` to the result,
  target 10.

### 53h `instant-patch`
Status: built. Containers of long pages carry `data-skip-far` (design README, "Motion"): far
rows are neither styled nor laid out, the way back restores the real row heights with the
spot. Measured with 300 recipes at 4x CPU, from the answer to the first frame: Rezepte about
1000 to 1700 ms before, 310 to 330 ms after. Elements styled on landing: week 735 to 154,
diary 2531 to 185. The 50 ms target is not reached: what is left is parsing the HTML,
Blazor's merge and the fixed cost of the page around the list. The next lever is less markup,
one shared sheet per page instead of one per day or dish (about half of the week's and a
third of the diary's HTML).

Original brief:
- Long pages (recipe list, week, diary month) pay a large DOM patch on each visit. Measure
  with CPU throttling (4x) first; then `content-visibility: auto` with an intrinsic size for
  rows below the fold, fewer wrapper elements per row, and no work in scripts that runs for
  every row on `enhancedload`. Target: tab Rezepte patch under 50 ms on the throttled phone.

### 53i `instant-budget`
Status: built.
- `e2e/perf-budget.json` has `tapMs` (100) and `storedPageMs` (150). `instant-budget.fresh.spec.ts`
  checks both while every request to the server is held back for 800 ms: heart, stars, people
  count, shopping tick, cooking tick and the diary's "Ohne Beschwerden"; the four tabs and a
  recipe opened before. Measured in the page, up to the frame that shows the change; the median
  of several tries counts, so one busy moment of the CI machine does not fail the run.
- A spec of its own instead of `perf-budget.spec.ts`: that one runs beside other specs on the
  shared household and without a live stream, where no stored page opens at once. This one runs
  alone (`handy-alone` in `e2e/playwright.config.ts`).
- `scripts/scorecard.py` reads the "perf" lines of the newest measured `master` run and shows the
  slowest tap, the slowest stored page, the largest LCP and the largest CLS against the budget.
- Limit: the CI machine is faster than a phone, so this catches a tap or page that waits for the
  network again, not a slightly slower script. Real phones show in the live INP (`/ops/status`).
- The first measurements showed a page change that froze for 500 ms (`--nav-wait`) about once in 30:
  the stored page landed before the browser had begun the view transition, which then waited for
  a landing that was over. `js/page-motion.js` now skips the move in that case.
- A new instant action adds its tap to the spec.

### 53j `instant-launch`
Reported on 2026-12-22: opening the installed app on the iPhone mostly shows an empty (black)
screen for a while. iOS shows that screen until the first paint, and today the first paint
waits for the network: the start page is network-first (up to 6 s), the single machine may
first have to wake from suspend, and after a deploy the page's style and script files load again.
- Part 1: the app reports each opening (first byte, first paint, ready) to `/ops/status`
  (`vitals.launches`, last 30, in memory), so the share of waking, network and files is
  measured on the phone itself instead of guessed. Only the first full load of an opened app
  counts. How to read them: the service worker answers a slow start from the stored page after
  6 s (`NETWORK_WAIT_MS`), so a first byte of about 6000 ms means "6 s or longer", and with
  53e a few ms mean the stored page opened at once.
- Part 2 (built, `sw.js` "Opening the app"): an opening is a full load, not a reload, with no
  other window of ours. It shows the stored page at once even when the device cannot yet tell
  whether it is current (a new day, a change by someone else while the app was closed), and
  refreshes it in place when the fresh page differs; without a stored copy the wait stays.
  - Still waiting for the server: a copy older than the own last post, from another look, of a
    running job, older than a week, without its script files, or past its day when it was made for
    people or guests chosen for that day (`X-DAO-Day-Choice`: the expired cookie changes nothing
    the worker would hear of, and the verdicts are for other people).
  - Past its day, "today" on the copy is the day before: submit buttons marked `data-day-bound`
    (cooked, no complaints, day marks, planning, filling the week) come up disabled until the fresh page is there. A new
    form that stores something for a fixed day marks its button the same way.
  - Until the check has answered the copy, also one with the newest stamp the device knows, carries `data-opening`, and `js/opening.js` keeps a tap that
    would open a sheet with a form: the sheet opens on the page that is right. So no sheet
    starts from yesterday's day marks or an old note, and none holds the refresh back with a button that
    is off. The tapped button (or the one that opened the sheet it was in) shows as busy with the progress
    line until then. A sheet needs nothing for this. `/profile…` and copies with a sheet open from the start wait.
  - A copy without `X-DAO-Day-Choice` is from before this release and waits as well.
  - An own post makes the stored start page untrusted, so the worker fetches it again 1 s after
    the last post; closing the app after a tap no longer costs the next opening.
  - The check behind an opening waits for a restarting server (like a page does). When the fresh page
    names other files than the copy, they are stored first. When its scripts are not the ones running
    (`js/app.js` compares, for every check), the app loads in full once it is idle, on whichever page is
    open by then; a kept tap comes along. A copy from before a deploy under current scripts refreshes in place.
  - Tests: "Opening the app" in `instant-pages.fresh.spec.ts`, `DeviceLookTests`. Not testable
    here: iOS itself; the launches on `/ops/status` show it.
- If part 1 shows the machine's wake as the main cost, keeping it running is a cost question
  for the maintainer (cost brake), with the measured numbers.

## Out of scope
- Import, translation, the product scanner's lookup and account flows keep their network
  wait (they make something new on the server); they keep the progress line and calm loading.
- Changing what the server rates or when (ADR 0001).
- Keeping the Fly machine awake (cost brake).

## Risks
- A stored page shown with a stale verdict after a settings change on another device: the
  stamp covers settings too (they are household store writes), and settings changes are not
  instant actions, so the device that changed them gets fresh pages. An opening of the app (53j)
  skips the stamp: there the old verdict shows until the check has answered.
- Double effects from replays: explicit states and device ids (53c).
- Flicker when a refreshed page lands: the refresh in place keeps scroll and open sections
  (`liveCheck` does already); E2E watches for layout shift during the refresh.
