# Late recipe data in the extension

- Status: implemented (automated)
- Date: 2026-12-08
- Origin: backlog entry `extension-late-jsonld` (idea from #151)

## Problem and benefit

Since #151 the extension decides by the page's schema.org Recipe (JSON-LD) whether a portal
page is a single recipe. It checked once, when the content script ran. Single-page portals
that add the JSON-LD (or the title) only after hydration got no traffic light, and the DOM
observer only started on pages already recognised as a recipe, so a client-side switch from
a list page to a recipe was missed as well.

## Alternatives considered

- **Poll on a timer**: wakes up even when nothing changes; the existing MutationObserver
  already reports every DOM change.
- **Watch forever**: list pages with endless scrolling would re-parse their JSON-LD on every
  batch; a bounded window covers hydration, which takes a few seconds at most.
- **Ask the server anyway on unknown pages**: would import or query non-recipe pages and
  send more URLs to the backend than needed.

## Design

- `extension/src/content-detail.ts`: the observer starts with the first `initDetailPage`
  on every page, not only on recognised recipes. While no verdict was requested and the
  current URL is younger than `LATE_RECIPE_WINDOW_MS` (10 s), a DOM change runs the
  detection again (recipe JSON-LD and title); afterwards it only follows URL changes.
  Badges are rendered only once a recipe was detected (`requested`), so list pages never
  get a spinner. A URL change restarts the window (client-side navigation).
- No change to the verdict API, the manifest or the server.

## Architecture

Extension only, content script; DOM and `browser.runtime` as before, no new permission.

## Test strategy

Vitest/jsdom in `content-detail.test.ts`: JSON-LD and title added after load get exactly
one request and a badge; a recipe appearing after the window (Date.now mocked) is ignored
and leaves no badge. Existing navigation tests stay green.

## Risks

Low: the debounce (50 ms) and the window bound the extra parsing; on recipe pages the
behaviour after detection is unchanged.

## Acceptance criteria

- A portal page whose recipe JSON-LD arrives within 10 s after the URL gets the traffic
  light; non-recipe pages stay untouched.

## Out of scope

Badges on list pages (`extension-list-badges`), own portals (`extension-any-site`).
