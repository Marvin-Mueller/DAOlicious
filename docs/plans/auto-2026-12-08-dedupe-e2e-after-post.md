# One `afterPost` helper for the E2E specs

- Status: done
- Date: 2026-12-08
- Origin: automatic (developer agent), "Ideas for later" of #157

## Problem and benefit

Seven phone specs carry their own identical copy of `afterPost` (wait for Blazor's
enhanced navigation after a form post), although `e2e/tests/fixtures.ts` already exports
the same function. A fix to the wait (e.g. a timeout or a second event) would have to be
made eight times, and every new spec tends to copy it again.

## Alternatives considered

- A new helper module: `fixtures.ts` is already the shared module every spec imports.
- Leave it: the duplication gate only blocks *new* clones, so the copies would stay.

## Design

Delete the local `afterPost` (and the then unused `import type { Page }`) from
`print-lists`, `shopping-move-aisle`, `own-entry-department`, `shopping-prices`, `sheets`,
`plan-leftovers` and `walk-order`, and import `afterPost` from `./fixtures`.

## Architecture

Tests only; no app change.

## Test strategy

`npx tsc --noEmit` over the E2E project, the touched specs on the phone profile
(`scripts/e2e.sh`), CI E2E job.

## Risks

None: the shared function is byte-identical.

## Acceptance criteria

No `async function afterPost` outside `fixtures.ts`; E2E green.

## Out of scope

Other repeated spec helpers (recipe planning); a later sweep can move them.
