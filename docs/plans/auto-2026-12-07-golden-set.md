# Golden set of verdicts

- Status: implemented (automated)
- Date: 2026-12-07
- Origin: `golden-set` in `docs/automation/ideas.md` (score 1.5)

## Problem and benefit

The traffic light is the core of the app, and it comes out of a long path: ingest rates
each line with the knowledge base, writes flags into `flags_json`, the runtime reads them
back and `VerdictRule` decides per person. Unit tests cover each piece, but nothing pins
down the result for whole recipes. A change to the knowledge base, the substitutions, the
flags contract or the rule can turn a red recipe yellow for someone without any test
noticing. A golden set "recipe → expected traffic light per audience" makes every such
change visible as a diff that someone has to look at.

## Alternatives considered

- **Golden set against the full SIGHI list**: the list lives only in the private data repo
  (ADR 0016); public CI and forks would see different values. The set uses the demo excerpt
  only, so it is the same everywhere.
- **Golden set through a real SQLite DB**: would need the full schema from `write_db.py` in
  the test; the read path (`SqliteRecipeQuery`) has its own tests. The set goes through the
  JSON round trip into the runtime read models instead, which catches contract breaks.
- **UI tests of the Razor pages in phone size** (second half of the backlog entry): the
  E2E suite (`e2e/`) and the `check-ui` skill already cover pages at phone width; adding a
  second UI harness is not worth it. Out of scope here.
- **Per-recipe asserts in C#**: harder to review than one data file, and every new case
  would be code.

## Design

- `tests/DAOlicious.Ingest.Cli.Tests/Golden/verdicts-golden.json`: own example recipes
  (shakshuka, pasta with cream sauce, potato gratin, chicken with rice, crème fraîche dip,
  rice pudding, oven vegetables) with ingredient lines as the Python parser hands them over
  (canonical name, role, context).
- Expected value per audience: verdict plus the reasons in recipe order, e.g.
  `Yellow: Sahne (Rahm) → Laktosefreie Sahne, Butter (omit)`. So the "why?" is pinned too
  (transparency rule in `CLAUDE.md`).
- Audiences: default, histamine only (fresh / not fresh / only "avoid"), lactose,
  lactose strict, vegetarian, vegan, gluten, and the group default + vegan (strictest).
- `VerdictGoldenTests`:
  - runs `IngestProcessor` with `KnowledgeBase.Create` over the demo excerpt and the
    shipped lactose, trait and substitution data, serializes the flags with the CLI's
    options, reads them back as `FlaggedIngredientDto` and evaluates with
    `RecipeEvaluation.Evaluate`;
  - lists all differences at once; `DAO_UPDATE_GOLDEN=1 dotnet test` rewrites the file
    (same switch as the trait golden set), then the diff is reviewed in the PR;
  - checks that the stored default verdict equals the runtime verdict for default settings;
  - checks that the set contains green, yellow and red.

## Architecture

Test-only. No production code changes; ingest and runtime stay as they are.

## Test strategy

The test is the feature. Expected values were reviewed by hand (see PR body).

## Risks

- The set reflects today's knowledge base. A deliberate change to substitutions or traits
  will change expected values: that is the point, the reviewer sees each one.
- Histamine only from the demo excerpt (tomato, crème fraîche); everything outside it counts
  as tolerated here, so the recipes avoid wine, aged cheese and fish.

## Acceptance criteria

- `dotnet test` fails with a readable list when any verdict or reason changes.
- Same result in public CI and in sessions with the full SIGHI list.

## Out of scope

- UI tests of Razor pages in phone size (see alternatives).
- Freshness cases: the demo excerpt has no freshness-dependent "uncertain" ingredient;
  `VerdictRuleTests` cover that rule.
