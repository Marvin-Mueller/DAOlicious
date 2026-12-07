# Substitutes name the right people

Status: done (PR) · Date: 2026-12-07 · Origin: automatic (backlog `shopping-substitute-per-axis`,
review of #26, note 11)

## Problem and benefit

The shopping list (`ShoppingList.FromRecipe`) swapped a problematic line for the substitute
stored by ingest (`SuggestedSubstitution`, the first candidate) and listed everyone for whom
the original is a problem under "for …". The recipe page, however, picks the first candidate
that solves the problem for the whole audience (`VerdictRule.ChooseSubstitution`, ADR 0007).

So for a party with one lactose-intolerant person and one person with a milk allergy, the
recipe page said "oat cream" while the shopping list said "lactose-free cream, for Robin, Kim":
the wrong product for Kim, and a note that claims the substitute helps her. With only
lactose-free cream known, the recipe page shows "no substitute" while the list still swapped.

Benefit: the list buys what the recipe page shows, and the "for …" note is true. This matters
most for allergies (milk protein), where a wrong substitute is not just a taste issue.

## Alternatives considered

- **Partial substitutes per person** ("lactose-free cream for Robin, still a problem for Kim"):
  more information, but the dish is cooked once for everyone, and the recipe page would show
  something else. Needs a new field on `ShoppingEntry` and a new hint text. Listed as an idea
  for later.
- **Evaluate the recipe for the audience at the call sites** (`EvaluatedFor`): would also drop
  flags that are not relevant, but both callers (`ShoppingEndpoints`, `MealPlan`) would have to
  remember it. The choice belongs to the pure list logic itself.

## Design

- `RecipeEvaluation.ChosenSubstitution(dto, audience)`: maps the domain choice of
  `VerdictRule.ChooseSubstitution` back to the stored `SubstitutionDto` (with its translations).
  `RecipeEvaluation.Evaluate` uses the same helper, so recipe page and list can never differ.
- `ShoppingList.Apply` uses it with the settings of the audience. Without a substitute that
  works for everyone the original stays and is marked "no substitute known" for everyone
  affected, exactly like the recipe page.
- No data model change, no UI change, no new texts.

## Architecture

Pure logic in `DAOlicious.Data` (runtime read side) on top of `VerdictRule` (domain). Only a
comparison of persisted flags with the profiles: no knowledge-base lookup, no network, no LLM.
Fits `docs/architecture.md`; no ADR needed.

## Tests

`ShoppingListSubstituteTests`: lactose only gets the first candidate; a milk allergy skips the
lactose-free product and takes the next one; no candidate for everyone keeps the original and
warns; list and recipe page name the same substitute. Three of the four fail on the old code.

## Risks

Legacy substitutes without a remaining load still count as solving (same rule as the recipe
page). Entries already on the list are not recomputed; adding the recipe again refreshes them.

## Acceptance criteria

- For any audience the list's substitute equals the recipe page's substitute.
- "for …" lists only people whose problem the named substitute solves.

## Out of scope

Partial substitutes per person, re-computing entries already on the list.
