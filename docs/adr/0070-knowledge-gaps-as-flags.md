# 0070. Knowledge gaps are stored as flags, not as a separate list

- Status: accepted, amended by [ADR 0074](0074-unknown-lines-make-a-recipe-uncertain.md) (gaps make a recipe "Ungeprüft")
  and on 2026-12-22 (third gap kind, below)
- Date: 2026-12-09

## Context
The scorer stores only lines the knowledge base knows to be a potential problem; a line no
list knows counts as harmless without a trace (feature: [unknown-lines](../features/unknown-lines.md)).
To say "we do not know this line" per person, the ingest has to store which lines are gaps,
and the runtime has to compare them with a person's settings (ADR 0001: no lookup at runtime).
Products already store their unknown names in a separate column `products.unknown_json`
(ADR 0032), read by `ProductAnswer`.

## Decision
1. **A gap is a field of a flag.** `FlaggedIngredient` gets `Gap` (`None`, `Unknown`,
   `Histamine`). A line with a gap and no load is stored as a flag with an empty load; a line
   with both carries the gap on its existing flag. The knowledge base decides the gap at
   ingest in one place (`GapOf`); the runtime only reads it.
2. **Flags version 7, no schema change.** The field lives inside `flags_json`;
   `CurrentFlagsVersion` and the contract file move to 7. Re-rating after the update follows
   from the changed rules stamp (ADR 0019).
3. **The per-person meaning stays in `VerdictRule`**: which gap counts for whom (any setting
   for `Unknown`, histamine on for `Histamine`, own experience first) and what it does to the
   verdict. Gaps never make a recipe Red.
4. **Coverage is an ingest by-product** in `ingest_meta` (`knowledge_coverage`: counts and the
   most frequent gap names, canonical names only), shown by `/ops/status`. No new table.
5. Products keep `unknown_json` (their "not sure" answer is a different rule), but compute it
   with the same `GapOf`.

## Amendment (2026-12-22): allergens get a gap kind of their own
Decision 1 let a histamine entry answer for everything, although that list says nothing about
allergens or lactose: a food without a trait entry passed as checked and could be Green for someone
who must avoid it. `GapOf` now answers two questions, histamine and allergens (with lactose), each
from its own lists, and `Gap` gets the value `Allergens` for "histamine known, allergens not
checked". Foods checked to carry none stand in our own `allergen-free.json`; a test fails when a
histamine alias is in no list. Flags version 10; an older app reads the new value as `Unknown`,
which is stricter, never Green. Rejected: treating a missing trait entry as "carries none" and
relying on tests against the histamine list alone, because CI does not have that list (ADR 0016).

## Consequences
- One list of reasons per recipe: the "why" panel, the verdict and the extension's API read
  gaps from the same flags as every other reason.
- An older app image (rollback) reads a version-7 flag without knowing `gap`: an empty load is
  not problematic for anyone, so it rates as before. Stage 1 tests this.
- `flags_json` grows by one small flag per gap line.
- Every consumer that lists flags (why panel, shopping substitutes, week plan, diary
  suspects, allergy card) must skip load-less gap flags where it lists problems; stage 1
  checks each.

## Rejected alternatives
- **Separate column `recipes.unknown_json`** as for products: a schema bump, two places for
  reasons, and the runtime would have to merge them into every verdict and "why".
- **Computing gaps at runtime** from the canonical names: a knowledge-base lookup at runtime,
  against ADR 0001.
- **A fourth verdict for recipes:** see the plan; Yellow with a "check yourself" step fits the
  existing three-state verdict.
