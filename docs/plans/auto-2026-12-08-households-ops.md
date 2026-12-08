# Watch the households (wish 17f, stage 3)

- Status: part 1 built (capacity in `/ops/status`); part 2 (overview and pause in "Other
  households") follows after stage 2 (#369) has landed
- Date: 2026-12-08
- Origin: automatic (developer agent), Marvin's wish 17f·· (`households-ops`) in
  `docs/automation/ideas.md`; stage 3 of [the public-readiness plan](auto-2026-12-08-public-readiness.md)

## Problem and benefit
With 17c and 17f the app can carry further households on one Fly machine with a 1 GB volume
and no spend cap (ADR 0036 decision 10). Nobody sees when that machine gets tight until a
write fails. Marvin and the live check need one place that says how many households exist
against the sign-up limit and how full the volume is, early enough to decide (raise a limit,
clean up, or more volume, which only Marvin decides).

## Split
- **Part 1 (this PR):** `/ops/status` reports the households against the limit and the
  volume's use, with a `tight` flag from 80 %; `scripts/live-check.sh` prints a warning.
- **Part 2 (next):** household one sees per household created, accounts, recipes and folder
  size in "Other households" and can pause one (sign-in refused with a clear text). It lives
  in the same component as stage 2's delete (#369, in progress), so it is built on top of it
  instead of beside it.

## Alternatives considered
- **Alert by itself (issue or push) when tight:** rejected for now: the scheduled ops check
  and the live check already read `/ops/status`; a second alert path would duplicate them.
- **Per-household sizes on a page:** that is part 2 (operator UI); `/ops/status` is for
  machines and agents and lists ids and sizes only, never names or content.
- **Fail the live check when tight:** rejected: tight is a decision for Marvin, not a broken
  deploy; a failing check would make agents "fix" something they may not change.

## Fit
- No new page or setting: `/ops/status` is the existing status for the ops check and the
  agents (ADR 0038); the limits are the existing `SignUpLimits` (17f stage 1).
- Pure rule `CapacityCheck` next to the other operations code; `FolderSize` beside it.
- Nothing restructured.

## Design
- `Operations/CapacityCheck.cs`: `HouseholdPercent`, `DiskUsedPercent`, `HouseholdsTight`,
  `DiskTight`, `Tight` (80 %); `FolderSize.Of(dir)` (0 for missing or unreadable).
- `/ops/status`: `households { count, limit, accountsPerHousehold, largest[5] { id, createdAt,
  bytes } }` and `capacity { householdPercent, diskUsedPercent, tight }`.
- `scripts/live-check.sh`: one `WARN capacity tight …` line, exit code unchanged.

## Architecture
Runtime only reads the index file and folder sizes; no recipe DB, no network. The endpoint
stays behind the site password and the agent key (ADR 0038).

## Test strategy
`CapacityCheckTests` (thresholds, unknown volume, folder size), `OpsEndpointTests`
(a created household shows with id and size, never its name).

## Risks
Summing a large household folder costs some file system calls per status request; the ops
check runs every few minutes, five largest only are listed, and households are few.

## Acceptance criteria
- `/ops/status` names the number of further households, the limit and the volume use.
- From 80 % of either, `capacity.tight` is true and the live check prints a warning.
- No household name or content appears in the status.

## Out of scope
Part 2 (overview and pause in the app); more machines or volume (Marvin only).
