# Plan: untick all ingredients

Status: done (PR #144) · Date: 2026-12-08 · Origin: automatic (idea for later from #110)

## Problem and benefit

Ticked-off ingredients are kept per recipe for the browser session and shared between the
recipe page and the cooking mode (#110). Cooking the same recipe twice in one session (a
second batch, lunch and dinner) starts with every line already ticked, and the only way
back is to untap each line by hand.

## Alternatives considered

- **Clear the ticks when the cooking mode is opened**: loses ticks made on the recipe page
  on purpose (shopping, preparing); rejected.
- **Clear after a time (e.g. 6 h)**: invisible rule, surprising; rejected.

## Design

- New component `Components/UI/ChecksReset.razor`: a quiet button "Untick all" with
  `data-checks-reset="<recipe id>"`, `hidden` until at least one ingredient is ticked.
- `wwwroot/js/recipe-checks.js` owns the storage key: it handles the click (removes
  `dao-cook-checks:<id>` from sessionStorage, announces `dao-checks-changed`), unticks the
  recipe page's boxes and shows/hides the button. `cooking.js` re-applies its ticks on
  `dao-checks-changed` and announces it after each tap, so the button appears there too.
- Recipe page: below the ingredient list. Cooking mode: below the list on the first screen.
- Texts: `Recipe.CheckOff.Reset` in all five locales.

## Architecture

Browser-only state, no server change, no data. Fits ADR 0023 (own component, own script
code next to the code that owns the storage key).

## Test strategy

Playwright (`handy`): tick on the recipe page, button appears, tap it, all unticked and
the button hides; in the cooking mode the same, and the state carries over to the recipe page.

## Risks

Low; without script the button stays hidden (ticks are on screen only then anyway).

## Acceptance criteria

- Button only visible with at least one tick, on both pages; one tap clears all ticks of
  that recipe on both pages; focus stays usable, no horizontal scroll.

## Out of scope

Unticking steps on the recipe page (they are not kept anyway).
