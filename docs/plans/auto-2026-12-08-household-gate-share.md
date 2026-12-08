# Shared shopping link on the household gate (ADR 0027, stage 3)

- Status: implemented (automated)
- Date: 2026-12-08
- Origin: quick idea run (backlog empty): next store of `household-gate-rest`
  (idea from #138, #146; groups moved in #163, market notes in #167, walking orders in #169). One store per PR as ADR 0027 asks.

## Problem and benefit

`ShoppingShareStore` (`shopping-share.json`, the Bring! link) still has its own lock. Moving it onto the household
gate brings ADR 0027 one store closer to "every household store behind one gate", the
precondition for dropping the per-store locks and for a second household folder.

## Alternatives considered

- **Several stores at once**: bigger diff over shopping files that parallel PRs touch.
- **Constructor taking `HouseholdFolder`**: changes the test call sites in tests for no gain;
  the optional `Lock? gate` matches `ProfileStore`, `GroupStore`, `MarketNoteStore`, `MarketWalkOrderStore`.

## Design

`ShoppingShareStore(string filePath, TimeProvider clock, Lock? gate = null)`; `Program.cs` passes `household.Gate`.

## Architecture

Fits ADR 0027; no format, path or contract change; runtime path unchanged.

## Test strategy

`HouseholdFolderTests.ShareLink_WaitsForTheHouseholdGate` (shared gate helper).

## Risks

Low.

## Acceptance criteria

- In production the the shared link takes the household gate.

## Out of scope

Shopping list, trip, markets, recipe extras (prices moved in #170) (one PR each).
