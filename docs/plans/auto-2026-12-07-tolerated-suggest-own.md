# Learn from "not tolerated"

Status: built · Date: 2026-12-07 · Origin: automatic (backlog `tolerated-suggest-own`, idea from #25)
Stacked on #70 (own tolerance per ingredient).

## Problem and benefit

"Tolerated it?" (#25) records that someone reacted to a recipe, but the answer changes
nothing. With #70 a person can list ingredients they do not tolerate; finding and typing
them is a second, separate step. Offering the likely causes right where the "No" was given
closes the loop: the individual threshold (the norm with histamine intolerance) is learned
from real meals.

## Alternatives considered

- **Automatic noting** of all flagged ingredients after a "No": too coarse, one bad day would
  turn many recipes yellow. Rejected; the person chooses.
- **Counting "No" answers per ingredient across recipes** ("garlic was in 3 of 4 recipes you
  did not tolerate"): good later idea, needs history over several answers; out of scope here.
- **Asking at the end of the cooking mode**: the answer there is a quick yes/no; details
  (note, edit) already live on the recipe page, so the suggestions go there too.

## Design

- Domain (`DAOlicious.Domain/ToleranceSuspects.cs`, pure):
  - `ToleranceSuspects.For(flags, settings, verdict)`: flags with a histamine or lactose load
    (any class but "well tolerated", freshness, mechanisms, any lactose), in recipe order,
    once per canonical name, without names already on the "does not tolerate" list, at most
    6. Empty for red (the reason is known already). Also ingredients the list calls fine for
    this person are offered: the list is a guess, the reaction is real.
  - `ToleranceSuspects.Note(settings, words)`: appends to `NotTolerated` (cleaned and capped
    like dislikes) and takes the words off `Tolerated`.
- Web:
  - `TriedSuspects.For(stored, tried, people)` per person with a "No" answer, the verdict for
    that person alone (`EvaluatedFor`).
  - `RecipeTried.razor`: under a "Not tolerated" row a small form with checkbox chips
    (`chip-choices`, as on the person page) and "Note in profile"; after saving a status
    line with a link to the profile (`?gemerkt=<person>`).
  - `POST /rezept/vertragen/merken` (antiforgery): only canonical names of this recipe's
    stored flags are accepted, then `ProfileStore.Save`.

## Architecture

Runtime only compares stored flags with the profile (like `VerdictRule` and tastes,
ADR 0006): no knowledge base, no scoring, no network. Domain logic is pure and tested; the
endpoint lives with the other recipe extras endpoints; profiles stay in `profiles.json`.

## Tests

- `Domain.Tests/ToleranceSuspectsTests`: load filter, order, duplicates, already noted,
  missing canonical name, red, cap, noting and taking off the tolerated list.
- `Web.Tests/TriedSuspectsTests`: suspects only after "No", the post notes only known words,
  confirmation line, unknown words change nothing.

## Risks

- A person notes too much and many recipes turn yellow: the list in the profile stays
  editable, and suggestions are opt-in per ingredient.

## Acceptance criteria

- After "No" on a green or yellow recipe, the row shows up to six ingredients with a load.
- Ticking and saving adds them to the person's "Does not tolerate it" list; the traffic light
  follows right away.
- Nothing is offered for red recipes or when everything is noted already.

## Out of scope

- Statistics over several "No" answers, suggestions in the cooking mode, diets/allergens.
