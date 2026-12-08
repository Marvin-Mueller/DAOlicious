# Traffic light on any site (extension)

Status: built · Date: 2026-12-08 · Origin: automatic (backlog `extension-any-site`, idea from #151)

## Problem and benefit

The browser extension shows the traffic light on Chefkoch and five Swiss portals, fixed in
the manifest. People cook from many more sites (blogs, other portals). The server import
already reads any site that publishes a schema.org/Recipe (ADR 0011) and the detail script
already detects a recipe by its JSON-LD, so only the "where does the script run" part is
missing. With this, a person adds their own sites on the options page and gets the same
traffic light there.

## Alternatives considered

- **Run on every site** (`<all_urls>` in the manifest): one big install warning ("read and
  change all your data on all websites"), the script would parse JSON-LD on every page, and
  the terms-of-use check would be ours instead of the person's. Rejected.
- **Toolbar button "check this page"** (`activeTab`): no standing permission, but the
  extension deliberately has no toolbar button (badge on the page instead) and the person
  would have to click on every recipe. Could come later as a one-off check.
- **Longer built-in list**: every new portal needs a release and our own ToS check; the
  person knows their sites best.

## Fit

- **Flow and navigation:** the extension's options page is where a person already sets the
  backend and token; a second card "Eigene Rezeptseiten" sits below. No new page.
- **Concepts:** reuses the existing optional host permissions (`https://*/*` in
  `optional_host_permissions`, already used for a custom backend URL) and the same detail
  content script as the built-in portals; no second recipe detection.
- **Design system:** the options page has its own plain style (not the app's design system);
  the card, field, hint, link-button and status patterns of the page are reused, tap targets
  44 px.
- **Code architecture:** pure helpers in `extension/src/lib/own-sites.ts` (normalise, plan
  the sync), browser glue in `lib/own-sites-sync.ts` (background) and `options-sites.ts`
  (options page). No server change: the verdict API stays as it is.

## Design

- Storage key `ownSites`: list of origins (`https://www.example.org`), normalised, deduped,
  bounded to 50 (the 51st add is refused before the browser is asked).
- A site covers its domain and all subdomains: `example.org` and `www.example.org` both
  become the pattern `https://*.example.org/*` (review round 1: a bare domain must reach the
  `www.` host most sites redirect to). A site whose pattern covers a manifest portal host
  counts as built in, so the detail script is never injected twice; a test keeps the
  built-in host list in sync with `manifest.json`.
- Adds and removes on the options page run one after another; the background syncs are
  chained too, so the several events of one add never register an id twice.
- Options page: input + "Hinzufügen" (also Enter). The input is normalised synchronously and
  `permissions.request` starts inside the click (user gesture). Granted → saved and listed;
  refused → error, list unchanged. Built-in portals answer "ist schon dabei". "Entfernen"
  removes the site and gives the access back (`permissions.remove`), unless the backend URL
  runs on the same host.
- Background: `syncOwnSites()` registers `content-detail.js` + `styles.css` with id
  `dao-own-<domain>` for every stored site that still has access and unregisters the rest of its
  own ids. It runs on install, browser start, `storage.onChanged` (`ownSites`) and
  `permissions.onAdded/onRemoved` (revoked in browser settings → script gone).
- Manifest: permission `scripting` (no install warning), version 0.4.0.

## Architecture

Extension only (Python and C# untouched). The runtime principle holds: the extension sends
only the URL; the server imports an unknown recipe once in the background, respecting
robots.txt, and answers from the DB after that.

## Test strategy

- Vitest: `own-sites.test.ts` (pure helpers), `own-sites-sync.test.ts` (register/unregister
  against a mocked scripting API, revoked access, foreign scripts untouched, events),
  `options-sites.test.ts` (jsdom: add, Enter, refused access, invalid input, built-in, remove,
  backend host keeps its access, labels).
- Manual: Chromium with the built extension, options page screenshot; the registration
  object is accepted by `chrome.scripting.registerContentScripts`.

## Risks

- Firefox and Safari: only Chromium was tried here. Where `scripting.registerContentScripts`
  is missing or fails, the error is logged and the built-in portals keep working.
- Sites without JSON-LD get no traffic light (same as the built-in portals); the hint says so.

## Acceptance criteria

- A site added and allowed shows the traffic light on its recipe pages after a reload.
- Refusing access adds nothing; removing a site stops the traffic light there.
- Built-in portals are not added twice.

## Out of scope

- A toolbar "check this page" button, list-page badges on own sites, syncing the list across
  devices.
