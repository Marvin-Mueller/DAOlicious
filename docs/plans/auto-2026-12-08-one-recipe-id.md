# One recipe ID function in C#

- Status: in progress
- Date: 2026-12-08
- Origin: automatic (developer agent), "Ideas for later" of #151

## Problem and benefit

`RecipeImportHelper.RecipeIdFromAddress` mirrors an old, unanchored rule
(`re.search(r"/rezepte/(\d+)/", url)`) and is no longer called anywhere in `src/`:
`ImportJob` and the Verdict API already use `WebRecipeId.RecipeIdFor`, which mirrors the
ingest's current `recipe_id_for_url` (anchored Chefkoch rule, `web-` IDs for every other
page). The dead helper and its 20 tests suggest a second, diverging ID rule that a later
change could pick up by mistake (e.g. it would turn `https://evil.example/rezepte/1/` into
`chefkoch-1`). Removing it leaves one ID function, pinned by the shared fixture.

## Alternatives considered

- Keep it and make it delegate to `WebRecipeId.RecipeIdFor`: keeps a second name for
  the same thing, and its "null for non-Chefkoch" contract no longer holds.
- Leave it: dead code with a misleading contract; rejected.

## Design

- Delete `RecipeIdFromAddress` and its regex from `RecipeImportHelper.cs`.
- Delete `tests/DAOlicious.Web.Tests/RecipeIdFromAddressTests.cs`; carry the cases that
  still matter over to `WebRecipeIdTests`: Chefkoch recipe links (incl. query/fragment
  after the ID) give `chefkoch-<digits>`; links that only *contain* `/rezepte/<digits>/`
  on another host, Chefkoch pages without a numeric recipe segment and non-ASCII digits
  never give a `chefkoch-` ID.

## Architecture

Web project only, pure helpers; no runtime, data or contract change.

## Test strategy

`scripts/check.sh dotnet` (new theory cases in `WebRecipeIdTests`), duplication gate.

## Risks

None for users: the helper has no callers. The historical plan
`docs/plans/chefkoch-extension.md` keeps its old wording as a record.

## Acceptance criteria

- No `RecipeIdFromAddress` left in `src/` or `tests/`.
- `WebRecipeIdTests` covers the Chefkoch edge cases above; all suites green.

## Out of scope

Python side (already one function in `scrape_web.py`).
