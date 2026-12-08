# How-to at the step (wish 34b)

Status: in review · 2026-12-08 · origin: automatic (developer agent), wish 34b (`techniques`).
Design: [ADR 0054](../adr/0054-technique-how-tos-as-tagged-steps.md) and
[auto-2026-12-08-techniques-design.md](auto-2026-12-08-techniques-design.md) (34a).

## Problem and benefit
Recipes say "anschwitzen", "pochieren" or "al dente" and assume the reader knows how. Cooking
around an intolerance means cooking more from scratch, so people meet these words more
often, mid-step with a timer running. A short how-to on the step's screen answers "how
exactly?" without leaving the cooking mode.

## Scope of this PR
Everything ADR 0054 decides, with a first set of three how-tos (sweat, poach, al dente:
the techniques the demo recipes use). The vocabulary already knows seven techniques; fold in,
deglaze, blind-bake and blanch show nothing until their how-to exists (decision 3).

## Alternatives considered
See ADR 0054 ("Rejected alternatives"); nothing new came up while building. Numbered steps in
the article markup were added instead of writing steps as a bullet list, because order
matters in a how-to.

## Fit (developer.md 4b)
1. **Flow:** a quiet pill under the step text of the cooking mode, a bottom sheet on tap;
   help lists the how-tos as a second group in "Hintergründe". No new page, tab or setting.
2. **Concepts:** how-tos are knowledge articles of kind `technique` (same folder, parser,
   page, help list); tags are stored per recipe like the other ingest results.
3. **Design system:** existing bottom sheet and article body; one new pattern, the "How-to on
   a step" pill (`css/howto.css`), added to `docs/design/README.md`.
4. **Architecture:** pure ingest module (`techniques.py`, `techniques.json`) called from
   `upsert_recipe` and `upsert_variant`, so import, re-rating and the demo seed all tag; one
   nullable column on two tables (schema version 7); C# reads it into
   `RecipeDetail.Techniques`; pure `StepHowTos` places tags on screens. No runtime matching.

## Design
- `techniques.tag(steps)` -> `[{step, at, id}]`, one per technique and step, at most three per
  step, an `unless` word in the same sentence rules a match out.
- `StepTechnique.Parse` reads leniently (NULL, broken JSON, odd ids -> none).
- `StepHowTos.For` puts a tag on the screen (`StepSplitter` part) that holds its offset in the
  German text; translations and offsets past the text go to the step's first screen.
- `Article.Kind` (`knowledge` default, `technique`), technique how-tos need no source and stay
  under 120 words; the article page shows only "checked" for them.

## Test strategy
- Python `test_techniques.py` (hits, `unless`, sentence scope, word boundaries, limits,
  storing, migration of the variant table), contract test with the new fingerprint.
- C# `StepHowToTests` (placement, translation fallback, limits, sheets, lenient parse, kind and
  sources rule, numbered list markup, every how-to id known to the ingest), `TechniquesReadTests`
  (with and without the column), shipped article list.
- E2E `cook-howto.spec.ts` on the phone: start a timer, open "So geht's: Anschwitzen", read,
  "Fertig", the step and the timer are still there; help lists the group.

## Risks
- Wrong tags: precision-first vocabulary, `unless` words, tests per pattern.
- Offsets are code points in Python and UTF-16 units in C#: equal for German text; anything
  else falls back to the first screen of the step.
- Schema version race with #314 (also version 6): #314 merged first, so this PR is schema version 7.

## Acceptance criteria
- The demo pasta shows "So geht's: Anschwitzen" on step 3 and "Al dente" on step 1; the sheet
  opens and closes on the phone; help lists the three how-tos.
- `scripts/check.sh` green.

## Out of scope
- More how-to texts (fold in, deglaze, blind-bake, blanch), LLM tagging, voice commands,
  reading variant tags in the app (stored already; the cooking mode shows the recipe's steps).
