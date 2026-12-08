# Plan: adapted version everywhere (wish 15d)

Status: done · Date: 2026-12-08 · Origin: automatic (developer agent), wish 15d in
`docs/automation/ideas.md`, design in [ADR 0034](../adr/0034-recipe-variants.md) and
[`auto-2026-12-08-rewrite-design.md`](auto-2026-12-08-rewrite-design.md), stage 15b in
[`auto-2026-12-08-rewrite-deterministic.md`](auto-2026-12-08-rewrite-deterministic.md)

## Problem and benefit

Since 15b the recipe page shows an adapted version (substitutes in the lines, next to the
original in the steps). But "Schritt für Schritt kochen" still shows the recipe as written with
per-line hints, the shared text lists originals with "→ substitute", and the shopping list buys
a substitute with a ratio (e.g. half the amount) in the original's amount. The cook sees one
text on the page and another one at the stove.

## Alternatives considered

- **A cookie for the version:** rejected in ADR 0034 (a printed or shared link could show
  another text than the screen).
- **Rendering adapted step segments as whole steps in cooking mode:** cooking mode splits steps
  into screens and timer chips (`StepSplitter`, `StepTimers`), so a pre-split step does not fit;
  instead each text piece is marked with the same swaps (`AdaptedRecipe.MarkStep`).
- **A `?fassung` on "Auf die Einkaufsliste":** the list keeps its rule (substitutes instead of
  originals, ADR 0034 point 4) in both versions, so the switch changes nothing there; only the
  amount follows the substitute's ratio.

## Fit

- **Flow:** no new control. The existing "Schritt für Schritt kochen" link and the close link
  of cooking mode carry `?fassung=original` (plus `?original=1` for an untranslated text) in
  both directions; the share sheet text follows what the page shows.
- **Reused:** `AdaptedRecipe` (Data, pure), the `AdaptedText` component with its marks, the
  texts "statt …" and "(Menge × …)", the cooking-mode line layout (`shop-item__note--swap`).
- **Not added:** no new page, setting, store or text key except the help answer's extra sentence.
- **Week plan and diary** remembering which version was cooked: out of scope here; the
  versions differ only in text derived at runtime, both entries point to the same recipe.

## Design

- `AdaptedRecipe` carries the swaps it used (`Swaps`) and `MarkStep(text)` for a piece of a step.
- `RecipeAdaptSwitch.Query(untranslated, asWritten)` builds the shared query for recipe page ↔
  cooking mode.
- `CookingMode.razor`: `?fassung=original` → as written; otherwise `AdaptedRecipe.For` with the
  same factor as the page. Changed lines show the substitute (marked) and "statt X"; step text
  between timer chips is marked like on the page.
- `RecipeShareText`: optional `adapted`; changed lines read "200 ml Laktosefreier Rahm (statt
  Rahm)", steps "Rahm → Laktosefreier Rahm (Menge × 0,5)" (`AdaptedPlainText`).
- `ShoppingList.FromRecipe`: a substitute with a ratio is bought in `amount × factor × ratio`,
  scaled once like the adapted line.

## Architecture

Runtime only, no schema or contract change, no I/O: everything derives from the evaluated
`RecipeDetail` (ADR 0001, ADR 0034). Data keeps the pure logic, Web only renders.

## Tests

- Data: `MarkStep` and `Swaps`; shopping amount with and without ratio.
- Web: share text with the adapted view; the query helper.
- E2E (`adapted-recipe.spec.ts`, phone and desktop): cooking from the adapted page shows the
  marked substitute on the first screen and in a step, closing returns to the same version,
  "Original" opens cooking as written.

## Risks

- A marked word inside a timer chip ("Sahne 10 Minuten köcheln") is not marked when the chip
  swallows it; chips only hold durations, so this does not happen in practice.

## Acceptance criteria

- Cooking mode and share text show the version the page shows; the switch round-trips.
- The list buys a ratio substitute in the adapted amount.

## Out of scope

Written variants and cooking times (15c), our version (43), plan and diary remembering the version.
