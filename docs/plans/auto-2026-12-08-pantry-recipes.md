# Cook with what I have (wish 20d, part 1)

Status: built · Date: 2026-12-08 · Origin: automatic (developer agent), wish 20d in
`docs/automation/ideas.md`, section 20 of [big-directions.md](big-directions.md#20-pantry),
[ADR 0040](../adr/0040-pantry-as-the-shopping-lists-third-state.md) point 6.

## Problem and benefit

The pantry ("Zu Hause", 20b) knows what is in the cupboard, but the recipe list does not use
it. "What can I cook with what I have?" is the question the pantry exists for, and for a
household with intolerances it should answer with the traffic light first.

## Scope of this PR

Part 1 of 20d: the "Kochen mit dem, was da ist" filter and its entry on "Zu Hause". The
second half of the stage, `storage-rules.json` with sources, its export at ingest and the
quiet "opened too long" hint, is a contract change (`change-schema`) with its own research
per food and follows as its own PR (named under "Ideas for later" in the PR).

## Alternatives considered

- **Coverage as a share (60 % at home)**: a percentage reads like a score next to the traffic
  light; "Fehlt noch: Sahne, Butter" says what to do.
- **Matching amounts**: units of recipe and pack rarely fit (ADR 0040, rejected there too).
- **A new sort option instead of a filter**: a sort keeps recipes with nothing at home in the
  list; the question is "what can I cook", so it filters and then orders.
- **Matching through the knowledge base (synonyms, groups)**: a runtime lookup the
  architecture forbids (ADR 0001); the stored canonical names are enough.

## Fit

1. **Flow and navigation:** the filter is one more switch in the existing filter sheet of
   the recipe list (`RecipeFinder`), with its chip in the active filters, and it is reached
   from where the question comes up: one row on "Zu Hause" above the departments. No new
   page, tab or button.
2. **Concepts:** reuses the pantry rows (20b), the stored canonical names
   (`RecipeListItem.CanonicalNames`, ADR 0006) and the word matching of tastes
   (`TasteRule.MatchesWhole`/`Matches`), "Heute für" and the "tolerated" segment. No new
   store, no new setting.
3. **Design system:** the entry is a `.row.row--compact` with an icon and chevron, the
   per-recipe line is the same quiet line as the taste note (`row__taste` pattern, own class
   `row__pantry` in `wwwroot/css/pantry-recipes.css`), `--color-text-2`, never a
   traffic-light colour.
4. **Code architecture:** the rule is pure in `DAOlicious.Data/PantryCoverage.cs` next to
   `Pantry`; `RecipeListView` applies it like the other list filters; Razor gets the pantry
   through `PantryStore` and the recipes through `IRecipeQuery`. Runtime stays a comparison
   of stored strings (ADR 0001). Nothing restructured.

## Design

- `PantryCoverage.Of(canonicalNames, pantry)` → `PantryMatch(Covered, Missing)`; staples
  (salt, pepper, water, oils) are left out of both. A recipe counts with one covered name;
  `Complete` = nothing missing, `Almost` = at most two missing.
- `Covers(pantryName, canonical)`: the pantry name or one of its words is the canonical name
  or its plural, or ends with it as a compound head ("Basmatireis" covers `reis`); never the
  other way round.
- `RecipeListView.FromPantry` (`?zuhause=1`), counts as a filter; with the default order:
  search relevance, traffic light, fewest missing, most covered.
- Home: `RecipeRowPantry` under each row ("Alles zu Hause" / "Fehlt noch: Sahne, Butter …").
- "Zu Hause": `PantryRecipesLink` ("2 Rezepte passen, 1 fast"), only when some tolerated
  recipe for "Heute für" counts.
- Help: one question on how matching works.

## Test strategy

Unit tests for the rule (`PantryCoverageTests`) and the list (`RecipePantryFilterTests`:
filter, order, URL); phone E2E `pantry-recipes.spec.ts` (entry on "Zu Hause", filtered list
with the missing line, chip removes it).

## Risks

- Plain matching misses synonyms ("Rahm" at home, recipe stores `sahne`) and can be loose
  ("Kokosmilch" covers `milch`). It is guidance with the missing list in view, never part of
  the verdict.

## Acceptance criteria

- With something at home, "Zu Hause" shows the entry and the list shows only recipes with a
  covered ingredient, traffic light first, then fewest missing.
- Each row says what is missing; staples never are.
- Without a pantry the filter is not offered and nothing changes.

## Out of scope

Storage rules and the opened hint (part 2), amounts, synonyms.
