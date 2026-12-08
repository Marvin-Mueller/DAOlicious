# Plan: E2E without favourite markets

Status: in review · Date: 2026-12-08 · Origin: automatic (backlog entry `e2e-empty-favourites`,
idea from #158)

## Problem and benefit

The E2E data (`scripts/e2e.sh`) seeds one favourite market, because `walk-order.spec.ts`
needs a trip. So no spec can reach the states a new household sees first: no favourites,
and the chain suggestions from #158 ("Aus deinen Ketten in der Nähe", "Hier einkaufen" turns
the market into a favourite). Removing the seeded favourite in a test would race with the
walking-order spec, which runs in parallel. The suggestion flow had only integration tests.

## Alternatives considered

- **Test-only reset endpoint**: rejected; a write endpoint that exists only for tests is
  attack surface in production and still races with parallel specs on the same household.
- **Serial mode for all market specs**: slows the suite and still couples specs through
  shared state.
- **Second household** (chosen): `scripts/e2e.sh` starts a second app on the next port with
  its own data folder (demo recipes and the nearby markets, no favourites). Playwright gets
  a project `handy-fresh` (phone) that runs only `*.fresh.spec.ts` against it; the
  `handy` and `desktop` projects ignore those files. The app needs no change: a household is
  the folder next to the DB.

## Design

- `scripts/e2e.sh`: `fresh` temp folder, seed + `markets.json`, second `dotnet run` on
  `E2E_PORT + 1`, wait for both health checks, `E2E_FRESH_URL` for Playwright, both logs on
  failure, both apps stopped on exit.
- `e2e/playwright.config.ts`: `fresh` pattern, `testIgnore` on the two existing projects,
  project `handy-fresh` with `baseURL` from `E2E_FRESH_URL` (default port 5242).
- `e2e/tests/market-suggestion.fresh.spec.ts`: chain cookie `migros`, the list suggests the
  two Migros markets (Coop hidden), "Hier einkaufen" starts the trip, the hint is gone, the
  market shows as favourite on the markets page; at the end the trip is ended and the
  favourite removed, so a retry (CI retries once) starts from the same empty state.

## Architecture

Test infrastructure only; no production code, no ADR needed. CI calls `scripts/e2e.sh`
unchanged (`.github/` untouched).

## Risks

- A second app adds a few seconds of start-up and some memory in CI; it starts in parallel
  with the first.
- Fresh specs share the second household with each other: each must put it back at the
  end (written in the spec header).

## Acceptance criteria

- `scripts/e2e.sh` green; `--project handy-fresh --repeat-each 2 --workers 1` green (retry-safe).
- Existing projects run exactly the specs they ran before.

## Out of scope

Desktop run of fresh specs, more fresh specs (empty week plan, first person) as follow-ups.
