# Fix: unit words in shopping names (fix-shopping-unit-word)

- Status: built, automatic (developer agent)
- Date: 2026-12-08
- Origin: backlog row `fix-shopping-unit-word` (issue #298, urgent bug)

## Problem and benefit

The ingest normalises units ("1 kg Kartoffeln" is stored as 1000 g, "2 Esslöffel" as `el`).
`ShoppingList.WithoutQuantity` only dropped the word after the amount when it equalled the
stored unit, so the list showed "Kg Kartoffeln": a wrong name that does not merge with
"Kartoffeln" from another recipe and misses the price noted for "Kartoffeln".

## Alternatives considered

- **Store the written unit at ingest as well**: a schema change and a backfill for a naming
  detail; the runtime already has the raw text.
- **Map normalised units back to written forms**: the ingest's patterns have many written
  forms per unit; a word list mirrors them more simply.

## Fit

1. Flow: none changed; the same list, now with the right names.
2. Concepts: reuses the ingest's unit vocabulary (`_UNIT_PATTERNS` in
   `parse_ingredients.py`) as a word list next to `WithoutQuantity`.
3. Design system: n/a.
4. Architecture: pure change in `DAOlicious.Data/ShoppingList.cs`, runtime stays a string
   operation on stored data (ADR 0001).

## Design

After the amount tokens, a known unit word (case ignored, trailing dot ignored) is skipped
when the line has a stored amount; the old match on the stored unit stays. Without a stored
amount the word stays ("Prise Muskat"), as it is then the only quantity the list shows.

## Test strategy

`ShoppingListTests.UnflaggedLine_Name` gets kg, Esslöffel, Liter, Zehen and a line without
unit; the existing "Prise Muskat" cases keep their names.

## Risks

An item whose name starts with a unit word right after a number ("2 Würfel Zucker" becomes
"Zucker") loses that word; that is the intended reading. Lines already on a list keep their
old names until the recipe is added again.

## Acceptance criteria

"1 kg Kartoffeln" appears as "Kartoffeln" and merges with other potato lines.

## Out of scope

Units in the UI language on the list (`shopping-units-translated`).
