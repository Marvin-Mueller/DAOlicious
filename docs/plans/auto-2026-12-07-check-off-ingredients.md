# Check off ingredients and steps on the recipe page

Status: built (PR) · Date: 2026-12-07 · Origin: automatic (backlog `check-off-ingredients`)

## Problem and benefit

While cooking from the phone it is easy to lose your place: which ingredients are already
in the bowl, which step comes next. Tapping a line to strike it through is the common
pattern of recipe apps and costs nothing.

## Alternatives considered

- **Store the ticks** (server or `localStorage`): rejected. Ticks belong to one cooking
  session; stored ticks would greet you struck through the next time you open the recipe.
- **JavaScript toggling a class on the `li`**: works, but needs ARIA roles to be accessible
  and does nothing without script. A native checkbox gives keyboard, screen reader and
  no-script support for free.
- **Visible checkbox circles**: rejected for now. They add clutter next to the warn/stop
  dots of flagged ingredients; the struck-through line plus a one-line hint is calmer.

## Design

- New UI component `Components/UI/CheckLine.razor`: `<label class="check">` around the
  line content with a visually hidden `<input type="checkbox" autocomplete="off">` (no
  `name`, so never posted; `autocomplete="off"` stops browsers from restoring it).
- `RecipeDetail.razor`: every ingredient line and every step is wrapped in a `CheckLine`;
  one hint line ("Tap ingredients and steps to tick them off") under the ingredients
  heading (under the method heading when there are no ingredients).
- CSS in `app.css`: done lines are struck through in `--color-text-2`, the warn/stop dot
  fades, a done step shows a tick instead of its number; the padding moved from the `li`
  to the label so the whole row is the tap target (≥ 44 px); focus ring on the label for
  keyboard users. Tokens only.
- Locales: `Recipe.CheckOff.Hint` in de, en, es, gsw-zh, gsw-be.

## Architecture

Pure presentation in `DAOlicious.Web`, no data, no endpoint, no script. Runtime path
unchanged (no network, no LLM).

## Tests

- `RecipeCheckOffTests`: every ingredient and step renders as a tick-off line, the hint
  appears once, the checkboxes carry no `name` and `autocomplete="off"`.
- Phone screenshots light and dark plus desktop (Playwright, demo DB): tapping, keyboard
  (Tab + Space), no horizontal scrolling, no console errors.

## Risks

- The cooking mode (#24, merged) has its own step view and does not use these lines; the
  "Cook step by step" button stays above the steps, the tick-off lines are for cooking
  straight from the recipe page.

## Acceptance criteria

- Tapping an ingredient or a step strikes it through; tapping again undoes it.
- Leaving the page and coming back shows nothing ticked (except a back/forward cache
  restore of the very same page, which keeps your place).

## Out of scope

- Remembering ticks across visits, ticking in the cooking mode.
