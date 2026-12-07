# a11y gate on more pages

Status: done · Date: 2026-12-07 · Origin: automatic (backlog `a11y-ci-more-pages`, idea from #120)

## Problem and benefit

The axe gate from #120 checks eight main pages. Cooking mode, diary, person settings and the
markets list were not covered, so contrast and naming regressions there slip through.

## Alternatives considered

- Desktop as well: doubles CI time, no new rules (kept phone only, like #120).
- Excluding the whole markets page (as `security-headers.spec.ts` does): would skip the lists
  that people use; instead only the map canvas is excluded and tile requests are answered
  with a blank PNG, so the page is the same with and without network.

## Design

`e2e/tests/a11y.spec.ts`: nine more paths, `exclude('.market-map__canvas')`, route for
`tile.openstreetmap.org`. Violations found are fixed in the same PR:
`label-content-name-mismatch` on the market note button (aria-label replaced by visible
text plus a visually hidden market name; unused key `Markets.Notes.Open` removed).

## Architecture

Test-only plus one Razor attribute; no project or dependency change.

## Test strategy

The spec itself; local run on the phone profile, light and dark.

## Risks

None beyond a longer E2E run (~18 more tests, a few seconds).

## Acceptance criteria

All listed pages pass serious/critical axe rules in light and dark.

## Out of scope

Desktop profile; sheets opened (covered by `sheets.spec.ts`).
