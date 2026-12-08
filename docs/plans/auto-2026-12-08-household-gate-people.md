# Plan: people, diary and accounts on the household gate

Status: in review · Date: 2026-12-08 · Origin: automatic (stage 2 of `household-store`,
idea from #138) · Decision: [ADR 0027](../adr/0027-household-data-folder.md)

## Problem and benefit

Deleting a person changes three stores (profiles, food diary, accounts), each under its
own lock, and the person was deleted first. A parallel request could see a deleted person
whose diary (health data) still exists, and a crash in between left the diary of a person
who no longer exists. With one gate the whole step is one unit for everyone else, and the
order (diary and accounts first, person last) keeps a crash harmless.

## Alternatives considered

- Move the three stores to a `HouseholdFolder` constructor like the week plan: about 80
  test call sites build these stores from a path. An optional `gate` parameter gives the
  same shared lock with no churn; the file paths stay configured as today
  (`Daolicious:ProfilesPath`).
- Keep the logic in the endpoint: the step is now testable on its own (`PersonRemoval`).

## Design

- `ProfileStore`, `DiaryStore`, `AccountStore` take an optional `Lock? gate` (the
  household's gate, ADR 0027); without one they lock on their own as before.
- `Program.cs` / `AddAccounts` pass `household.Gate`.
- `ProfileStore.CanDelete(id)`: exists and is not the last person.
- `Profiles/PersonRemoval.Delete`: under the gate, check `CanDelete`, remove the diary,
  unlink accounts, then delete the person. `/profile/loeschen` calls it.

## Architecture

All in `DAOlicious.Web`; no new project, dependency, file or format; runtime path
unchanged. The account store's cross-process file lock stays inside the gate.

## Test strategy

`PersonRemovalTests`: diary and account link go with the person; an unknown id and the
last person change nothing; a delete waits while another thread holds the gate.
Existing profile, account and diary tests (incl. endpoint tests) stay green.

## Risks

One lock for three stores: they only do small file I/O under it. The gate is re-entrant,
so stores calling each other on one thread cannot deadlock.

## Acceptance criteria

Person delete behaves as before for users and is one step under the household gate.

## Out of scope

The remaining stores (stage 3), schema version, more than one household.
