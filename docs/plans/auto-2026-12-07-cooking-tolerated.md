# Ask "Tolerated it?" at the end of the cooking mode

Status: in progress · Date: 2026-12-07 · Origin: automatic (backlog `cooking-tolerated`, idea from #24)

## Problem and benefit

"Tolerated it?" (#25) lives at the bottom of the recipe page. Who cooks with the cooking
mode (#24) ends on the last step and taps "Done"; the question is easy to forget, and the
answers are what slowly shows each person's own threshold (and feeds the list markers and
the "tolerated by everyone" filter).

## Design

- The last screen of the cooking mode (the last step, or the preparation screen when the
  recipe has no steps) shows a compact "Tolerated it?" block above back/done: one row per
  person of today's party **without an answer yet**, each with the same quick Yes/No as on
  the recipe page. People who already answered are left out; if everyone answered, the
  block is not shown.
- The quick buttons post to the existing `/rezept/vertragen` endpoint (antiforgery, same
  validation), which redirects to the recipe page at `#vertragen`. There the answer is
  visible and can get a note or be changed. So answering also ends cooking.
- Reuse: `RecipeTried.razor` gets a parameter `OnlyOpen` (quick rows only, no edit
  sheets); the row selection moves to a pure helper `RecipeTried.Open(...)` with tests.
- Only stored and shown, never rated: the traffic light stays what the flags say (ADR 0012).

## Architecture

Web only (Razor page + component + existing endpoint). No schema change, no ingest, the
runtime path stays a lookup in `recipe-extras.json`.

## Alternatives

- Separate "Did it go well?" screen after "Done": one more tap for everyone who does not
  want to answer now; rejected.
- Let "Done" jump to `#vertragen` on the recipe page: hides the question one scroll away
  again; rejected.

## Tests

- Unit: open rows = party without an answer, in profile order; empty when all answered.
- Page: last step shows the quick form for the open people, not for those who answered;
  the block is missing when everyone answered.

## Risks / limits

Offline the post fails like on the recipe page (answers are not queued offline).

## Acceptance criteria

- Last cooking screen asks the open people, posting stores the answer and leads to the
  recipe page with the answer visible.
- Texts via Locales, light and dark, 375 px without horizontal scrolling.

## Out of scope

Notes and changing answers in the cooking mode (recipe page does that), offline queue.
