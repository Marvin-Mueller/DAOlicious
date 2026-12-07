# Tastes on the recipe list

Status: built · 2026-12-07 · origin: automatic (backlog entry `tastes-list`, idea from #18)

## Problem and benefit

Dislikes per person (ADR 0006, stage 1) only show up on the recipe page. When choosing what
to cook for the people at the table, you have to open every recipe to see that Robin does
not like olives. The list should say it right away and let you hide such recipes.

## Alternatives considered

- **Count dislikes into the verdict** (e.g. yellow): rejected, ADR 0006 keeps taste a second
  axis that never changes the traffic light.
- **Badge icon only**: too vague, the note "Robin doesn't like olives" is short enough for a
  row and answers "who and what" without a tap.
- **Precompute per recipe at ingest**: not possible, dislikes belong to profiles that
  change at any time. The runtime comparison is the plain string match of `TasteRule`, as on
  the recipe page (no knowledge base, deterministic).

## Design

- **Data** (`DAOlicious.Data`): `RecipeListItem.CanonicalNames`, the canonical ingredient
  names from `ingredients_json` (already read for search). No schema change.
- **Web** (`RecipeListView`): `Tastes(recipe, people)` wraps `TasteRule.Find`; new filter
  `OnlyLiked` (URL `schmeckt=1`), counted as a filter, cleared by "reset filters";
  `Apply(..., people)` drops recipes with a note.
- **UI**: `Home.razor` shows one quiet line per row (`row__taste`, info icon, secondary
  text colour) for the chosen party; `RecipeFinder` offers the switch "Everyone likes it"
  only when someone of the party has dislikes (or the filter is already on), plus a
  removable chip.
- Texts: `Home.Filter.Liked`, `Home.Filter.Liked.Hint` in all locales; the row reuses
  `Recipe.Taste.Line`.

## Architecture

Fits ADR 0006 and the runtime rule: only stored fields are compared, no lookup, no LLM.
Razor pages get the data through `IRecipeQuery` (ADR 0004).

## Tests

- Data: list items carry the canonical names (default and audience path).
- Web: `TasteListTests`: notes per recipe, filter with and without dislikes, URL round
  trip, page shows note/switch/chip, nothing without dislikes.

## Risks

Over-matching of compounds is handled by `TasteRule` (head of the compound decides,
"Oliven" does not match "Olivenöl").

## Acceptance criteria

- A recipe with an ingredient someone of the party dislikes shows "<name> doesn't like <x>"
  on the list; the badge stays the same.
- "Everyone likes it" hides it; the chip removes the filter.
- Without dislikes in the party, neither the note nor the switch appear.

## Out of scope

Matching dislikes typed in other languages (`tastes-languages`).
