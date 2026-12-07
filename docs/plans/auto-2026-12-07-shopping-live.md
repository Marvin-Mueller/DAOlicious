# Plan: shopping list live for everyone

Status: implemented · Date: 2026-12-07 · Origin: automated (Marvin's wish
`shopping-live`, stage 3 in [multiple-logins.md](multiple-logins.md))

## Problem and benefit

The shopping list is already shared today (one file, one household), but you only see the
other person's changes after reloading. In the shop that means buying twice or constantly
pulling down to refresh. Goal: checking off and adding items shows up on every open list
right away.

## Alternatives

- **Polling** (reload every few seconds): simple, but constant requests and rendering,
  even when nothing happens; keeps the Fly machine awake. Rejected.
- **WebSockets / Blazor Server circuit**: more state on the server, a new render model for
  just one page. Rejected (plan multiple-logins: "no websockets, no circuit").
- **Server-sent events with a version number** (chosen): one GET that only sends a version;
  the page reloads itself via enhanced navigation when it differs, like `data-autorefresh`.

## Design

- `ShoppingListStore` (Web/Shopping): `Version` (boot prefix + counter, changes with every
  write) and `WaitForChangeAsync` (a `TaskCompletionSource` that is swapped out and completed
  on every write). The boot prefix makes open pages reload once after a restart instead of
  missing a change made during the gap.
- `ShoppingLiveEndpoints`: `GET /einkauf/live` as `TypedResults.ServerSentEvents`. Sends the
  current version at once, then every new one; a `ping` event every 25 s (below the Fly
  proxy's idle timeout); after 5 min the stream ends and the browser reconnects. No list
  data in the stream.
- Page `/einkauf`: `data-live` and `data-live-version` on the header. `js/app.js` (`armLive`)
  opens an `EventSource` only while the page is visible (`visibilitychange`) and reloads via
  `Blazor.navigateTo` when the version differs. Not while a field holds typed text (focused
  or not: a closed phone keyboard blurs the field), with a sheet open or a form busy; then
  later. Open `<details>` (done items, "clear list") are reopened after the re-render. Your
  own actions trigger no extra reload (short delay, after which the page's version already
  matches).
- Writes that change nothing (e.g. removing a recipe that is not on the list) neither save
  nor bump the version. The stream only takes a new signal after one fired, so idle streams
  do not pile up waiters.
- Only list entries are live. Revoking the Bring! link or changing favourite markets does
  not bump the version; the other lists show it on their next reload.

## Architecture

Everything in the web project next to the existing shopping building blocks; no new
dependency, no new service. The runtime stays cheap: the stream only waits for an in-memory
signal, no scoring, no network. Fits ADR 0004 (PWA, SSR): the browser renders nothing
itself. No ADR needed, the multiple-logins plan set the course.

## Costs (Fly)

An open connection keeps the machine awake (`auto_stop_machines`, ADR 0003). The server
ending a stream after 5 min does not help on its own, because `EventSource` reconnects. So
the page closes the stream when it is hidden **and** after 10 minutes without use (no tap,
key or window focus), and opens it again on the next use, checking the version once. A
desktop window or phone left on the list therefore lets the machine stop. No additional
machine, no scaling.

## Tests

- Store: version changes on writes, not on reads; `WaitForChangeAsync` completes on a write
  and on cancellation.
- Stream: first message = current version, then the new one.
- Endpoint: `text/event-stream`, two `data:` lines via `WebApplicationFactory`.
- Page carries `data-live`/`data-live-version`.
- Locally with Playwright, two browser contexts: adding in B appears in A without reloading;
  while typing in A the list waits; own action without an extra reload; no console errors.
- Store: a write that changes nothing keeps the version and the signal.
- Idle release (Playwright, manual): with `liveIdleMs` lowered, the `/einkauf/live` request
  ends after the idle time and no new one starts until a tap; the tap reconnects and picks
  up a change made in between.

## Risks

- Proxy buffers the stream: `text/event-stream` is passed through by the Fly proxy; pings
  keep the connection open.
- Several Fly machines would have separate signals; there is exactly one (cost brake).

## Acceptance criteria

- Two open lists: checking off or adding on one appears on the other within ~1 s.
- Typed text is not lost, an open share sheet does not close.

## Out of scope

Own logins and "added by" (stages 1 and 2), check-off link for guests (stage 4), live for
other pages.
