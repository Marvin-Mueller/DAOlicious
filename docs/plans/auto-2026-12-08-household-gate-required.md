# Plan: household lock only

Status: in review · Date: 2026-12-08 · Origin: automatic (backlog entry `household-gate-required`)

## Problem and benefit

ADR 0027 stage 3 moved every household store onto the one re-entrant `HouseholdFolder.Gate`.
The stores still take `Lock? gate = null` and fall back to a lock of their own. If a future
change registers a store without the gate, a step that changes several stores (restore,
person delete, household moves) can interleave with a single write again, and nothing
notices. The backlog entry proposed making the parameter required.

## Alternatives considered

- **Make the gate parameter required and drop the `gate ?? new()` fallbacks** (the entry as
  written): rejected for now. It changes about 160 constructor calls, almost all in tests,
  and 12 developer runs are building in parallel; every open PR that adds a test with
  `new XStore(path)` would stop compiling once master is merged in. The production wiring
  already passes the gate everywhere, so the risk is only a future regression.
- **Stores take `HouseholdFolder` instead of path and lock** (like `MealPlanStore`): the
  cleanest end state, same churn problem; a candidate once the pipeline is calmer.
- **Guard test on the app's wiring** (chosen): resolve every household store from the real
  `Program` DI and assert that each `Lock` field is the household's gate. Zero churn, fails
  CI for exactly the regression the entry worried about.

## Design

`tests/DAOlicious.Web.Tests/HouseholdGateTests.cs`: a `WebApplicationFactory<Program>` with
temp paths, one theory row per household store (profiles, groups, accounts, shopping list,
diary, week plan, markets, market notes, prices, walking orders, share link, recipe extras),
reflection over `Lock` fields, plus a guard test that the reflection finds a store's own
lock. Verified by removing the gate from one registration: the test names the store.

## Architecture

No production code changes. Fits ADR 0027 (one gate per household).

## Risks

- Reflection on private fields: a store that renames its field still passes as long as the
  field is a `Lock`; a store with no `Lock` field fails (`NotEmpty`), which is intended.
- A new household store must be added to the theory data; noted in the test's summary.

## Acceptance criteria

- The test fails when any household store is registered without `household.Gate`.
- All suites green.

## Out of scope

Removing the optional parameter; test factories that replace stores without a gate
(e.g. `DiaryEndpointTests`) keep their own locks, as before.
