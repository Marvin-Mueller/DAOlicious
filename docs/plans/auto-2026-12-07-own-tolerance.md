# Own tolerance per ingredient

- Status: implemented (automated)
- Date: 2026-12-07
- Origin: backlog entry `own-tolerance` in `docs/automation/ideas.md` (score 1.5), feature
  map row "Override your own tolerance per ingredient"

## Problem and benefit

The SIGHI list is a starting point, but with histamine intolerance an individual threshold
is the norm: one person eats tomatoes without trouble, another reacts to garlic, which the
list calls fine. Today the traffic light only follows the list and a few switches, so a
tolerated tomato makes every tomato dish red, and a known trigger stays green. People then
learn to ignore the traffic light, which is the opposite of what the app is for.

## Alternatives considered

- **Thresholds per mechanism** (e.g. "liberators are fine"): too abstract for users, and
  people know their triggers by ingredient, not by mechanism.
- **Ingest writes a flag for every line** (schema change, flags version 5, re-rating):
  the runtime already has every line with its canonical name and structural role in
  `ingredients_json`, so a line someone does not tolerate can be turned into a flag at
  runtime by a plain name comparison. No schema change, no backfill, old rows work.
- **Learn from "Tolerated it?" answers automatically**: separate backlog entry
  (`tolerated-suggest-own`), builds on this one; a suggestion, never silent.

## Design

- Domain (`IntoleranceSettings`): two optional lists, `Tolerated` and `NotTolerated`,
  words as typed. Lifting a load is strict (`TasteRule.MatchesWhole`: the whole canonical
  name or its singular; "Käse" does not lift "Hartkäse", "Tomate" not "getrocknete Tomate").
  Not tolerating is broad like dislikes (`TasteRule.Matches`), which errs on the safe side.
  `NotTolerated` wins. Only flags with a canonical line name are compared (older flags may
  carry a translated display name; they get the line name with the next re-rating).
- `VerdictRule.IsProblematic(flag, settings)`: not tolerated → always problematic;
  tolerated → only an avoided trait (diet, allergy) still counts, never histamine or lactose;
  otherwise as before. `ChooseSubstitution` skips "check the label" candidates for someone
  who does not tolerate the ingredient (same ingredient) and every substitute someone does
  not tolerate either ("Laktosefreie Sahne" for "Sahne"). `ConcernsFor(flag, audience)`
  drops the histamine/lactose concern of tolerating people and sets `Concerns.Personal`.
- Data (`RecipeEvaluation.WithOwnExperience`): for recipe lines nobody flagged at ingest
  but someone in the audience does not tolerate, a flag with the line's role and no load or
  substitute, one per line (a second, defining line makes it red). Defining → red,
  otherwise yellow ("leave it out or use sparingly"). Used by
  the list for an audience, the recipe page/API (`EvaluatedFor`) and the shopping list.
- Transparency: flags the list counts but someone's own tolerance lifts stay reasons
  (`RecipeDetail.ToleratedFlags`): the recipe page lists them ("to avoid on the list,
  tolerated from own experience") and a green panel says "fits from your own experience"
  instead of "according to the list".
- Web: settings form per person, section "Your own experience" with two text fields
  (comma separated, like dislikes); stored in `profiles.json` inside `settings`
  (missing in older files = none). "Why?" text: "not tolerated from own experience".
  Texts in de, en, es, gsw-zh, gsw-be.

## Architecture

Runtime stays a comparison of stored names with the profile, like tastes (ADR 0006) and
`VerdictRule`: no knowledge base, no scoring, no network. Domain logic stays pure in
`DAOlicious.Domain`; the line-to-flag step lives in `DAOlicious.Data` next to the other
evaluation helpers. No new dependency, no schema change, no ADR needed.

## Test strategy

- Domain: tolerated lifts histamine even when defining, not compounds, keeps diets;
  not tolerated beats the list and tolerated; groups; label-check candidate skipped;
  concerns; legacy flags without a line name.
- Data: unflagged lines by role, only for the reacting person, shopping list names the
  person; list query for an audience.
- Web: saving the form cleans and stores both lists; recipe page turns green / says why.

## Risks

- Name matching is as good as the canonical names from ingest; a typo in the profile
  simply does not match (visible: nothing changes). Same limits as tastes.
- The default list (no audience chosen, stored verdict) ignores personal lists, as it
  already ignores all personal settings; as soon as people are chosen they count.

- Like dislikes, each list keeps at most 20 entries of 40 characters; more are dropped
  without a notice (a visible notice would be a form-wide change).

## Acceptance criteria

- A person can enter both lists in the settings; they are saved and shown again.
- A tolerated ingredient no longer makes a recipe yellow/red for that person; diets and
  allergies still do.
- A not tolerated ingredient makes a recipe yellow (red when defining), with the reason
  on the recipe page and the person on the shopping list.

## Out of scope

- Suggestions from "Tolerated it?" answers (`tolerated-suggest-own`).
- Chips instead of the text field (comes with the settings restructuring in #30).
- Matching words typed in English or Spanish (`tastes-languages`).
