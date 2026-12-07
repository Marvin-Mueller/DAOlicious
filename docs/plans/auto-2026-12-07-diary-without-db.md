# Plan: Diary without the recipe DB

Status: done · Date: 2026-12-07 · Origin: automatic (backlog `diary-without-db`, idea from #117)

## Problem and benefit

The diary page (`/tagebuch`), its doctor report and its posts read recipe titles, ingredient
names and "Tolerated it?" recipes through `IRecipeQuery` without a guard. When the recipe DB
cannot be read (during an import, a locked or broken file), the whole diary fails, although
the diary itself lives in its own JSON file. The week plan already degrades calmly (#117).

## Alternatives considered

- **try/catch in each page, like the week plan**: four call sites in the page, two in the
  posts, one in the report; easy to miss one. Rejected for one shared building block.
- **Guard inside `SqliteRecipeQuery`**: would hide failures from pages that must show an
  error state (recipe list, recipe page). Rejected.

## Design

- `Web/Recipes/FailSafeRecipeQuery`: an `IRecipeQuery` decorator, created per request,
  that answers "unknown" (null / empty list) when a read throws, logs the first failure
  and exposes `Failed`.
- `DiaryPage` and `DiaryReport` read through it and show an error `Notice` with new keys
  `Diary.LoadError(.Text)` in all five languages. Entries, phases and complaints stay;
  hints count the diary's own foods; planned-meal chips hide (they need the recipe).
- Diary posts (`/tagebuch/mahlzeit`, `/tagebuch/merken`) read through it too: a meal is
  stored as free text, noting a suspect still works with names the diary knows.

## Architecture

Web project only, runtime read path unchanged (no scoring, no network). No new
dependencies, no data model change.

## Tests

Endpoint tests with a failing fake query (page, report, meal post), unit tests for the
decorator. No new interactive control, so no new E2E test.

## Risks

A catch-all could hide real bugs: it logs at error level, so `/ops/status` still counts it.

## Acceptance criteria

With an unreadable recipe DB, `/tagebuch` and `/tagebuch/bericht` answer 200 with the
entries and a calm notice, no raw error text, and a meal can still be logged.

## Out of scope

Other pages (already guarded or show their own error state).
