# Plan: traffic lights on portal list pages

- Status: done (automatic, developer agent)
- Date: 2026-12-08
- Origin: Ready entry `extension-list-badges` in `docs/automation/ideas.md` (idea from #151)

## Problem and benefit

On Chefkoch, list and search pages already show the traffic light on cards of recipes the
household has. On the Swiss portals (Fooby, Betty Bossi, Swissmilk, Migusto, GuteKüche)
only recipe pages get one, so browsing a portal's list means opening every recipe to see
whether it was already rated.

## Alternatives considered

- **Port the `web-` ID rule to TypeScript** (canonical URL plus SHA-256 in the extension):
  a third copy of the rule next to Python and C#, kept in parity by a fixture. Rejected:
  the backend already has `WebRecipeId.RecipeIdFor`; the batch endpoint takes addresses.
- **Card selectors per portal** (like `selectors.ts` for Chefkoch): five DOMs to learn and
  keep up with redesigns, not checkable from the build container. Rejected for a generic
  rule: every same-site link outside navigation and the page's header and footer is a
  candidate (a card's own header or footer counts), the backend answers only for known
  recipes, the badge goes into the link's `article`/`li` (else its parent) only when that
  holds no other recipe link, otherwise right after the link (fail safe: never one
  recipe's light next to another dish).
- **Import unknown recipes from lists**: rejected, as on Chefkoch (tool character, no batch
  scraping, `docs/plans/auto-2026-12-08-more-portals.md`).

## Fit

Extends the existing list badges (same badge, same idempotency marker, same read-only
batch endpoint) to the portals; no new concept, setting or UI in the app. The badge stays
clickable into the app's recipe page, like on Chefkoch.

## Design

- `POST /api/verdicts/batch` accepts optional `urls` next to `ids` (together at most 100),
  answers under the address as sent and adds `urlIds` (address → recipe ID). Additive and
  backward compatible for installed extensions.
- Extension: `lib/portal-links.ts` (pure link collection and card lookup),
  `content-portal-list.ts` (batches of 100, at most 300 links per page, content links before
  sidebars, the page's own address in the first batch so a link back to the current recipe
  gets no second light, start over on client-side navigation), manifest entry for
  the five portals, `lib/backend-url.ts` shared with the Chefkoch list script.

## Architecture

Runtime stays a pure DB lookup: `WebRecipeId` is pure, no import path, no network
(ADR 0001). The extension keeps no copy of the ID rule.

## Test strategy

- C#: `VerdictEndpointsTests` (addresses keyed as sent, `urlIds`, cap over ids plus urls,
  overlong address skipped, Chefkoch links in any form normalised, importer never called).
- Extension (Vitest/jsdom): link collection rules, batching, clickable and non-clickable
  badge, idempotency, errors, a page-level article with two teasers, a grid of bare links,
  a card's own header, a link back to the current recipe, client-side navigation.

## Risks

- Generic link rule may badge a non-card element (e.g. a text link in an article body): the
  badge then sits right after that link, never at the end of a container with several
  recipes; only known recipes get one.
- Privacy: the extension now sends the page's same-site link addresses to the household's
  own backend (not to third parties); documented in the extension README.

## Acceptance criteria

- Cards of known recipes on the five portals show the traffic light, unknown ones nothing.
- No import is triggered from a list page.

## Out of scope

Pages that load cards after `document_idle` (infinite scroll); other portals
(`extension-any-site`, separate PR).
