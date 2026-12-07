# Tick off in the cooking mode

Status: implemented · 2026-12-07 · origin: automatic (backlog `cooking-check-off`, idea from #38)

## Problem and benefit

The recipe page lets the cook tick off ingredients (#38), and the cooking mode can tick them
on its first screen ("Prepare"), but the two do not know about each other: what was laid out
while reading the recipe is unticked again in the cooking mode, and the ingredient lists of
the single steps ("You'll need") cannot be ticked at all. While cooking, that is exactly
where the cook looks.

## Alternatives considered

- **Server-side state** (per household, like the shopping list): overkill for a state that
  only matters for one cooking session and one device, and would need antiforgery forms on
  every tap.
- **localStorage**: survives for days; yesterday's ticks would show up the next time the
  recipe is cooked. sessionStorage (what the cooking mode already uses) ends with the tab.

## Design

- One state per recipe: `sessionStorage["dao-cook-checks:<recipe id>"]`, a list of line
  indexes (as the cooking mode already stores it).
- Recipe page: `CheckLine` gets an optional `CheckKey` (ingredient line index) rendered as
  `data-check-key`; the ingredient list carries `data-checks="<recipe id>"`. A small script of
  its own (`wwwroot/js/recipe-checks.js`, loaded by `PageAssets`) applies the stored ticks on
  load and enhanced navigation and writes them on change. Without script the checkboxes still
  work on screen only. Steps stay screen-only, as before.
- Cooking mode: every ingredient line is a tick button now, also in "You'll need" on step
  screens; same index on every screen, so a tick shows everywhere (`cooking.js` already
  applies the state to all `[data-cook-check]` buttons).

## Architecture

Browser-only UI state, no server change, no data. Fits ADR 0021 (cooking mode on top of the
static page) and ADR 0023 (new script as its own file, ingredient list in its own component).

## Tests

- Playwright `e2e/tests/cooking-checks.spec.ts` (phone and desktop): tick on the recipe page →
  shown in the cooking mode; tick in a later step → shown on the first screen; back on the
  recipe page both are ticked, unticking survives a reload.
- Full e2e suite green locally (72).

## Risks

- A recipe edit that reorders lines in the same session maps ticks to other lines. Rare and
  harmless (ticks are a cooking aid; closing the tab clears them).

## Acceptance criteria

- Ticks are shared both ways between recipe page and cooking mode in the same tab session.
- Step screens' ingredient lines can be ticked.

## Out of scope

- Ticking steps in the cooking mode (it pages through them already).
