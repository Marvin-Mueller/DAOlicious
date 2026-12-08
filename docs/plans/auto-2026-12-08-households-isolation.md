# Household isolation checks (wish 17d)

- Status: built (automatic development), PR "Households: isolation checks (wish 17d)"
- Date: 2026-12-08
- Origin: Marvin's wishes, row 17d in `docs/automation/ideas.md`; ADR 0036 point 8

## Problem and benefit

Several households share one app, one machine and one recipe DB (ADR 0036). Before a second
real household is invited (17c) and before the app opens to others (17f), it has to be
proven, not hoped, that no request of one household reads or writes another's data. Today
production already runs two households: household one and the agent's demo household
(ADR 0038), so the checks have a real second household to work with.

## Alternatives considered

- **Architecture test only** (no type outside `Household/` builds a store): ADR 0036 asks
  for it, but `tests/DAOlicious.Architecture.Tests/` is a protected path for agents. It stays
  for a manual thread (listed under "Needs Marvin" in the PR). It also proves less than the
  checks here: a store built in the right place can still point at the wrong file.
- **E2E with two signed-in households**: needs the invitation flow of 17c (#325, open) to
  create the second household and an account in it. Deferred to 17c/17f; the checks here
  run against the same registry and stores that E2E would reach.

## Fit

No UI, no new concept: tests only, on the existing `HouseholdRegistry`, `HouseholdStores`
and `HouseholdSetup.PerRequest`. They are generic over `HouseholdStores` (reflection), so a
store added later is checked without touching the tests. Nothing was restructured.

## Design

`tests/DAOlicious.Web.Tests/HouseholdIsolationTests.cs`:
1. **Own folder:** for two households, every store property of `HouseholdStores` is its own
   instance, and every file or folder path it holds (also one level down in its helpers,
   e.g. the JSON file wrapper) lies inside that household's folder. A store without any
   path found fails too, so the check can never pass empty.
2. **Own stores per request:** for a request pinned to household one and to the demo
   household, resolving each store type from the request's services returns exactly that
   household's instance (catches a store registered as an app-wide singleton or missing
   from `PerRequest`).
3. **Pages:** household one holds a marker in people, groups, shopping list, pantry and
   week plan; with the agent key (demo household) none of `/`, `/profile`, `/woche`,
   `/einkauf`, `/einkauf/beleg`, `/tagebuch`, `/hilfe` shows it.
4. **Writes:** the demo household changes its list, pantry and groups and its list page
   shows the change, while every JSON file of household one stays byte for byte the same.

The shared recipe DB (memberships) is already covered by `RecipeHouseholdsTests` (#314).

## Architecture

Tests only; runtime and ingest untouched. ADR 0036 gets a dated amendment on what point 8
covers now and what is left.

## Test strategy

The four tests above, `scripts/check.sh dotnet`.

## Acceptance criteria

- The tests pass on `master`'s wiring and fail when a store is shared between households,
  points outside its folder or is served from another household.

## Out of scope

Architecture test (protected path), two-household E2E (after 17c), the open points of the
ADR 0036 amendments (ingredient name suggestions across households, import jobs per
household, draft store per household).
