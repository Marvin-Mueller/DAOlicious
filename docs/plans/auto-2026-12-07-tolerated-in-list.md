# Plan: "Tolerated it?" on the recipe list

Status: done (PR #37) · Date: 2026-12-07 · Origin: automatic (backlog `tolerated-in-list`, idea from #25)

## Problem and benefit

Since #25 each person can answer "Tolerated it?" on a recipe page. The answer only shows
there, so when choosing what to cook you have to open recipe after recipe to see that Kim
had a bad evening with the gratin. With histamine intolerance the individual experience is
the most reliable information there is; it belongs where the choice is made: the list.

## Alternatives considered

- **Let a "No" lower the traffic light or hide the recipe**: rejected. The verdict follows
  the flags and the profile only (CLAUDE.md, two axes), a whole-dish answer does not say
  which ingredient was the problem (that is `own-tolerance`).
- **Filter "nobody said no"** instead of "everyone said yes": rejected for now. A "No" is
  already visible as a red cross on the row; the backlog asks for a list of what is proven
  for the whole table. Easy to add as a second option if wanted.
- **Show all answers of the household**: rejected. The list is rated for "Today for"; only
  the people at the table matter, as with tastes (#35).

## Design

- `RecipeTriedList` (`DAOlicious.Web/Recipes/RecipeTriedList.cs`, pure):
  `Marks(extras, people)` = answers of the party in party order; `ByEveryone` = every
  person of the party answered yes (no answer counts as not proven); `AnyAnswer` decides
  whether the filter is offered.
- `RecipeListView.OnlyTriedByAll`, URL `vertragen=1`, counts as a filter, reset with the
  others, removable chip. `Apply` takes the party (optional parameter).
- Home row: after the flags a quiet line "Kim ✓ Robin ✗" (name in secondary text colour,
  icon in ok/stop colour, state as visually hidden text for screen readers).
- Filter sheet: switch "Tolerated by everyone" with hint, only shown when someone of the
  party answered anywhere (or the filter is active).
- Texts in all five locales, changelog en/de/es.

## Architecture

Runtime only reads the household's answers next to the DB (`recipe-extras.json`, ADR
0012); a plain comparison per row, no scoring, no lookup, no network. `VerdictRule` is
untouched. The page gets the data through `RecipeExtrasStore`/`AudienceResolver` as before.

## Tests

- Pure: markers follow the party order and skip people without answers; only today's party;
  `ByEveryone` needs a yes from each; URL round trip, filter count, reset; `Apply` keeps
  only what everyone tolerated; `AnyAnswer` only counts the party.
- Page: without answers no markers and no switch; with answers markers and switch, and
  `?vertragen=1` keeps only the tolerated recipe.

## Risks

- Long names or big parties make the row taller: markers wrap, the row stays readable.
- Merge overlap with the tastes PR (#35), which adds a parameter to the same record:
  conflicts are mechanical.

## Acceptance criteria

- Recipes with answers show per person of the party a check or cross on the list.
- The filter "Tolerated by everyone" keeps only recipes everyone of the party answered yes.
- The traffic light does not change.

## Out of scope

- "Tolerated it?" in the week plan and the cooking mode (`cooking-tolerated`).
- Suggesting the flagged ingredients as own tolerance (`tolerated-suggest-own`).
