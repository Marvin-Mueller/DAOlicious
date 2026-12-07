# Parse the recipe list once (automatic)

Status: built · 2026-12-07 · origin: developer agent, backlog entry `recipe-list-cache`
(architecture review 2026-12-07).

## Problem and benefit

Every recipe list request (`SqliteRecipeQuery.Query`, both the default path and the
per-party path `QueryForAudience`) read all rows of `recipes` and deserialized every
`flags_json` and `ingredients_json` again. Fine at a few hundred recipes, slow at
thousands on the one small Fly machine (cost cap: exactly one machine). The list is the
most visited page, and "Today for" makes the per-party path the normal one.

## Alternatives considered

- **SQL-side filtering only** (status quo for the default path): still parses every
  `flags_json` for the summary; the per-party path cannot filter in SQL at all.
- **`PRAGMA data_version` as the change signal**: only meaningful within one connection
  that would have to stay open for the lifetime of the app, and it does not notice a file
  swapped by a rename (`deploy/restore-data.sh`). Rejected in favour of a file stamp.
- **Precomputing per-profile verdicts at ingest**: would put profile knowledge into ingest
  and break the runtime rule split (`VerdictRule` compares at runtime). Rejected.
- **Memoizing the per-party evaluation** as well: more state (keyed by a party's full
  settings incl. own tolerances) for a smaller gain; left as an idea for later.

## Design

- New partial `src/DAOlicious.Data/SqliteRecipeQuery.Rows.cs`: `ListRow` holds one recipe
  as the list needs it (parsed flags, parsed ingredients, the default-profile relevant
  flags, search and canonical names, tags, traits, times). `ListRows()` returns the
  cached rows while the file stamp is unchanged, otherwise reads them again outside any lock
  and swaps the snapshot in.
- File stamp: length and last write time of the database file and of its `-wal` file, via
  `stat` only. A missing and an empty WAL count the same. Review round 4: an earlier version
  also read the SQLite header counters by opening the files; on POSIX, closing that
  descriptor drops every lock the process holds on the file, SQLite's included, so the
  ingest process could reset the WAL under the app's connections and the recipe page kept
  showing the state before an edit (E2E "Edit recipe and re-score" in CI). The racy-clean
  rule below already covers two writes in one tick, so the counters were dropped.
- Racily clean (review round 1): file times move in coarse ticks, so rows read while the
  newest write time is less than 2 s old are served but not kept.
  Every commit writes one of them (rollback journal: the main file; WAL mode, see #92: the
  WAL), a restore replaces the main file. Two `stat` calls per request, no SQL.
- In-memory databases (some tests) have no file and are read on every request, as before.
- `Query` and `QueryForAudience` filter and rate on the cached rows. The default path keeps
  the stored-verdict order (rows are read `ORDER BY verdict, title`); the per-party path
  still runs `RecipeEvaluation.Evaluate` (i.e. `VerdictRule`) per request, so profile
  changes take effect immediately without touching the cache.
- `GetById` is unchanged (one row, cheap).

## Architecture

Stays in `DAOlicious.Data` (runtime read side). Runtime remains read-only, deterministic,
without network or scoring: the cache is a parsed copy of the same rows, invalidated by
the file. No new project, store or contract change, so `docs/architecture.md` is unchanged.

## Test strategy

`tests/DAOlicious.Data.Tests/RecipeListCacheTests.cs` against a temporary file DB:
rows reused while unchanged (same parsed array instance), a write by another connection
shows up, WAL-mode writes and deletes show up, a restored (renamed-over) file replaces the
rows, filters and per-party rating run on the cached rows. All existing
`SqliteRecipeQueryTests` (shared in-memory DB) stay green unchanged.

Measured locally with the demo seed copied to 3004 recipes, 20 requests each after warm-up:

| Path | Before | After |
|---|---|---|
| Default list | 176.8 ms | 1.9 ms |
| Per party ("Today for") | 117.2 ms | 45.4 ms |

## Risks

- A commit that leaves both length and write time of both files unchanged would be
  missed until the next write. Write times have sub-microsecond resolution on the Fly
  volume (ext4) and APFS, and every commit changes at least the write time.
- Memory: one parsed copy of the list rows (a few MB at thousands of recipes).

## Acceptance criteria

- List results identical to before for default and per-party requests (existing tests).
- A second request without a DB change does not read and parse the rows again.
- Imports, re-rating, edits, deletes and restores show up on the next request.

## Out of scope

- Memoizing per-party verdicts; caching translated titles (`Localize` still reads them).
- Measuring on production through `RequestTimings` (visible on `/ops/status` after deploy).
