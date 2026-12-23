# 0071. Heat state per flag for heat-labile traits

- Status: accepted
- Date: 2026-12-09

## Context
Pollen-related food allergies (feature: [pollen-food-fit](../features/pollen-food-fit.md)) mostly
matter only when the food is eaten raw: the main allergens are destroyed by heat. Whether a
line reaches the plate raw or heated belongs to the recipe line, not to the ingredient (apple
in a muesli versus apple in a cake), like the structural role and the cooking context. The
runtime must not read the steps or the knowledge base (ADR 0001); it only compares stored
flags with the profile, as for amount classes (ADR 0028).

## Decision
1. **Ingest decides the heat state.** For every flagged line that carries a heat-labile trait
   (`TraitHeatRule.HeatLabile`: the pollen traits), the scorer stores `heat` in the flag
   (`flags_json`, `"heat": "heated"`, `"raw"` or `"unknown"`), together with `heat_labile`, the
   pollen kinds of the line that cooking removes (so the runtime never asks the knowledge
   base); both left out otherwise. The input
   is the cooking context of the line and the steps, decided in the ingest next to the
   context (`cooking_context.py`). In every context, `Baking` and `Searing` included, a line
   is heated only when a step that names it as a whole word heats it (a heat verb in a
   clause about it, not in "Den Reis kochen und den Apfel würfeln" or "Äpfel würfeln und in einer Pfanne die Zwiebeln anbraten", or into a dough or form that one of the next two steps bakes) and no step uses it without
   heating it (fruit laid on a base baked blind, "the rest eaten with it"); the context alone
   heats nothing. A step naming it only in a compound ("Apfelsaft") can keep it unknown but
   never makes it heated. A garnish, "ungekocht" or "after baking/cooking" step makes a line
   raw before anything else.
2. **Nothing turns heated by guessing.** `unknown` counts as raw. A food whose reaction
   survives heat, or whose sources do not clearly say it is heat labile, is never lifted: the
   knowledge base marks only the heat labile kinds of an entry (`heatLabile`), so a missing mark means heat stable,
   whatever the heat state.
3. **Per person, a strictness of the trait** (ADR 0029 decision 2): the mask
   `IntoleranceSettings.CookedFine`, offered only for heat-labile traits. `VerdictRule.LoadFor`
   drops the trait from a flag's load only for a heated, not heat-stable line and a person
   with the mask; in a group every person must have it. A lifted line stays a reason under
   "Why?".
4. **Flags version bump**, no schema change: the field lives inside `flags_json`; re-rating
   follows from the changed rules stamp (ADR 0019). Rows without `heat` count as raw.

## Consequences
- The heat state is a second per-line class next to the amount class; both are lifted by
  their own mask and never by each other.
- The heuristic can only err on the safe side (raw); its quality is measured in the golden
  set. A wrong "heated" is the one risk, so the rule needs every step naming the food to heat it.
- Later heat-labile traits reuse the same field and mask. (Latex-fruit syndrome was meant to be one; its
  sources do not show it for every food, so by decision 2 it is heat stable.)

## Alternatives
- **Raw or cooked as a context value** (`CookingContext.Raw`): the context picks substitutes
  and has one value per line; "heated" cuts across baking, searing and sauce.
- **Deciding at runtime from the steps**: a text lookup at runtime (ADR 0001).
- **A separate "raw only" trait per pollen**: two bits for one allergy and a second place for
  the same choice (ADR 0029 decision 1).
