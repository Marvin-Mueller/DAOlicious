# Plan: traffic light on more recipe portals (browser extension)

Status: implemented in this PR · Date: 2026-12-08 · Origin: automatic (backlog entry
`more-portals`, score 1.0)

## Problem and benefit

Importing from any recipe page already works in the app (#50: schema.org/Recipe via
recipe-scrapers, robots.txt respected). What is still Chefkoch-only is the browser
extension: on Fooby, Betty Bossi or Swissmilk, the sites people in Switzerland actually
browse, you see nothing and have to copy the link into the app. With this change the
traffic light shows up next to the recipe title on those portals too, the same as on
Chefkoch.

## Alternatives considered

- **Batch-scrape portals into the DB**: rejected; against the "tool character" rule
  (CLAUDE.md), heavy on robots/ToS and on Fly volume. Recipes come in only when a person
  opens one.
- **Extension on every site** (`<all_urls>` with a JSON-LD check): rejected for now; a
  broad host permission scares people at install time and would run a script on every
  page. A curated list keeps the permission narrow. Can grow host by host.
- **Compute the `web-…` ID in the extension**: rejected; a third copy of the URL
  normalisation. The server derives it and returns `id` in the response, so the
  extension links the badge to the stored recipe without knowing the rule.
- **Look the recipe up by `source_url`**: rejected; the stored URL comes from the scraper
  (canonical link of the page) and does not always equal the address bar.

## Design

- **C# `WebRecipeId`** (`src/DAOlicious.Web/Import/`): pure mirror of
  `scrape_web.canonical_url` / `recipe_id_for_url` (lower-case scheme/host, no `www.`,
  no fragment, port or user info, tracking parameters dropped, query re-encoded like
  `urlencode(parse_qsl(...))`, trailing slash trimmed, SHA-256, 16 hex). `RecipeIdFor`
  first checks the anchored Chefkoch pattern of the ingest (the old unanchored
  `/rezepte/<digits>/` search matched Fooby URLs like `/de/rezepte/21359/...`).
- **Parity fixture** `ingest/tests/fixtures/web_recipe_ids.json`, generated from Python,
  read by `test_scrape_web.py` and `WebRecipeIdTests`; documented in
  `docs/data-contract.md` ("Recipe IDs").
- **Verdict API** (`/api/recipe-verdict`): ID via `WebRecipeId.RecipeIdFor`; cache hit =
  pure read as before; on a miss Chefkoch URLs keep their check, other URLs pass the same
  web-link check as the import page, Instagram/TikTok are refused (caption recipes go
  through the import page). After the import the ID the pipeline reports wins.
  `/api/verdicts/batch` also accepts `web-<16 hex>` IDs (still read-only).
- **Extension**: `lib/recipe-page.ts` decides whether a page is a single recipe (Chefkoch
  URL, or a non-Chefkoch page with a schema.org Recipe in JSON-LD, also inside `@graph`).
  `content-detail.ts` uses it and links the badge with the `id` from the response.
  `manifest.json` injects the detail script on five Swiss portals; version 0.3.0.

## Portals and their rules (checked 2026-12-08)

robots.txt `User-agent: *` of each portal allows the recipe pages (only accounts, search,
login, checkout or APIs are blocked): fooby.ch (crawl-delay 10), bettybossi.ch,
swissmilk.ch (AI-training bots are blocked separately; we are not one and do not train),
migusto.migros.ch, gutekueche.ch. The extension itself reads only the page the person
already has open; the server fetches a recipe once on the first view (same path as the
manual import, robots.txt checked on every fetch, one page per import, tool User-Agent),
afterwards it is a DB read.

## Architecture

Fits the split: the runtime stays read-only (`WebRecipeId` is pure string work, no
network); the import on a cache miss runs through the existing background queue as
before. No new project, no schema change. The ID rule is now a documented cross-language
contract with a shared fixture.

## Tests

- `WebRecipeIdTests` (fixture parity, non-links give null), Python fixture test.
- `VerdictEndpointsTests`: portal cache hit (with tracking parameters and fragment),
  cache miss imports, social posts refused, batch accepts `web-` IDs.
- Extension: `recipe-page.test.ts` (JSON-LD shapes, broken JSON, Chefkoch non-recipe
  pages), `content-detail.test.ts` (portal page with and without a recipe).

## Risks

- Portal markup: the title comes from the generic `findRecipeTitleElement` fallback
  chain (`main h1`, `h1`). A portal without an `h1` shows nothing (graceful no-op).
- Portals that add JSON-LD only after hydration show no badge (no observer for that yet).
- A change in Python's URL normalisation must change C# too; the shared fixture makes
  CI fail otherwise.

## Acceptance criteria

- On a Fooby/Betty Bossi/Swissmilk/Migusto/GuteKüche recipe page the extension shows
  the traffic light, clickable to the recipe in the app.
- A recipe imported earlier through the app is found without a second import.
- Category and search pages of those portals stay untouched.

## Out of scope

- List pages of the portals (traffic lights on recipe cards).
- More portals or all sites (opt-in host permission).
- Translating the extension's own texts.
