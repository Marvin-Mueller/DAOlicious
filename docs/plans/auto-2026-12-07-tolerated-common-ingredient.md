# Plan: What didn't agree with you? (tolerated-common-ingredient)

Status: built · Date: 2026-12-07 · Origin: automatic (backlog `tolerated-common-ingredient`, idea from #79)

## Problem and benefit

"Tolerated it?" (#25) stores a yes/no per person and recipe, and #79 offers the flagged
ingredients of one "No" recipe as likely causes. One bad meal says little; the pattern over
several says a lot. With histamine intolerance the individual threshold is what matters,
so an ingredient that keeps showing up in recipes a person did not tolerate is the most
useful hint the app can give. Today that pattern is invisible.

## Alternatives considered

- **Statistics page of its own** (all ingredients with counts): more to read, one more
  menu item; the hint belongs where the person's own list lives. Rejected.
- **Noting automatically** once an ingredient reaches a count: a person might have reacted
  to the portion or a bad day; the person decides. Rejected.
- **Weighting by load or by "Yes" answers** (ingredient also in tolerated recipes): more
  precise later, but needs more answers than a household has early on. Out of scope.

## Design

- Domain (`DAOlicious.Domain/CommonCauses.cs`, pure): `CommonCauses.For(untolerated,
  settings)` counts, per "No" recipe, the suspects of `ToleranceSuspects.Candidates`
  (flags with a load, once per canonical name, not already noted, none for red recipes)
  and returns those in at least 2 recipes, most frequent first, at most 3, with
  "count of counted". `ToleranceSuspects.For` now takes the first 6 of `Candidates`.
- Web:
  - `Recipes/TriedCommonCauses.For(person, extras, lookup)`: recipes not deleted whose
    answer of this person is "No", rated for this person alone (`EvaluatedFor`).
  - `Components/UI/PersonCommonCauses.razor` + `wwwroot/css/person-causes.css`: a card on
    the person page above the form: "What didn't agree with Kim?", one row per cause
    ("Garlic · in 3 of 4 recipes") with a "Note it" button; nothing without a cause.
  - `POST /profile/ursache/merken` (antiforgery, in `RecipeEndpoints` next to the
    recipe-page variant): accepts only a word the page offers right now, then
    `ToleranceSuspects.Note` + `ProfileStore.Save`; redirect with `?ursache=` for a toast.
- Demo data: a fifth sample recipe (`yellow-kartoffelstock`, cream and butter) so the demo
  and the E2E test have two recipes that share a loaded ingredient.

## Architecture

Runtime only compares stored flags and stored answers with the profile (as `VerdictRule`,
tastes and #79): no knowledge base, no scoring, no network. Domain logic is pure; the page
reads through `IRecipeQuery` and the extras store, no SQLite in the page. No new store.

## Test strategy

- `Domain.Tests/CommonCausesTests`: counting, order, minimum count, once per recipe, red
  recipes and noted words skipped, no-load flags ignored, cap.
- `Web.Tests/TriedCommonCausesTests`: only this person's "No" answers, deleted recipes
  left out, card shown only for repeats, post notes the word, unknown word changes nothing.
- E2E `common-causes.spec.ts` (phone and desktop): two "No" answers, tap "Note it", toast,
  the cause leaves the card and stands in "Does not tolerate it".

## Risks

- The person notes too much: the list stays editable in the same page; opt-in per word.
- Once a noted word turns a "No" recipe red, that recipe no longer counts for the other
  causes either ("of 2" can become "of 0"). Intended: a red recipe has a known reason, so it
  says nothing about the other ingredients any more.
- The card is its own form above the person form; edits in the person form that were not
  saved yet are lost when "Note it" is tapped. Accepted for now: the card sits above the
  form, so people meet it before they start editing.
- Many recipe lookups for a person with many answers: one `GetById` per "No" recipe, a
  household has a few dozen at most.

## Acceptance criteria

- With two or more "No" recipes sharing a loaded ingredient, the person page shows it with
  "in N of M recipes"; one tap notes it and the traffic light follows.
- Nothing is shown with fewer than two shared recipes, for red recipes or for noted words.

## Out of scope

- Weighting by "Yes" answers, statistics across people, suggestions in the cooking mode.
