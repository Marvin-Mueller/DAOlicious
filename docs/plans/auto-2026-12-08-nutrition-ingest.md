# Plan: nutrition values at import (wish 12c)

Status: built · Date: 2026-12-08 · Origin: automatic (Marvin's wish 12c, `nutrition-ingest`)
· Builds on: [ADR 0031](../adr/0031-nutrition-as-its-own-axis.md),
[nutrition design](auto-2026-12-08-nutrition-design.md), [nutrition plan](nutrition.md)

## Problem and benefit

Stages 12d–12h (recipe page, scores, diary, export, Apple Health) all need nutrient values
per recipe line, decided once at ingest. This stage computes and stores them; nothing shows
in the app yet.

## Alternatives considered

- **Compute in Python**: the knowledge base, the flags and the substitute candidates live in
  C#; doing it there needs no second copy of the substitute choice (ADR 0031, point 7).
- **Store servings inside `nutrition_json`** (as the ADR's first draft): the `servings`
  column already holds them; two copies could disagree. ADR amended.
- **Fall back to the demo table in production**: would store invented-looking numbers for
  real recipes. Without a food table the column stays NULL instead.
- **Import BLS 4.0 now**: the cloud container cannot reach the publisher (no outbound
  access to blsdb.de or the DOI), and the private data repo holds no copy yet. The code
  reads the table in a documented shape, so the import is a data step, not a code change.

## Fit (developer.md 4b)

1. **Flow and navigation:** none; ingest only. The places where values will show were fixed
   by 12b (recipe ingredients row, list badge, diary heading, person group).
2. **Concepts:** reuses the knowledge base (`DAOlicious.Knowledge`), the substitute
   candidates of each flag (same order as `alternatives`), the `servings` column, the
   rules stamp re-rating (ADR 0019) and the private-data pattern of the SIGHI list
   (ADR 0016: demo excerpt in the repo, full table in the data repo).
3. **Design system:** n/a (no UI).
4. **Code architecture:** as ADR 0031: `Nutrients` (pure value type) in Domain,
   `NutritionKnowledge` (table + mapping) and `NutritionCalculator` (pure) in Knowledge,
   DTOs and wiring in Ingest.Cli, one column through the `change-schema` steps. The
   runtime does not read the column yet; 12d adds the reader where its first consumer is.

## Design

- `data/nutrition-demo.json`: food table `{source, foods:[{id, name, n:[8]}]}` per 100 g.
  **Demo values** (rounded typical values written for the demo), not BLS figures; embedded
  for tests, passed by path for the demo seed and E2E (`DAOLICIOUS_NUTRITION_TABLE`).
- `data/nutrition-cache.json` (gitignored like the SIGHI cache, private data repo): the BLS
  table in the same shape. One decision for the path, on the Python side that also owns the
  rules stamp: `score_bridge.nutrition_table_path()` (env `DAOLICIOUS_NUTRITION_TABLE`, else
  the cache when present, else none) passes `--nutrition-table`; the CLI never searches and
  fails on a given but missing path. The demo seed uses no table on its own (it runs in
  production on an empty volume); E2E sets the env to the demo excerpt.
- **Data step (done 2026-12-08):** BLS 4.0 converted into the data repo as
  `nutrition-cache.json` (all complete foods under their BLS code plus the ids of
  `nutrition-foods.json` as aliases; converter `scripts/bls_to_nutrition_cache.py` there);
  `.github/workflows/deploy.yml` copies it next to `sighi-cache.json`; the Dockerfile copies
  `data/nutrition-*.json`.
- `src/DAOlicious.Knowledge/data/nutrition-foods.json`: ingredient key (normalised, `word`
  or compound `suffix`, longest key wins) → food id, piece weights per unit, density,
  negligible marker. "laktosefrei…" is dropped from names: lactose-free dairy counts with
  the values of the normal product.
- Matching folds the parser's plurals ("nudeln", "kirschtomaten", "knoblauchzehen"); only heads
  whose compounds are the same food match as a compound suffix (kartoffel, tomate, zwiebel);
  counter-entries without a food ("suesskartoffel") beat a shorter head.
- Grams: g, kg; ml, cl, dl, l, EL (15 ml), TL (5 ml) through the density; the food's own
  units (Zehe, bare count). A pinch, pepper, water and salt without amount are negligible.
- `nutrition_json` v1: `{"v":1,"coverage":0.67,"lines":[{"i":0,"g":800,"n":[...8]},
  {"i":1,"g":200,"n":[...],"flag":0,"swaps":[[...],null]}],"skipped":[3],"negligible":[2]}`.
  Values are for the recipe's own servings; coverage = counted / not negligible lines.
- DB schema version 2 (contract, `SCHEMA_VERSION`, `RecipeDbSchema.KnownVersion`,
  fingerprint), migration `ALTER TABLE … ADD COLUMN nutrition_json TEXT`.

## Test strategy

Domain `NutrientsTests`; Knowledge `NutritionKnowledgeTests` (normalising, matching incl.
false friends such as "Buttermilch" and "Erdnussbutter", unit conversion, mapping ↔ table
consistency) and `NutritionCalculatorTests` (coverage, negligible, swaps per candidate,
flag-to-line order, determinism); Ingest.Cli `NutritionOutputTests` (JSON shape, swaps line
up with `alternatives`, verdict and flags unchanged, no output without a table); Python
`test_write_db` (stored, NULL, migration of an old table), `test_score_bridge` (env → arg),
`test_db_contract` (new fingerprint).

## Risks

- Mapping coverage is small (about 40 keys): most real recipes get "rough estimate" or
  nothing until the mapping grows with the BLS import. That is the intended failure mode.
- Piece weights are rounded and need sources with the BLS import.
- Compound heads stay a risk for new suffix keys; every new suffix key needs counter-cases
  in `NutritionKnowledgeTests`.

## Acceptance criteria

- Ingesting with a food table stores `nutrition_json` v1 for every recipe; without one the
  column is NULL; verdicts and flags are byte-identical with and without.
- Old DBs gain the column; the app reads schema version 2.
- Demo seed and E2E use the demo excerpt.

## Out of scope

Reading the column at runtime and any UI (12d), scores (12e), the BLS converter and the
table itself (data step, see "Ideas for later" in the PR), LLM mapping suggestions.
