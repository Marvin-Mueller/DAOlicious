# Data contract with a schema version

- Status: implemented (automated)
- Date: 2026-12-07
- Origin: backlog entry `data-contract` in `docs/automation/ideas.md`
  ("Schema version via `PRAGMA user_version`, contract in `docs/`, shared contract test")

## Problem and benefit

`recipes.db` is the only interface between the Python ingest and the C# app. Its shape is
spread over `write_db.py`, the C# readers, hand-written schemas in C# tests and two
`CurrentFlagsVersion` constants that nothing ties together. A column added on one side only
is noticed in production at the earliest. And no file says which schema it has, so after a
rollback of the app image nobody can tell whether the DB is newer than the code.

Benefit: a change to the contract that is made on one side only fails CI; operations can see
the schema version of the live DB; the way to a second reader (native app, ADR 0004/0018)
has a documented contract.

## Alternatives considered

- **Refuse unknown versions at runtime**: would turn a harmless newer file (columns are only
  added) into an outage after a rollback. Rejected.
- **Own version table**: needs creating and reading on both sides; `user_version` is built in.
- **Generate C# models from the contract**: too much machinery for twenty columns.
- **Contract only as prose in docs/**: cannot be tested; the JSON file is the source, the
  doc explains it.

## Design

- `data/recipes-db-contract.json`: `schemaVersion` 1, `flagsVersion` 4, tables `recipes`,
  `recipe_translations`, `ingest_meta` with columns and types in creation order.
- Ingest: `write_db.SCHEMA_VERSION = 1`; `create_schema` stamps `PRAGMA user_version` after
  all migrations, never lowering a higher stamp.
- Data: `RecipeDbSchema` (`KnownVersion`, `FlagsVersion`, `ReadVersion(path)` read-only,
  null for a missing or unreadable file). `SqliteRecipeQuery` takes its flags version from it.
- Web: `/ops/status` gains `schema: { db, app }`.
- Docs: `docs/data-contract.md`, ADR 0026, architecture "Data contract", skill
  `change-schema` step 0.

## Architecture

Fits ADR 0001/0002: the ingest still owns the schema, the runtime only reads (one extra
read-only pragma, no network, no scoring). `RecipeDbSchema` lives in `DAOlicious.Data`, the
only project allowed to touch SQLite; the Web project gets an `int?`. The contract change
has its own ADR (0026) as `docs/adr/README.md` asks.

## Test strategy

- Python `test_db_contract.py`: version constant = contract; fresh tables equal the contract
  (names, types, order); no table outside the contract; stamp written; the oldest schema
  (iteration 1) is migrated to the contract columns and stamped, data kept; a higher stamp
  is not lowered.
- C# `RecipeDbContractTests`: constants = contract; the reader lists and opens a recipe from
  a DB built only from the contract (not legacy); `ReadVersion` 0 for an unstamped file,
  null for a missing or broken file. `FlagsVersionContractTests`: scorer flags version =
  contract = reader. `OpsEndpointTests`: status shows both versions.

## Risks

- The stamp is written by the next ingest run on prod (the deploy re-rates on startup,
  ADR 0019); until then `/ops/status` shows `db: 0`. Harmless.
- Parallel PRs that add a column must now also touch the contract file; CI tells them.

## Acceptance criteria

- A fresh or migrated DB has `user_version` 1 and exactly the contract columns.
- Changing a column or version on one side only makes a contract test fail.
- `/ops/status` shows `schema.db` and `schema.app`.

## Out of scope

- Ops check alert for `schema.db > schema.app` (ops.yml lives in DAOlicious-data).
- Contract for the household JSON files (backlog `household-store`).
- Moving the hand-written schemas of older C# tests onto the contract.
