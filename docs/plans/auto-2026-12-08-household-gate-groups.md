# Groups on the household gate (ADR 0027, stage 3, first store)

- Status: implemented (automated)
- Date: 2026-12-08
- Origin: backlog entry `household-gate-rest` (idea from #138, #146); ADR 0027 moves the
  remaining stores onto the household folder one per pull request. This PR moves
  `GroupStore` (`groups.json`).

## Problem and benefit

Saving a person on the person page changes two stores: the person (`profiles.json`, on the
household gate since #146) and the household membership (`groups.json`, own lock). A
parallel request could see the new person without the household switch applied, or two
saves could interleave their membership updates. With the groups on the same gate, the
endpoint holds the gate around both writes, as `PersonRemoval` does for deleting.

## Alternatives considered

- **All remaining stores in one PR**: larger diff across shopping, markets and recipe
  extras, conflicts with the parallel shopping PRs; ADR 0027 asks for one store per PR.
- **`HouseholdFolder.ListFile` + constructor taking the folder (like `MealPlanStore`)**:
  touches every test host that builds a `GroupStore` from a path (8 places). The optional
  `Lock? gate` parameter, the same as `ProfileStore`, `DiaryStore` and `AccountStore`, keeps
  them unchanged.

## Design

- `Profiles/GroupStore.cs`: `GroupStore(string filePath, Lock? gate = null)`; without a gate
  it locks on its own (tests).
- `Program.cs`: passes `household.Gate`.
- `Profiles/ProfileEndpoints.cs`: `/profile/speichern` holds the gate around saving the
  person and applying the household switch.

## Architecture

Fits ADR 0027 unchanged; no file format, path or contract change. Runtime path unchanged.

## Test strategy

`HouseholdFolderTests.Groups_WaitForTheHouseholdGate` (a group save waits while another
thread holds the gate; re-entrant inside it). The gate test helper is shared with the
meal-plan case and always releases the gate, so a failing assertion cannot hang the run.

## Risks

Low. Writes of the household are serialised a little more; reads come from the cache.

## Acceptance criteria

- `GroupStore` takes the household gate in production; saving a person is one step.

## Out of scope

The other stores (shopping list, trip, share, prices, markets, market notes, walking
orders, recipe extras): one later PR each, then dropping the per-store fallback locks.
