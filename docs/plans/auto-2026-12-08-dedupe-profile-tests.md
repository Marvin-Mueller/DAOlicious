# Plan: shared profile store fixture in tests

Status: implemented in this PR · Date: 2026-12-08 · Origin: automatic (backlog
`dedupe-profile-tests`, idea from #131)

## Problem and benefit

`AudienceEndpointsTests` and `ProfileEndpointsTests` each built the same host by hand: a
temp folder, `profiles.json` with a lactose-only person, shakshuka in a fake recipe DB,
`ProfileTestFactory`, a non-redirecting client, and the same `Dispose`. The duplication
gate counted these clones (17 + 13 lines). A third test class around people would copy
them again.

## Design

- `tests/DAOlicious.Web.Tests/ProfileHostTestBase.cs`: abstract base with `Dir`, `Query`,
  `People`, `LactoseOnly`, `Factory`, `Client`, `ShakshukaIds` and the dispose pattern.
- Both endpoint test classes derive from it; their test bodies only change the field names
  (`_store`/`_people` → `People`, `_client` → `Client`, …). `AudienceEndpointsTests` keeps
  its own `GroupStore` on `Dir`.
- `Query`/`Factory` are `private protected` (their types are internal to the test project).

## Alternatives considered

- **xUnit class fixture**: shares one host across tests of a class; these tests write
  profiles and groups, so each test needs a fresh folder. Rejected.
- **Builder method returning a tuple**: still repeats fields and `Dispose` per class.

## Tests

Pure test refactoring: the 38 tests of both classes pass unchanged; `scripts/check.sh`
green. Duplication report: lines naming these files dropped from 23 to 11.

## Out of scope

The other clones inside `AudienceTests.cs` (repeated arrange blocks of single tests).
