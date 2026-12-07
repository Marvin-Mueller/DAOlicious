# Tour fixes

Status: done · Date: 2026-12-07 · Origin: automatic (backlog `tour-fixes`)

## Problem and benefit

Two findings from an earlier review of the tours:

1. **The "New" card stays off for good after the first-visit tour from the settings.**
   The card on the recipe list decides with two cookies: `dao-news` (what was seen) and
   `dao-tours` (finished tours). Starting the tour from the card sets `dao-news`; starting
   it from "Settings → Help and tours" does not. Without `dao-news` the card treats the
   browser as a first visit and, since the start tour is done, shows nothing, also after
   every later update.
2. **A tour ends or starts over when you do what it says on the same page.** Forms render
   the current address as their return URL, and during a tour that address still carries
   `?tour=…` (the server rendered it before `js/tour.js` removed the query). A tap on a
   "Today for" chip therefore redirects to `/?tour=heute-fuer` and the tour restarts at
   step 1. Without the query, `js/tour.js` ends a tour on every enhanced page load that it
   did not trigger itself, including a reload of the same page.

## Design

- `NewsPreference.UseNewsBaseline()` (middleware, runtime only reads cookies): when the
  start tour is in `dao-tours` and there is no valid `dao-news`, set `dao-news` to the
  latest version once (same marker as "seen"). Browsers already stuck in this state recover
  on their next request; everything up to now counts as seen, the next update shows again.
- `ProfileEndpoints.SafeReturnUrl` drops the `tour` and `neu` query parameters from return
  URLs. Only `/neuigkeiten/gesehen` keeps them (`keepTour: true`): the card's buttons lead
  into a tour on purpose.
- `js/tour.js` stores the page with the tour state; an enhanced load of that same page
  resumes the current step instead of ending the tour. Going to another page still ends it
  quietly.

Alternatives considered: a JS `fetch` that marks news as seen after a tour (more moving
parts, does not heal stuck browsers); stripping `tour` in every component that renders a
return URL (many places, easy to miss in new forms).

## Architecture

Web project only (`News/`, `Profiles/`, `wwwroot/js`). No domain, data or ingest change, no
runtime cost beyond reading two cookies.

## Tests

- `NewsBaselineTests`: baseline rule (theory), middleware sets/keeps the marker, return URLs
  drop the tour query, the "seen" link keeps it, a "Today for" chip returns without it.
- E2E `Tours: doing what a step says on the same page keeps the tour` (fails on master: the
  tour jumps back to step 1).

## Acceptance criteria

- After the start tour from the settings and a new release, the card shows the news.
- On step 2 of "Today for", tapping a chip keeps step 2 on screen.

## Out of scope

- Advancing a tour automatically when the step's action is done.
