# Plan: "Tolerated it?" per person after cooking

Status: done (PR #25) · Date: 2026-12-07 · Origin: automatic (Marvin's wishes, #3 in `docs/automation/ideas.md`, feature map M)

## Problem and benefit

With histamine intolerance the threshold is individual: the list says "yellow", but whether
a dish really worked is only known after eating it. Today there is nowhere to write that
down per person, so the experience gets lost. A quick yes/no per person on the recipe page,
with an optional short note, keeps it where it is needed next time.

## Alternatives considered

- **Feed the answer into the traffic light** (e.g. "Kim did not tolerate it" turns it red):
  rejected for now. The verdict must follow the flags and the profile only (CLAUDE.md, two
  axes); an answer about a whole dish does not say which ingredient was the problem. A
  per-ingredient "I do / don't tolerate it" is the separate backlog entry `own-tolerance`.
- **Own file `tried.json`**: rejected. `recipe-extras.json` already holds the household's
  additions per recipe, survives re-rating, is in the backup and gets dropped with the
  recipe by the trash. One more field is the smallest change.
- **History of every cooking**: rejected for stage 1. Latest answer per person is enough to
  decide "again or not"; a history can follow if people ask for it.
- **Reuse the free-text note**: no per-person structure, not scannable.

## Design

- `TriedEntry(PersonId, Tolerated, On, Note?)` in `DAOlicious.Web/Recipes/RecipeTried.cs`;
  `RecipeExtras.Tried` (optional list, one entry per person, latest wins, `IsEmpty` counts it).
  Old files without the field load unchanged (nullable, appended parameter).
- `RecipeExtrasStore.SetTried` / `RemoveTried`; note trimmed, line breaks folded, max 300
  characters. Day in UTC (evening meals in CH stay on the same day).
- `POST /rezept/vertragen` in `RecipeEndpoints` (antiforgery like the others): recipe and
  person must exist, `tolerated` must be `true`/`false`, `delete=true` removes the answer.
  Redirect to `#vertragen`.
- UI: component `RecipeTried.razor` after "My note". Rows for today's people ("Today for")
  plus everyone who already answered, in profile order. Without an answer: one tap on
  "Yes"/"No". With an answer: state (check/cross in ok/stop colour), date in the reader's
  culture, note; "Change" opens a sheet (segmented yes/no, note, save, delete). Answers of
  deleted people are not shown.
- Texts in all five locales; changelog en/de/es.

## Architecture

Runtime only stores and shows user input next to the DB (like favourites and notes,
ADR 0012). No scoring, no lookup, no network; `VerdictRule` is untouched. Razor page gets
the data through `RecipeExtrasStore`/`AudienceResolver` as before.

## Tests

- Store: latest answer per person wins, survives reload, note cleaned; removing the last
  answer drops the empty entry; note length cap.
- Endpoint: page asks today's people; post stores, shows and deletes; unknown person or
  answer stores nothing. Antiforgery is covered by the shared form tests.
- Manual: phone 390 px light and dark, quick "Yes" via enhanced navigation (no full reload),
  sheet.

## Risks

- A wrong tap is visible and fixable via "Change"/"Delete answer".
- Health data of the household: stays in the local file on the volume, like profiles.

## Acceptance criteria

- On a recipe, each of today's people can answer yes/no with one tap, add a note, change or
  delete it; the answer shows with date after reload and for the other logins.
- The traffic light does not change.

## Out of scope

- Showing answers in the recipe list or filtering by them ("only what Kim tolerated").
- Using answers for the verdict or suggestions (`own-tolerance`).
- History of several cookings.
