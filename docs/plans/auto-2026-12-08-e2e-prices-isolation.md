# Independent price E2E

Status: built · Date: 2026-12-08 · Origin: automatic (backlog `e2e-prices-isolation`, idea from #146)

## Problem

`shopping-prices.spec.ts` ticks off its own line and then types a price for it in the
"Note prices" sheet, which lists the ticked-off lines. Other phone specs on the shared
list (print view, own lines) clear all ticked-off lines as their clean-up; when that lands
in between, the line is gone and the test fails (seen in a full local run in #146).
Separately, a `dotnet test --blame-hang` dump in `tests/*/TestResults/` was nearly committed.

## Alternatives considered

- **One serial file for every spec on the shared list**: about ten specs touch the list;
  merging them would make a huge file and slow the run.
- **A per-line delete endpoint for clean-up**: product change only for tests.
- **Retry only the racy step** (chosen): the add, tick, price and save step runs inside
  `expect(...).toPass()` with a fresh item name per attempt and short step timeouts; the
  rest of the test is unchanged.

## Design

- `e2e/tests/shopping-prices.spec.ts`: step in `toPass({ timeout: 45 s })`, test timeout 90 s.
- `.gitignore`: `TestResults/`.

## Tests

Full `scripts/e2e.sh` green (152 passed).

## Risks, acceptance, out of scope

A failed attempt may leave one ticked-off test line behind until the next clean-up; no
assertion counts lines. Out of scope: isolating the other shared-list specs.
