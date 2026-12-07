# Plan: print the shopping list and the week plan

Status: implemented · Date: 2026-12-07 · Origin: automatic (backlog `print-shopping-week`, idea from #44)

## Problem and benefit

The recipe page can be printed or saved as PDF (`css/print.css`), but the shopping list and
the week plan cannot. Printed, they would show buttons, forms and market cards. A paper
shopping list with boxes to tick off, or the week on the fridge door, is an everyday wish
for households where not everyone uses the app.

## Alternatives considered

- **A separate print page per list** (`/einkauf/drucken`): duplicates the rendering and
  drifts from the page; rejected. A print stylesheet prints the very same data.
- **PDF generated on the server**: needs a PDF library and adds runtime work; the browser's
  "Save as PDF" already does this; rejected.

## Design

- `Components/UI/PrintButton.razor`: quiet icon button (`data-print`, hidden without
  script), reuses `js/print.js` and the existing text key `Recipe.Print`.
- Shopping list header: printer next to the share button while something is open
  (wrapped in `.page-header__tools`). Week plan header: printer before the week arrows
  while the week has dishes.
- `wwwroot/css/print-lists.css` (own file, loaded by `PageAssets`): on paper the shopping
  list shows the recipes, then the open lines by department in two columns with the empty
  round box to tick with a pen, substitutes and product hints; the add form, done lines,
  markets, sharing and "clear" are hidden. The week plan prints all seven days in two
  columns with slot, title, traffic light and party; navigation, "Fill the week",
  "Week onto the shopping list", "+ Recipe" and remove buttons are hidden, past days are
  not dimmed.

## Architecture

Web only (Razor + CSS), no new data, no runtime cost beyond markup. No ADR needed.

## Test strategy

`e2e/tests/print-lists.spec.ts` (phone): tap the printer (stubbed `window.print`), assert
the dialog was requested, then emulate print media and assert the lines stay and the
controls are gone; the test cleans up its line and dish. Existing a11y and sheet specs
cover the pages.

## Risks

Browser print engines differ slightly in multi-column breaks; `break-inside: avoid` keeps
groups and days whole.

## Acceptance criteria

- Printer button on both pages (only with something to print), opens the print dialog.
- Paper shows no controls, light colours, readable in two columns.

## Out of scope

Choosing which days or departments to print; printing ticked-off lines.
