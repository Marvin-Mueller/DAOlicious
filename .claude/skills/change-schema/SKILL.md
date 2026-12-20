---
name: change-schema
description: Change the SQLite schema or the data contract between the Python ingest and the C# runtime in DAOlicious (new column, new field in flags_json, new scoring version). Use as soon as the ingest should store something new or the app should read something new.
---

# Changing the schema and data contract

The DB is the boundary between ingest (Python, writes) and runtime (C#, reads).
On Fly, the volume holds a **real DB with user data**: every change must still be
able to read existing files. Never recreate tables or delete data.

## Places involved (adjust all of them together)

0. **Contract:** `data/recipes-db-contract.json` (and the version table in
   `docs/data-contract.md`, ADR 0026). A new table or column raises `schemaVersion` there,
   `SCHEMA_VERSION` in `write_db.py` and `RecipeDbSchema.KnownVersion` in C#. The contract
   tests on both sides fail until all three agree, and `test_db_contract.py` fails when the
   tables change without a new version: add the new version's fingerprint to
   `tablesFingerprints` in the contract and to `RELEASED_FINGERPRINTS` in the test (the test
   message prints what to do); never edit a released fingerprint.

1. **Write:** `ingest/daolicious_ingest/write_db.py`
   - add the column to `CREATE TABLE IF NOT EXISTS` **and**
   - the migration below it: `ALTER TABLE ... ADD COLUMN` if it is missing from
     `PRAGMA table_info(recipes)`. Column nullable or with a `DEFAULT`.
   - Insert statement and `enriched_recipe` field.
2. **Compute:** `src/DAOlicious.Ingest.Cli/Dtos.cs` and `IngestProcessor.cs`, if
   the value comes from the C# scoring (JSON in snake_case).
3. **Read:** `src/DAOlicious.Data/SqliteRecipeQuery.cs` and `src/DAOlicious.Runtime/ReadModels.cs`.
   The app must also read a DB **without** the new column (see
   `FlagsVersionExpression`: check the column via `pragma_table_info`, otherwise `NULL`).
4. **Demo data:** `ingest/seed_demo.py` runs through the same pipeline; check it.

## Scoring version (`flags_version`)

If what is stored in `flags_json`, or how it is read, changes:
increase `flagsVersion` in the contract, `RecipeOutputDto.CurrentFlagsVersion` and
`RecipeDbSchema.FlagsVersion` (the reader's constant follows it).
Re-scoring happens **automatically** on the first start after the deploy (ADR 0019):
the fingerprint of the rules (`rules_stamp.py`) changes with every change to the scorer,
knowledge base or ingest, and `daolicious_ingest.rerate` re-scores the affected rows from
their stored lines. Do not ask the maintainer to tap "Re-rate all". Only when something relevant to
the rating changes outside the hashed files: increase `EPOCH`.
The runtime never re-scores on its own.

## Architecture boundary

New fields are **precomputed** in the ingest. At runtime only read and compare flags
with the profile settings (`VerdictRule`): no knowledge base lookups, no scoring,
no LLM.

## Tests

- Python: `ingest/tests/test_write_db.py`: new column, migration of an old
  table without the column.
- C#: `tests/DAOlicious.Data.Tests/SqliteRecipeQueryTests.cs`: reading with and
  **without** the column (old DB).
- `scripts/check.sh dotnet python`.

In the PR body, describe what happens to existing data on Fly (migration on the
next import, automatic re-scoring at startup per ADR 0019). `rerate.py` reads
the columns a re-scoring must keep (`_COLUMNS`, `_merge`): add any new column that
does not come from the scorer there.
