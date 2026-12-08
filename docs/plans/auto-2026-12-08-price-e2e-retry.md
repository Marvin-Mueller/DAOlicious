# Price E2E fully retried

Status: implemented · Date: 2026-12-08 · Origin: automatic (backlog `price-e2e-retry`, idea from #168)

## Problem and benefit

`e2e/tests/shopping-prices.spec.ts` already retries the "tick off and note a price" step,
because other phone specs share the shopping list. The final "re-add and see the price"
step was not retried, and it asserted the exact text `Zuletzt 2.40`: a spec that clears
lines in between, or one that picks a market for the trip (then the note reads
`Zuletzt 2.40 bei <market>`, #159), made it fail although the app works. Flaky CI costs
review rounds and Actions time.

## Alternatives considered

- **A line name no other spec clears**: the clean-up specs remove all ticked-off lines,
  whatever their name, so a name alone does not help with the market wording.
- **Serial E2E runs**: slower for every PR.

## Design

Wrap the final step in `toPass` (reload, re-add the line only if it is missing, assert a
note that starts with `Zuletzt 2.40`), and raise the test timeout for both retries.

## Architecture

Test only; no app change.

## Test strategy

The spec itself, run locally on the phone profile (green).

## Risks

None for users. A real regression (no price note) still fails after 30 s.

## Acceptance criteria

The price spec no longer fails when other specs touch the list or the trip market.

## Out of scope

Isolating the shopping list per spec (see backlog `e2e-empty-favourites` for the idea of a
second seeded household).
