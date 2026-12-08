# Plan: check the chains' websites (research only)

- Status: done (automatic, developer agent)
- Date: 2026-12-08
- Origin: Marvin's wish 11d (`shop-sites-research`) in `docs/automation/ideas.md`

## Problem and benefit

Wish 11e wants product names and current prices from the chains' websites next to the
household's paid prices. Before any code, each chain has to be checked: official API or
open data, terms of use, robots.txt, stability of the pages, per-store availability.

## Alternatives considered

- Build 11e right away against the pages: rejected, the rule "respect ToS and robots.txt"
  comes first and the rejection of 2026-12-07 stands until a chain is cleared.
- Paid scraper services (Apify, parse.bot): rejected, same terms problem plus running cost.

## Fit

Docs only. The result lives next to the existing shopping research
(`docs/plans/shopping-list.md`, which now links it) and feeds the receipts plan (11a)
and wish 11c. No page, setting or store changes.

## Design

- `docs/plans/shop-sites.md`: verdict per chain, open sources, consequences, sources.
- `docs/product/rejected.md`: one row per chain ruled out entirely and one for wish 11e.
- `docs/plans/shopping-list.md`: link to the new research.
- Changelog fragment `kind: technical` (nothing changes in the app).

## Architecture

Nothing changes. Should a chain ever be cleared, fetching belongs in the Python ingest
(button press, rate-limited, tool character), the runtime only reads stored data
(ADR 0001).

## Test strategy

Docs only: `scripts/check.sh guardrails` and the changelog format test.

## Risks

Terms change. The doc carries its date; whoever builds 11e later re-checks the chain.

## Acceptance criteria

- Verdict for Migros, Coop, Denner, Aldi Suisse, Lidl Switzerland, Volg, Spar, Farmy,
  Edeka, REWE, plus Open Food Facts and Open Prices.
- Every chain ruled out entirely is in `rejected.md` with date and reason.

## Out of scope

Code, contacting chains, contributing to Open Prices.
