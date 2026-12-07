# Plan: Partial substitute on the shopping list

Status: done · Date: 2026-12-07 · Origin: automatic (backlog `partial-substitute-shopping`, idea from #118)

## Problem and benefit

Since #118 the recipe page names the substitute that helps most people when none suits the
whole table ("for Robin lactose-free cream works, for Kim it stays a problem"). The shopping
list still showed only the original with "no substitute known" for everyone, so the
household had to remember the partial substitute themselves.

## Alternatives considered

- **Replace the original with the partial substitute**: wrong for the people it does not
  help (milk allergy). Rejected.
- **Only extend the warning text**: nothing to tick off in the shop. Rejected.
- **Scale the amount by the helped share**: guesses how the household splits the dish;
  units like "1 Becher" would become fractions. Rejected for now: the extra line has no amount.

## Design

`ShoppingList.Apply` (Data, pure): when no candidate fits everyone, it asks
`RecipeEvaluation.PartialSubstitutionFor` (same choice as the recipe page). If there is one,
the original stays, marked for the people it is still a problem for, and an extra entry
follows: substitute name, `Replaces` = original, `ForPeople` = helped people, no amount,
substitute's department and product hint (shared `Swapped` helper with the everyone-case).
The page and share text render it with the existing swap hint ("statt Sahne, für Robin").
No schema change: the extra line is a normal `ShoppingEntry` in `shopping-list.json`.

## Architecture

Runtime path only compares stored flags with settings (no scoring, no knowledge base),
domain `PartialSubstitution` reused, no new dependency.

## Tests

`ShoppingListSubstituteTests`: partial line with people and no amount, merged line with the
swap hint, one person never gets a partial line, no candidate at all keeps the old warning.

## Risks

Entries added before this change keep the old warning until the recipe is added again.

## Acceptance criteria

Two people (lactose, milk allergy), cream with only a lactose-free candidate: the list shows
"Laktosefreie Sahne · statt Sahne, für Robin" and "Sahne 200 ml · kein Ersatz bekannt, für Kim".

## Out of scope

Recipe list marker "helps most of you" (separate idea from #118).
