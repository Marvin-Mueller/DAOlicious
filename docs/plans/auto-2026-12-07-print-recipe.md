# Print view of the recipe page

Status: built · 2026-12-07 · origin: automatic (backlog entry `print-recipe`, feature map
"Share a recipe (link, export as PDF/text)")

## Problem and benefit

People with histamine or lactose intolerance often cook from paper or send a recipe to
someone who cooks for them. Printing the recipe page today prints the whole app: the top
bar, chips, buttons, the dark theme, and the coloured dots that carry the meaning of the
ingredient marks get lost on paper. A print view gives a calm page with the rating, the
reasons, the ingredients with the substitute for the chosen party and the steps. On the
phone the print dialog also offers "Save as PDF", which covers the feature map's
"export as PDF" without any server-side PDF rendering.

## Alternatives considered

- **Server-side PDF** (e.g. a PDF library or headless browser on Fly): new dependency,
  memory on the single small machine, slower; the browser already renders PDFs. Rejected.
- **A separate print page** (`/recipe/<id>/drucken`): duplicates the recipe markup and
  drifts from it. A print stylesheet on the same page reuses everything. Rejected.
- **Footnotes at the end of the page**: the "Why?" list stays where it is (top, as on
  screen) and is numbered; the flagged ingredient carries the same number. Moving it to the
  end would hide the most important part on page 2. Chosen: numbered list in place.

## Design

- `wwwroot/css/print.css` (new, linked in `App.razor`): `@media print` hides navigation,
  chips, buttons, forms, notes, media, tours and toasts; one column, no sticky aside,
  ingredients in two columns, the verdict panel as an outline instead of a tint, ticked
  lines printed plain, "Why?" items numbered with a CSS counter. `@media screen` hides
  `.print-only`.
- `tokens.css`: the dark theme blocks are wrapped in `@media screen`, so paper is always
  light even when the phone is in dark mode.
- `RecipeDetail.razor`: a print-only `<sup>` with the flag's position in the "Why?" list
  next to every flagged ingredient; a quiet button "Print or save as PDF" in the actions row
  (now always rendered; the source link and re-rate stay conditional); a print-only footer
  with the source address and the existing "no medical promise" text (`About.Disclaimer`).
- `wwwroot/js/print.js` (new): reveals `[data-print]` buttons and calls `window.print()`.
  Without script the button stays hidden; the browser menu prints the same view.
- New icon `printer`, keys `Recipe.Print`, `Recipe.Print.Source` in de, en, es, gsw-zh,
  gsw-be.

## Architecture

Pure presentation in `DAOlicious.Web` (page, CSS, a few lines of JS). No new data, no DB,
no network, nothing at ingest. The numbers come from the already evaluated flags of the
page (`RecipeEvaluation`, same order as "Why?"). Fits `docs/architecture.md`; no ADR.

## Test strategy

- `RecipePrintTests` (web, WebApplicationFactory): footnote numbers follow the "Why?"
  order and sit next to the right lines; the button is rendered hidden and the CSS/JS are
  linked; the footer has source and caveat; hand-typed recipes print no source line.
- Visual: Playwright with `emulateMedia({ media: 'print' })` in light and dark colour
  scheme (paper light in both), plus a PDF render; phone screenshots of the button in
  light and dark.

## Risks

- Browsers differ in print layout (columns, page breaks). Kept to widely supported CSS
  (`columns`, `break-inside: avoid`).
- `@page { margin: 1.5cm }` is a physical unit outside the token scale; tokens do not
  apply inside `@page`.

## Acceptance criteria

- Printing the recipe page shows title, time, rating with numbered reasons, ingredients
  (substitute for the chosen party, footnote numbers), steps, source and caveat; no
  navigation or buttons; light on paper in both themes.
- Button visible with script, works on phone and desktop.
- All suites green.

## Out of scope

- Printing the shopping list or the week plan (possible follow-ups).
- A share link to a public recipe page (needs a public route, privacy decision).
