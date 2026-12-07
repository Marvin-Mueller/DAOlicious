# Plan: shopping list stage 2, hand-off to Bring!

Status: implemented · Date: 2026-12-07 · Origin: automated (Marvin's wish #1,
stage 2 from `docs/plans/shopping-list.md`)

## Problem and benefit

Today the shopping list can only be copied as text. Marvin wants a hand-off to
the supermarket's app. Migros, Coop & co. have no interface (research in
`shopping-list.md`), but **Bring!** has an official import via deep link and knows
Migros and Coop cards. One tap sends the open items, already with the substitute instead
of the original, to Bring!.

## Alternatives considered

- **Bring! widget with a JSON file** (`data-bring-import`): also needs a
  publicly reachable file and a third-party script on our page. Rejected
  in favor of the deep link without a third-party script.
- **Making the list public without a token**: never, the app is private.
- **Basic auth credentials in the URL**: would give the site password to Bring!. No.
- **One link per click (one-time token)**: Bring! may load the page several times and
  with a delay; a permanent, revocable link is more robust.

## Design

- `ShoppingShareStore` (`src/DAOlicious.Web/Shopping/`): at most one link in
  `shopping-share.json` next to the list. Token: 24 random bytes (Base64url), compared in
  constant time. „Link beenden“ ("End link") deletes it; a new link has a new token.
- Public page `GET /teilen/einkauf/<token>`: a wrong or ended token returns 404.
  Content is only the open items, quantity first („200 ml Hafermilch“), as
  schema.org/Recipe in JSON-LD **and** microdata (Bring!'s guide shows microdata).
  No people, no notes, no recipe names. `noindex`, `no-store`, `no-referrer`.
  The link always shows the current state of the list.
- `SitePasswordMiddleware` lets exactly `/teilen/einkauf/…` through (like `/healthz`); the
  endpoint checks the token itself.
- Page `/einkauf`: below „Als Text teilen“ ("Share as text") an expandable section „An Bring!
  senden“ ("Send to Bring!"). Without a link: explanation (what Bring! sees) and „Link
  erstellen“ ("Create link"). With a link: „In Bring! öffnen“ ("Open in Bring!", deep link
  `api.getbring.com/rest/bringrecipes/deeplink?url=…&source=web`, new tab) and „Link
  beenden“. Two steps, so nobody creates a public link by accident.
- Update 2026-12-07 (Marvin: "why do I have to tap twice?"): one button „In Bring! öffnen“.
  When the list has open items, the page prepares a secret link (`Pending`, the public page
  ignores it) and the button is a plain link to the Bring! deep link in a new tab, as before.
  The same tap posts `/einkauf/bring` from the app itself (`a[data-activate]` in
  `js/app.js`), which turns the link on and reloads the page to show „Link beenden“. Posting
  from the new tab would fail in an installed iPhone app: its in-app browser has neither the
  app's cookies nor its login. Bring! fetches the page only after its own redirect into the
  app, so the background post is through by then. The hint says the first tap creates the
  link, so it stays a conscious step.
- Public address: scheme from `X-Forwarded-Proto` (Fly.io terminates TLS), otherwise that
  of the request.

## Architecture

Everything in the runtime path of `DAOlicious.Web` (folder `Shopping`, like stage 1). Reads only
the stored list, no assessment, no network, no LLM. No new project, no new
dependency, no schema change. No ADR needed: same data storage as
`shopping-list.json`.

## Test strategy

`ShoppingShareTests.cs`: store (stable, revocation, new token), ingredient format, HTML
(schema, encoding against injection), Bring! URL encoding, proxy scheme, middleware lets
only the path through; integration: create link, Bring! button, public page only with
open items, 404 for a wrong/ended token, antiforgery on both forms.

## Risks

- Bring! reads the page itself; if Bring! changes its parser, the import may come out empty.
  The text export remains as a route.
- Anyone who knows the link sees the open items (no people). Hence revocable and
  not guessable.
- Notes like „statt Milch, für Robin“ ("instead of milk, for Robin") don't reach Bring!
  (deliberately: privacy).
- `shopping-share.json` is not in the backup; after a restore you
  simply create a new link.
- If Bring! caches the page per URL, a later import shows an old
  state. Only decide after a real test whether a version parameter belongs on the URL in the
  deep link.
- The page uses the language that applied when the link was created (Bring! requests with its
  own language). „Link beenden“ stays visible even when nothing is open anymore.

## Acceptance criteria

- On `/einkauf` with open items: „An Bring! senden“ → „Link erstellen“ →
  „In Bring! öffnen“ opens Bring! with the open items.
- Done items, people and notes do not appear on the public page.
- After „Link beenden“ the old link returns 404.
- All other pages stay behind the password.

## Out of scope

- Converting quantities in Bring! (`baseQuantity`/`requestedQuantity`), servings are still missing.
- Stages 3 (markets, map) and 4 (hints per chain).
