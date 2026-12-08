# Plan: shopping list with supermarkets

Status: stages 1 to 4 implemented (own prices open) · Date: 2026-12-07 · Origin: Marvin's wish

## Wish

A shopping list from recipes that fits the selected people and their
substitute ingredients. Ideally tailored to preferred supermarkets (with a map:
where do I get what I need), with prices and real availability per branch,
and with hand-off into the market's app (e.g. Migros).

## Research (as of 2026-12-07)

| Retailer | Products/prices | Availability per branch | Hand-off to retailer app |
|---|---|---|---|
| Migros | no public API (internal, only for its own shops and app) | only in the Migros app, no interface | no import interface for shopping lists |
| Coop | no public API | no interface | none |
| Denner, Aldi Suisse, Lidl CH | no public API | none | none |
| Edeka, REWE (DE) | no public API; REWE only has an affiliate program | none | REWE recipes only fill its own basket, not from outside |

Findings:
- **None of the retailers offers a public product, price or stock API.**
  What exists (e.g. scraper services on Apify or parse.bot) reads the shops
  automatically. That contradicts our rule "respect ToS and robots.txt"
  and can break at any time. So no.
- **Bring!** (Swiss shopping list app, free, with Migros/Coop cards) has an
  official import: a link to
  `https://api.getbring.com/rest/bringrecipes/deeplink?url=<recipe-URL>&source=web`.
  Bring loads the page itself and reads schema.org/Recipe. So the page has to be
  **publicly reachable**; our app is behind basic auth. Solution: a
  shared list link with an unguessable token that shows only the list as
  schema.org/Recipe (privacy: only ingredients, no profiles).
- **Sharing as text** (the phone's Web Share API or copying) works with any
  app: Notes, WhatsApp, Bring!, Migros/Coop list (paste by hand there).
- **Branches and map:** OpenStreetMap knows the branches with `brand=Migros`, `Coop`,
  `Denner`, `Aldi`, `Lidl`, `Edeka`, `REWE` including opening hours (ODbL, attribution
  required). Query via Overpass **offline** (scheduled job, not at runtime),
  stored next to the DB. Map in the browser with Leaflet and OSM tiles (with two
  users within the usage policy, attribution mandatory). Free, no account.
- **Prices:** "Open Prices" (Open Food Facts) is open, but only sparsely
  populated in Switzerland. At most own prices ("last paid"), by hand, would be usable.
- **Re-check per chain (2026-12-08):** no chain is cleared for product data from its
  website; verdicts and open sources in [shop-sites.md](shop-sites.md).

## Stages

### Stage 1: shopping list from recipes (now)

Builds on "Today for" (PR #23): the list follows the selected people.
- On the recipe page „Auf die Einkaufsliste“ ("Add to shopping list") with servings.
  Ingredients that have a substitute for the current selection go onto the list **as the
  substitute**, labeled („Hafermilch statt Milch, für Robin“, "oat milk instead of milk,
  for Robin"), so nobody buys the original by accident.
- Page `/einkauf`: ingredients combined (same canonical name + unit are
  added up), grouped by department (vegetables, dairy/substitutes, dry goods …),
  check off, add own items, hide done ones, clear the list (with confirmation).
- Share as text (Web Share API, otherwise copy).
- Storage: `shopping-list.json` next to the DB (like `profiles.json`), one list per
  household. The runtime reads only stored fields (`ingredients_json`, `flags_json`),
  no assessment, no network.
- Prerequisite: `flags_json` needs the canonical name of the ingredient, so the substitute
  is reliably assigned to the right line (today only the display name). Extend the data
  contract following the skill `change-schema`; old rows fall back to the display name.
- Departments (vegetables, dairy …): postponed, needs a mapping in
  the knowledge base that the ingest sets (not looked up at runtime). Stage 1
  sorts alphabetically.
- Implemented (stage 1): `ShoppingList` in `DAOlicious.Data` (pure, tested),
  `ShoppingListStore` and form endpoints under `src/DAOlicious.Web/Shopping/`,
  page `/einkauf`, button on the recipe page, tab „Einkauf“ ("Shopping"). Scaling servings
  is missing, because the import doesn't store a serving count.

### Stage 2: hand-off to Bring!

Shared list link with a token (revocable), marked up as schema.org/Recipe,
and a button „In Bring! öffnen“ ("Open in Bring!") via the official deep link. That puts
the list into Bring!, which knows Migros and Coop cards. No cost, no account on our side.
Risk: Bring parses the text itself, substitute notes may get lost there.
- Implemented (stage 2): `docs/plans/auto-2026-12-07-shopping-stage-2.md`.
- 2026-12-07 (Marvin's wish): sharing now sits behind an icon at the top right. The sheet
  offers „Mit App teilen“ ("Share with app": Web Share API: WhatsApp, Messages, Mail …),
  „Text kopieren“ ("Copy text") and Bring! below. Editing together follows with multiple
  logins (`docs/plans/multiple-logins.md`).

### Stage 3: favorite markets and map

An offline job loads branches of the preferred chains in the region from OpenStreetMap
(Overpass) and stores them next to the DB. Page with a map (Leaflet, OSM), mark favorite
markets, show opening hours, a "Route" link into the phone's maps app.
New dependency (Leaflet) and external tiles: ADR first.
- Implemented (stage 3) without a map in the app, with a link into the maps app:
  ADR 0014, `docs/plans/auto-2026-12-07-shopping-stage-3.md`.

### Stage 4: hints per chain (instead of live data)

Own, hand-maintained knowledge of where typical substitute products can be found
(e.g. the lactose-free line „aha!“ at Migros, „Free From“ at Coop), as a knowledge base
file in the ingest. Optionally own prices ("last paid") per item.
- Implemented (stage 4, without own prices): `docs/plans/auto-2026-12-07-shopping-stage-4.md`.

### Next: markets that help while shopping

Open now, household notes per market, choosing the market for a trip and a list in
your walking order: `docs/plans/markets-in-store.md`.

## Out of scope (rejected, see `docs/product/rejected.md`)

- Live prices and availability per branch from retailer shops.
- Direct hand-off into the Migros, Coop, Edeka or REWE app or their basket.

If a retailer API becomes public, reopen these lines.

## Sources

- Migros API internal only: https://liip.ch/en/blog/all-migros-products-on-one-interface,
  community request: https://migipedia.migros.ch/en/forum/migros/is-there-an-api-for-migros-product-data
- Bring! import: https://sites.google.com/getbring.com/bring-import-dev-guide/web-to-app-integration
- Open Food Facts / Open Prices (ODbL): https://wiki.openfoodfacts.org/ODBL_License
