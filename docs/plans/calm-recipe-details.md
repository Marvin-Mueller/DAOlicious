# Calm recipe details (wish 49f)

Status: stage 1 live (#507), stage 2 in progress, 2026-12-10. Origin: automatic, backlog entry 49f
`calm-recipe-details` (the maintainer's look-and-feel wishes 49a to 49l, 2026-12-10, from a
hands-on test of a commercial recipe app).

## Problem and benefit

Ingredient lines are one run of text ("200 g Kartoffeln", "1 ½ EL Butter"), so the names
start at different places and the amounts are hard to scan, above all in the cooking mode
where the phone lies on the counter. Setting a timer needs a time written in the step;
there is no way to set one by hand, and the large timer does not say when it ends.

## What already exists (checked 2026-12-10)

Most of the cooking-mode part of the wish is live (docs/features/cooking-mode.md):
- a thin progress line under the cooking mode's bar (`cook__progress`, counts screens),
- "Schritt 3 von 7" (plus "Teil 2 von 3" for split steps) on every screen,
- swipe between steps (js/cooking.js, 60 px mostly horizontal move),
- running timers in a fixed tray above back/next on every step, opening the large timer.

So the stages below only build what is missing.

## Stages

| Stage | What | State |
|---|---|---|
| 1 | **Amount column**: amounts in their own right-aligned column with tabular figures on the recipe page, in the cooking mode (prepare screen and "Dafür brauchst du") and in the design catalogue | live (#507) |
| 2 | **Timer by dragging**: the large timer can be set by dragging around its ring (snapping to whole minutes, keyboard with arrow keys), a time named in the step opens it already set; the timer shows its end time ("endet um 12:28") | this PR |
| 3 | **Timer pill**: the running-timer tray becomes a small pill at the screen edge, matching the glass of 49b once that is live | open, after `glass-bars` |

## Fit

- **Flow:** no new place. The column changes how existing lists render; the same
  component serves the recipe page and the cooking mode, so both read the same.
- **Concepts:** no new term or setting. The amount is cut from the line as it is shown
  (already scaled to "Today for", adapted lines included), so scaling (`Portions`) and the
  adapted view (ADR 0034) stay the single source.
- **Design system:** one new pattern, `AmountLine` (component) with `css/amount-line.css`,
  shown in `/design` under "Zutatenliste". A flagged line's traffic-light dot moves to the
  left edge of the amount column, so it no longer pushes the name out of line.
- **Architecture:** the cut is a pure function `IngredientAmount.Split` in
  `DAOlicious.Runtime` next to `Portions` (the shared library a native app will use,
  ADR 0072). Presentation only: string reading of the shown text, no knowledge base, no
  rating, no ingest change.

## Design (stage 1)

- `IngredientAmount.Split(line, unit)`: leading numbers, fractions ("½", "1/2"), ranges
  ("2-3", "2 bis 3", "2 to 3") and one unit word (a short de/en/es list plus the line's
  stored unit) form the amount; the rest is the name. No leading number ("Salz und
  Pfeffer", "Saft von 1 Zitrone"): the line stays whole. An amount longer than 9
  characters ("1 ½ - 2 ½ EL") stays in the line, so the column stays narrow.
- `AmountLine.razor`: a two-column grid (amount 4.75em, name), a real space between them
  so screen readers and copying read "200 g Kartoffeln". For an adapted line the amount
  comes from its first, unchanged part.
- Print keeps the two-column list; the amount column prints like on screen.

## Tests

- Unit: `IngredientAmountTests` (numbers, fractions, ranges, glued units, de/en/es, stored
  unit, lines that stay whole, adapted first part).
- Web: the cooking mode renders the scaled amount in the column (`AudienceTests`).
- Visual: phone screenshots light and dark of the recipe page, adapted view and cooking mode.

## Risks

- Odd source wording ("1 Dose (400 g) Tomaten") keeps the bracket in the name; acceptable.
- Lines in a language without listed units only lose the unit to the name column; nothing
  is hidden.
- Known limit: the column is per line (`minmax(4.75em, max-content)`), so a line whose amount
  is wider than 4.75em ("250-300 g", "1 Packung", or a flagged "1 Becher" with its dot) starts
  its name a little further right than the others. Most amounts fit; a shared column across
  the list (`subgrid` on the lines) is the follow-up if it shows in real recipes.
- A watched ingredient without its own line (cooking mode, "Darauf achten") has no amount
  and renders without the column.

## Out of scope

Shopping list rows (they already have their own quantity field), the share text and the
print layout beyond the column itself.
