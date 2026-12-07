# Tolerable alternatives on yellow and red recipes

Status: done (PR) · Date: 2026-12-07 · Origin: automatic (backlog `similar-tolerable`, score 2.5)

## Problem and benefit

A red recipe is a dead end today: the page says "doesn't suit" and offers nothing else. A
yellow one may be more work than wanted. Up to three green recipes of the same category
for the chosen party ("Today for") turn that moment into a next step.

## Alternatives considered

- **Similarity by ingredients** (shared canonical names): better matches, but needs a
  ranking that is hard to explain and more work; categories are already stored (ADR 0012)
  and easy to understand. Rejected for now, noted as an idea.
- **Link to the list filtered by category**: cheaper, but one more tap and no direct
  suggestion. Rejected.
- **Show on green recipes too**: no need there, it would only add length. Rejected.

## Design

- `Web/Recipes/RecipeAlternatives.cs` (pure): `Offered(verdict)` (yellow, red) and
  `Pick(recipeId, tags, evaluated, extras, people)`: green for the party, not the recipe
  itself, not deleted, not answered "not tolerated" by someone at the table, at least one
  shared category (the household's own categories win over the suggested ones). Order:
  nobody at the table dislikes anything in it, most shared categories, favourites, title.
- `Components/UI/TolerableAlternatives.razor`: section "Das passt stattdessen" with list
  rows like the recipe list (thumbnail, title, badge, time). Red: right under the verdict
  (and tastes); yellow: below the steps, because the recipe can still be cooked.
- Texts `Recipe.Alternatives`, `Recipe.Alternatives.Hint` in all locales.

## Architecture

Runtime only reads: `IRecipeQuery.Query` with the party's settings (the same query the
list page runs; `VerdictRule` compares precomputed flags), `recipe-extras.json` for
categories, trash and "tolerated it?". No scoring, no network, no LLM. The page gets data
through `IRecipeQuery` (ADR 0004). No schema change.

## Tests

`RecipeAlternativesTests`: offered only on yellow/red, order and limit, recipe itself left
out, no category means nothing, dislikes last, own categories, trash and "not tolerated"
(only from the party), page tests for red (links shown) and green (no section).

## Risks

The list query runs a second time on yellow/red recipe pages; it is the same cost as the
list page and fine for a household-sized DB. A failure only hides the section (logged).

## Acceptance criteria

- Red and yellow recipe pages show up to three green recipes of the same category for the
  chosen party; green pages show nothing; without a matching recipe there is no section.

## Out of scope

Similarity by ingredients, "show more", alternatives in the week plan (`week-plan-fill`).
