# Kids can help (wish 26b, stage 4)

- Status: built (automatic), 2026-12-08
- Origin: Marvin's wish 26b··· (`kids-help-steps`), [ADR 0045](../adr/0045-kids-as-people-with-an-age-group.md) point 5

## Problem and benefit
Households with children want to let them help while cooking, but a recipe does not say which
steps are safe for a child. The cooking mode now marks steps without knife, heat or raw meat
("Kinder können mithelfen") when a child is in today's party, so a parent sees at a glance
where a child can join in.

## Alternatives considered
- **LLM judges each step**: rejected in ADR 0045 (cost per recipe for a hint, an LLM "safe for
  kids" reads like a promise).
- **Matching words at runtime**: a knowledge lookup on the runtime path (ADR 0001).
- **A tag per screen part** (steps split into screens, `StepSplitter`): the tag is about the
  whole step; a part of a step with a knife elsewhere is not safe either, so one tag per step.

## Fit
- **Flow:** lives in the cooking mode, on the step itself, next to the how-to pills of 34b.
  No new page, setting or button; it appears only for parties with a person below `Adult`
  (the age group from stage 1).
- **Concepts:** reuses the age group of the person (stage 1), the party of "Today for" the
  cooking mode already resolves, and the per-step precomputed data pattern of
  `techniques_json` (34b). No new list or setting.
- **Design system:** a static fact on a step is not a tap target, so it is not a `.chip`. New
  documented pattern "Step tag" (`.step-tag`, `css/kids-help.css`), modelled on `.word-tag`,
  added to `docs/design/README.md` so step media (41) or other step facts reuse it.
- **Architecture:** ingest tags (`kids_steps.py` + `kids_steps.json`), stored per step in the new
  column `recipes.step_tags_json` (schema 9), read into `RecipeDetail.StepTags` in
  `DAOlicious.Data`, shown by `CookKidsHelp`. Rules stamp picks up the new files, so existing
  rows are re-tagged by the automatic re-rating after the deploy (ADR 0019).

## Design
- `ingest/daolicious_ingest/kids_steps.json`: `safe` actions, `never` words (knife, grater,
  raw meat), `heat` words (heat verbs, sources, hot appliances), `duration` patterns and
  `preheat` clauses (de, en, es), regexes on the lowercased step; German words also inside
  compounds.
- Per recipe (review round 4, decision on the PR): if any step names a `never`, `heat` or
  `duration` word, no step of the recipe is tagged; only recipes that need no knife, heat or
  hot appliance at all (salads, dressings, muesli, cold desserts) carry tags. The round-3
  hot-phase rule with its preheat exception was dropped: "Pfanne vorheizen" and "Wasser
  aufsetzen" showed that a word list cannot find where the heat starts.
- Allow list (round 5, coordinator decision): every sentence of a tagged step names a safe
  action; `raw` words (raw meat dishes, raw fish, eggs) and knife or heat words are also
  checked in the ingredient lines (`write_db` passes them to `kids_steps.tag`). Egg cracking
  left the safe list.
- `kids_steps.tag(steps)` -> `[["kids"], [], ...]`, written by `write_db.upsert_recipe`.
- Contract: `schemaVersion` 9, `recipes.step_tags_json TEXT` (nullable), migration via
  `_NULLABLE_COLUMNS`; C# `RecipeDbSchema.KnownVersion = 9`.
- `StepTags` (Data): `Parse`, `Has(step, tag)`, `Any(tag)`; a written variant drops them.
- Cooking mode: `<CookKidsHelp>` under the step text when `KidsCanHelp(screen)`; the first
  tagged screen adds "Was dein Kind übernimmt, entscheidest du …".
- Help: the kids answer gets one sentence about the mark.

## Tests
- Python: `test_kids_steps.py` (safe and ruled-out steps in three languages, parallel lists,
  every pattern compiles, upsert stores the column); contract and schema tests updated.
- C#: `StepTagsReadTests` (read, old file without the column, unreadable values, variants).
- E2E: `kids-help.fresh.spec.ts` (a cold own recipe, muesli: no tag for adults only; with a
  child its washing step carries the tag and the hint; the demo gratin, which uses the oven
  and a knife, has no tag at all).

## Risks
- A wrong tag on a dangerous step: mitigated by "safe action and nothing on the never list",
  German compound matching and the hint that the adult decides.
- Few tags (precision over recall): acceptable, a missed tag costs nothing.

## Acceptance criteria
- With only adults in "Today for", the cooking mode looks as before.
- With a child, tagged steps show "Kinder können mithelfen"; the first one also the hint.
- Old DB files without the column keep working (no tags).

## Out of scope
- Tags on written variants (15c), tags on the recipe page, an age-specific safety level.
