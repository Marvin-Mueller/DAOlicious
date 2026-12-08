# Plan: alert when the recipe DB is newer than the app

Status: done (PR #148) · Date: 2026-12-08 · Origin: automatic (idea for later from #135)

## Problem and benefit

Since #135 the ingest stamps its schema version into `recipes.db` (`PRAGMA user_version`)
and `/ops/status` reports `schema.db` and `schema.app`. Nobody looks at those numbers,
though. The dangerous case is `db > app`: a rolled-back image (operations.md, rollback)
reading a DB that a newer ingest wrote. The app keeps working through its column checks,
but may silently ignore new fields. The 6-hourly ops check should say so.

## Alternatives considered

- **Compare in the ops workflow** (`ops.yml` in DAOlicious-data): a second place that has
  to know the rule; the health report already flows there. Rejected.
- **Unhealthy instead of Degraded**: `/healthz` would answer 503, Fly would restart the
  machine in a loop and the deploy smoke test would fail, for a DB the app can still read.
  Rejected: Degraded keeps `/healthz` at 200 and still shows as "not healthy" in the ops check.

## Design

- `Web/Health/SchemaHealthCheck.cs`: health check "schema". Pure rule
  `Judge(int? db, int app)`: db unknown (missing/unreadable, covered by "database") or
  `db <= app` = Healthy; `db > app` = Degraded with a short English description.
- Registered next to "database" in `Program.cs` (one line).
- `/ops/status` already reports `health`/`healthDetail`; the ops check flags anything
  other than `Healthy`, so no workflow change.

## Architecture

Runtime-cheap (one `PRAGMA` on a health request), read-only, no network. Fits the existing
health checks; `docs/data-contract.md` gets one sentence.

## Test strategy

Unit tests for `Judge` and for the check against a temp SQLite file with a stamped
`user_version` (older, same, newer, missing).

## Risks

Low. Degraded never fails `/healthz` (ASP.NET maps Degraded to 200).

## Acceptance criteria

- DB stamped newer than `RecipeDbSchema.KnownVersion` -> `/ops/status` `health` = Degraded
  with a readable reason; otherwise unchanged.

## Out of scope

Refusing to start on a newer DB.
