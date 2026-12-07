# Plan: substitute for most people

Status: implemented (automatic), 2026-12-07. Origin: backlog `partial-substitutes` (idea from #61).

## Problem and benefit

When several people eat together, the runtime picks the first substitute that is fine for
**everyone** (`VerdictRule.ChooseSubstitution`). If none is, the "why?" row only says "leave
it out or use sparingly", although a substitute exists that would already help most of the
table ("lactose-free cream for Robin, still a problem for Kim"). The cook loses that
information exactly when it matters: they could cook the part for one person with the
substitute, or know who still has to skip the dish.

## Alternatives considered

- **Let the partial substitute lower the verdict**: rejected. The traffic light stays the
  strictest verdict of the table (CLAUDE.md, central domain rule); a partial fix leaves
  someone with a problem.
- **Store the partial choice at ingest**: rejected. Who sits at the table is only known at
  runtime; the choice is a cheap comparison of the stored candidates with the profiles,
  exactly like the existing full choice.
- **Also show it in the recipe list**: out of scope here (the list row has no room for a
  sentence per person); listed as an idea for later.

## Design

- Domain: `PartialSubstitution.Choose(flag, audience)` (new file, pure). Returns null for a
  single person, when a candidate works for everyone or when none helps anybody. Otherwise
  the candidate that solves the problem for the most affected people, with their positions
  and the positions of those still affected. A candidate that would be a problem for someone
  the original is fine for (soy cream next to a soy allergy) is never offered. Same per-person
  rules as the full choice (label check, own "does not tolerate" list, remaining load).
- Data: `RecipeEvaluation.PartialSubstitutionFor(dto, audience)` maps the domain candidate
  back to the stored `SubstitutionDto` (shared `StoredCandidate` helper with
  `ChosenSubstitution`).
- Web: `Components/UI/RecipePartialSwap.razor` renders one quiet line with a people icon
  below the reason of a "why?" row without a substitute; its own `wwwroot/css/partial-swap.css`.
  Text key `Why.Partial` in all five languages. `data-tour="recipe-why"` on the verdict
  panel for the news spot.

## Architecture

Runtime only compares stored flags with the profiles (no knowledge base, no scoring, no
network). Domain stays pure; Web reads through `RecipeEvaluation` as before. No schema or
contract change.

## Tests

- `PartialSubstitutionTests` (domain): partial choice, full choice wins, single person, helps
  nobody, never hurts someone fine with the original, most people wins and ties go to the
  earlier candidate, own "does not tolerate" list.
- `PartialSwapTests` (web): recipe page with two people shows the line with names; with a
  substitute for everyone no line.

## Risks

Low. Display only; the verdict does not change.

## Acceptance criteria

- With Robin (lactose) and Kim (milk allergy) the cream row of a recipe says
  "Für Robin geht Laktosefreie Sahne, für Kim bleibt es ein Problem."
- The traffic light is unchanged.

## Out of scope

Recipe list, shopping list (it lists the original when no substitute works for everyone).
