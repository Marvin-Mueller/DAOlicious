# 0026. Versioned contract for recipes.db

- Status: accepted
- Date: 2026-12-07

## Context

`recipes.db` is the boundary between the Python ingest (writes) and the C# runtime (reads,
[ADR 0001](0001-ingest-and-runtime.md)). Until now the contract lived in three places that
had to be kept in step by hand: `CREATE TABLE` plus migrations in `write_db.py`, the hand-written
schemas of the C# tests, and the two `CurrentFlagsVersion` constants (scorer and reader). Nothing
told which schema a given file had, so after a rollback of the app image (deploy.yml redeploys the
previous image on a failed smoke test) nobody could see whether the DB on the volume was newer than
the code reading it.

## Decision

- One machine-readable contract: `data/recipes-db-contract.json` with `schemaVersion`,
  `flagsVersion` and every table with its columns and types, described in
  [`docs/data-contract.md`](../data-contract.md).
- The ingest stamps `SCHEMA_VERSION` into `PRAGMA user_version` at the end of `create_schema`,
  after all migrations, and never lowers it. `0` means a file from before the stamp.
- Both sides test against the same file: `ingest/tests/test_db_contract.py` (fresh and
  migrated tables equal the contract, stamp written), `RecipeDbContractTests` (the reader
  reads a DB built only from the contract; `RecipeDbSchema.KnownVersion` and `FlagsVersion`
  equal the contract) and `FlagsVersionContractTests` (scorer writes the contract's flags
  version).
- The runtime only **reports** the version (`/ops/status` → `schema.db` and `schema.app`).
  It keeps reading older files through its column checks and does not refuse newer ones:
  columns are only ever added, so a newer file stays readable for an older reader.

## Consequences

- Adding a column means changing the contract file, `SCHEMA_VERSION`,
  `RecipeDbSchema.KnownVersion` and both test suites in one PR (skill `change-schema`); a PR
  that changes only one side fails CI.
- Version 1 is the schema as of this decision; existing files get the stamp with the next
  ingest run (every deploy re-rates on startup, ADR 0019).
- The ops check can flag `schema.db > schema.app` (a rolled-back image reading a newer DB)
  later; for now it is only visible in the status JSON.

## Rejected alternatives

- **Refuse a newer schema at runtime**: a rolled-back image would take the whole app down
  for a file it can still read, because columns are only added.
- **Version table instead of `user_version`**: an extra table both sides must create and
  read; the pragma is built into SQLite and survives `VACUUM INTO` backups.
- **Generate the C# read models from the contract**: much more machinery for twenty columns.
