# a11y gate with sheets open

Status: built (PR #150) · Date: 2026-12-08 · Origin: automatic (idea for later `a11y-sheets` from #130)

## Problem and benefit

The axe gate (`e2e/tests/a11y.spec.ts`, #120, #130) checks pages as they load. Bottom sheets
are native popovers and stay hidden then, so axe never looked at the filter, guest, share,
note, tags, diary entry or market note sheets. A contrast or label regression inside a sheet
would ship unnoticed, although the sheets hold most of the app's forms.

## Alternatives considered

- **One test per sheet**: every new sheet would need its own test; easy to forget. Rejected.
- **Check whole pages with all sheets open at once**: overlapping popovers hide each other
  and produce false contrast findings. Rejected.

## Design

For a short list of pages with sheets, open each `[popover]` with an id one after the other
(`showPopover`), run axe only on that sheet (`include('#id')`, same tags and the same
serious/critical filter via `seriousViolations(page, only)`), close it again. New sheets on
these pages are covered automatically. An empty shopping list has no sheets, so the test
adds one own line first (phone only, shared list: other specs do the same, no exact counts).
A page without any sheet fails with a hint, so the list cannot silently go stale.

## Architecture

Test-only change in `e2e/`; no app code.

## Test strategy

The spec itself; ran green locally in light and dark (50 a11y tests).

## Risks

Each page adds about one second per scheme to the E2E job.

## Acceptance criteria

Every sheet on `/`, a recipe, `/einkauf`, the diary and the markets list is checked in light
and dark, and the gate stays green on master.

## Out of scope

Sheets that only appear in special states (walking order needs a chosen market; it is
checked when such a state is set up in a later spec).
