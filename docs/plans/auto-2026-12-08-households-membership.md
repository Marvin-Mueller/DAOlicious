# Plan: recipes join a household by membership (wish 17b, part 2)

- Status: built
- Date: 2026-12-08
- Origin: automatic (developer agent), wish 17b part 2 `households-membership`, ADR 0036
  decision 5, [part 1](auto-2026-12-08-households-folders.md)

## Problem and benefit
Part 1 made every household store resolve per household, but all households would still
read every recipe of the shared `recipes.db`. Before a second household can exist (17c),
each one must see only the recipes it imported, without ingesting the same portal recipe
twice. Nothing changes for household one today; the gain is the boundary 17c to 17f need.

## Alternatives considered
- **Database per household:** rejected in ADR 0036 (double ingest, re-rating per DB).
- **`owner` column on `recipes`:** rejected in ADR 0036 (two households, one URL).
- **Membership required for every row (no "no membership = home" rule):** a single missed
  backfill or an older ingest image would hide recipes from household one. The rule costs
  nothing and keeps the one household that exists safe.
- **Filter in SQL inside the cached list read:** the list cache is per file stamp; filtering
  the cached rows with a set read per query keeps one cache per household reader and needs
  no change to the row reader.

## Fit
1. **Flow and navigation:** nothing visible; no page, tab or setting.
2. **Concepts:** no new concept: ADR 0036 decision 5 names the table; `SharedRecipes` (part 1,
   ADR 0038) gains a view per household instead of a second registry.
3. **Design system:** n/a.
4. **Code architecture:** reading stays in `DAOlicious.Data` (`RecipeHouseholds`, query and
   commands), writing in the Python ingest (`write_db.py`), the contract is versioned
   (schema 6, ADR 0026). ADR 0036 gets a dated amendment.

## Design
- `write_db.py`: table `recipe_households`, created with a `home` row for every existing
  recipe; `add_membership` (idempotent, first date kept); `SCHEMA_VERSION = 6`.
- `importer.import_url`/`import_many`, `import_draft.import_draft`: `household` (default
  `home`, None for "refresh all"); CLIs `import_recipes` and `import_draft` take
  `--household`.
- `trash.py`: a recipe counts as deleted only when every household that has it marked it.
- `RecipeHouseholds` (Data): visibility for a household, `Home = "home"`.
- `SqliteRecipeQuery(cs, household)`: list (both paths), `GetById`, `Variants` filtered.
- `SqliteRecipeCommands(cs, household)`: purge removes the membership, the row only when
  nobody has it; the image stays while the row stays.
- Web: `SharedRecipes.For(id)`; `CurrentRecipes` picks the request's household's view.

## Architecture
Runtime cost: one small `SELECT` over the membership table per list query or detail read,
no network, no scoring. The domain is untouched.

## Test strategy
- Python `test_households.py`: migration backfill, idempotent membership, import with and
  without household, trash across households, DB without the table; contract tests for
  schema 6.
- C# `RecipeHouseholdsTests`: list per household (default and per-person path), detail and
  variants across households, file without the table, purge of shared, last and
  membership-less rows.

## Risks
- Production DB: the table and the `home` rows are added on the next ingest run (import or
  automatic re-rating at start-up, ADR 0019); until then the reader treats every row as
  household one's. Additive only, nothing deleted.
- Rollback to an older image: it ignores the extra table.

## Acceptance criteria
- Household one sees exactly the recipes it saw before.
- Another household id sees only rows with its membership; detail pages of others' recipes
  are not found.
- Purging a shared recipe keeps it for the other household.

## Out of scope
- Import jobs started by the web app passing the request's household (17c precondition).
- Ingredient name suggestions per household (names, not recipes).
- Backup, export and photos per household (part 3, `households-backup`).
