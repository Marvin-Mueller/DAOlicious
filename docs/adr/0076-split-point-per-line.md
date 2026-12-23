# 0076. Split point per recipe line

- Status: accepted
- Date: 2026-12-10

## Context
When only part of the party must avoid a line that goes in late and is not load-bearing (cream
stirred in at the end, cheese over a gratin, chili, nuts as garnish), the household can cook one
pot and take that person's portion out before the line goes in (feature:
[split-portion](../features/split-portion.md)). Whether and where that works belongs to the recipe
line and its steps, like the structural role, the cooking context and the heat state
(ADR 0071). Reading the steps is ingest work; the runtime must not parse steps or ask the
knowledge base for a decision that changes what the household buys and cooks (ADR 0001). The
same answer serves flags (intolerances, diets), dislikes and "likes it mild" (hot lines), which
are not all flags.

## Decision
1. **Ingest decides the split point per ingredient line**, not per flag: the line in
   `ingredients_json` gets an optional `split` object, `{"step": <1-based index into
   instructions_json>, "at": "pot" | "dish" | "serve"}`, written by
   `ingest/daolicious_ingest/split_point.py` next to the other line annotations
   (`departments.annotate`: `department`, `basic`, `tastes`). `pot`: stirred into the pot or pan
   at that step, the portion is taken out before and kept warm; `dish`: goes onto a dish that is
   baked next, the portion goes into its own small dish; `serve`: added at the table or on the
   plate, the portion is served without it.
2. **Missing means no split.** A line gets `split` only when the rules find it (named in a step
   that adds it, not only prepares it; never `Defining`; no step before names it under a
   collective word such as "alle Zutaten"; no line other than basics is first added after it;
   no long cooking after a `pot` split). Unknown wording gives no `split`: nothing is offered
   by guessing. Its quality is measured in the golden set like the heat state.
3. **The runtime only compares.** A pure domain rule (`SplitRule`) offers the split for a line
   when it carries `split`, the line concerns some but not all of the party, and no affected
   person is concerned by an allergy trait (cross-contact: one pot, one spoon, one board).
   It never changes the verdict: a non-defining problematic line is already Yellow, with or
   without a split, and a defining one is never split.
4. **No schema or flags version change.** An optional line field, like `tastes` and `basic`: a
   reader that ignores it shows the recipe as before; rows without it offer no split until the
   next re-rating, which the changed rules stamp triggers (ADR 0019). Written variants and own
   versions carry no split point (their lines and steps differ).
5. **The household's choice is a per-recipe pick**, stored where the substitute pick is
   (`SubstitutePickStore`, [features/substitutes.md](../features/substitutes.md) decision 7):
   one choice per recipe and line, "substitute for everyone" or "split". The affected people
   are computed per party at runtime, so the pick sleeps while they are not at the table.

## Consequences
- Every place that reads the chosen substitute (adapted view, shopping list, cooking mode,
  nutrition note) reads the pick and, for a split, shows the original for the others and the
  portion's substitute (or nothing) for the affected people, with amounts by portion weights.
- A wrong `split` could put a line into a portion it should stay out of; the rules therefore
  only fire on clear wording and the allergy exclusion keeps the worst case away.
- Later per-line step facts (which step a line goes in, for the cooking mode's "Dafür brauchst
  du") can reuse the same matching instead of a second one at display time.

## Alternatives
- **Per flag, like `heat`:** dislikes and mild-taste lines are not flags, and the same line can
  carry several flags.
- **Decide at display time from the steps,** as `StepIngredients` does for the cooking mode:
  that is presentation; here the answer changes what is bought and cooked, so it is a rating
  fact and belongs to the ingest.
- **Split as a new verdict state** ("passt mit Teilen"): a second Yellow for the same meaning
  (tolerable with marked adaptations); the traffic light stays three colours plus "Ungeprüft".
- **Allowing the split for allergies** with a "clean spoon" hint: the app cannot see the
  kitchen; an allergy rated Yellow by a split would read as a promise it cannot keep.
