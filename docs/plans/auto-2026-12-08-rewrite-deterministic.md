# Adapted recipe, deterministic (wish 15b)

- Status: built
- Date: 2026-12-08
- Origin: automatic (developer agent), wish 15b in `docs/automation/ideas.md`
- Builds on: [ADR 0034](../adr/0034-recipe-variants.md), [design](auto-2026-12-08-rewrite-design.md)

## Problem and benefit

A Yellow recipe shows the original text with "→ substitute" per line. The cook translates the
rest in their head: the amount of the substitute and the steps that still name the original.
The adapted view does that once, visibly, from data the app already has.

## Alternatives considered

- **Swap the noun inside the step sentence** (as in the mock-up: "die Sahne" → "die
  laktosefreie Sahne"): breaks German grammar whenever gender or case differ ("den Rahm" →
  "den laktosefreie Sahne", "mit Sahne" → "mit laktosefreie Sahne"). ADR 0034 says a wrong
  replacement is worse than none. Chosen instead: the original stays and the substitute follows
  it, marked ("Sahne → Laktosefreie Sahne"). Grammar-safe in every language and still names
  every change. The ingredient line, which is a list item and not a sentence, does take the
  substitute in the original's place ("50 ml Laktosefreie Sahne · statt Sahne").
- **`flags_version` bump** (ADR 0034 mentions it): not needed. `ratio` is optional and
  additive; a row without it reads as 1:1, which is what it meant before. A bump would mark
  every row as legacy until re-rated and conflicts with parallel PRs that bump it. The rules
  stamp (knowledge base changed) re-rates stored rows on the next start anyway (ADR 0019).

## Fit

- **Flow:** the switch sits right below "Heute für" on the recipe page, as designed in 15a.
  No new page, tab or setting. It shows only when the substitutes change something and the
  recipe is not Red.
- **Concepts:** reuses the substitute the evaluation already picked for the party
  (`RecipeEvaluation`), the portion scaling (`Portions.ScaleLine`), the segmented control as
  links (`GuideDeviceNav` pattern) and the `?original=1`-style query (no cookie), so print shows
  what the screen shows.
- **Design system:** new `mark.adapted` and `.adapted__was` (accent-soft mark, small secondary
  "statt …"), in their own `css/adapted.css`, as drawn in the 15a mock-ups.
- **Architecture:** `AdaptedRecipe.For` in `DAOlicious.Data` is pure over the evaluated
  `RecipeDetail` (no I/O, no knowledge base). The ratio comes from the knowledge base at ingest
  and is stored in `flags_json`. Runtime stays read-only (ADR 0001).

## Design

- Knowledge base: optional `"ratio"` on substitutions (`substitutions.json`) and trait
  alternatives (`traits.json`); fail-fast outside (0, 10]; 1 is stored as none. First use:
  starch for binding instead of flour, half the amount (the note already said so).
- Ingest: `Substitution.Ratio` → `SubstitutionOutputDto.ratio` (left out when null).
- Read: `SubstitutionDto.Ratio`.
- Runtime: `AdaptedRecipe` with lines (index, segments, original name) and steps (segments);
  whole words only, case-insensitive, the longer name wins; names are the flag's canonical and
  shown name; substitute without its bracket note ("Pflanzenöl (z. B. Rapsöl)" → "Pflanzenöl").
- UI: `RecipeAdaptSwitch` (switch and summary "Für Standard: 1 Zutat ersetzt, 1 Schritt
  angepasst."), `AdaptedText` (segments), `RecipeIngredients` and `RecipeSteps` take the view.
  Help question, changelog spot on `recipe-adapt`.

## Test strategy

Unit: `AdaptedRecipeTests` (whole words, compound words untouched, longer name first, ratio and
portions, fallback line, Red/label check/no swap → none, ratio read from flags and missing =
1:1), `SubstitutionRatioTests` (parse, fail-fast, starch 0.5), ingest output test. E2E:
`adapted-recipe.spec.ts` taps the switch both ways on the phone and desktop profiles.

## Risks

- A step may name the original in a form the whole-word match misses (plural, compound):
  then that step simply stays as written; nothing is replaced wrongly.
- A recipe line that names the original differently ("1 Becher Rahm" for canonical "sahne")
  falls back to amount + unit + substitute; extra words of that line are not shown in the
  adapted view (the original is one tap away).

## Acceptance criteria

- Yellow recipe with a substitute: switch visible, adapted view by default, line and step
  marked, summary counts from the change list; "Original" shows the unchanged text.
- Green and Red recipes: no switch.
- Existing DBs keep working; rows without `ratio` are 1:1.

## Out of scope

Cooking mode, share text and shopping list following the switch (15d); written variants and
cooking times (15c); our version (43).
