# Shared test setup for verdict endpoints

Status: in progress · Date: 2026-12-07 · Origin: automatic (backlog `dedupe-verdict-tests`, duplication sweep 2026-12-07)

## Problem and benefit

`VerdictEndpointsTests.cs` repeats the same arrange block (profile file, recipe row, client
call) many times. A new verdict rule means touching every copy, and the copies drift.

## Design

Extract one small builder/helper inside the test project and use it in the cloned tests.
Test-only; no production code changes.

## Test strategy

All tests still pass with identical assertions; `scripts/duplication.sh report` shows fewer
clones in the file.

## Out of scope

Production code; other test files beyond the clones named in the backlog row.
