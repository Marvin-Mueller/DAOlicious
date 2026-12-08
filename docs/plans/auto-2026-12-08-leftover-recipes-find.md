# Plan: I still have X, Y, Z (wish 28b)

Status: built · Date: 2026-12-08 · Origin: automatic (developer agent), wish 28b
(`leftover-recipes-find`) in `docs/automation/ideas.md`, design
[auto-2026-12-08-leftover-recipes-design.md](auto-2026-12-08-leftover-recipes-design.md),
[ADR 0048](../adr/0048-leftovers-as-a-list-filter-and-a-reviewed-draft.md) (amendment 28b).
Stacked on #297 (wish 20d, "Cook with what I have"), whose coverage rule this stage reuses.

## Problem and benefit
Half a zucchini, cooked rice, a chicken breast: the search needs every word to match, so
"Reis Hähnchen" finds nothing although several recipes use one of them. With intolerances,
fewer recipes fit and leftovers spoil faster (histamine), so "what uses this up?" matters more.

## Alternatives considered
- **OR search in the search field:** changes what the search means for everyone, cannot say
  what is missing (ADR 0048).
- **A second ranking next to 20d's pantry rule:** two answers to one question that drift apart;
  ADR 0048 point 4 asks for one rule.
- **Only main ingredients as "missing" (ADR 0048 as first written):** 20d already lists every
  non-staple name; one rule wins, recorded in the ADR amendment.

## Fit (developer.md 4b)
1. **Flow and navigation:** a chip field "Ich habe noch" in the existing filter sheet of the
   recipe list, next to "Mit dem, was da ist". No new page, tab or button.
2. **Concepts:** the words go through `PantryCoverage` (20d), together with the pantry when that
   switch is on; the row line `RecipeRowPantry` says "Hast du … · Fehlt …"; the words count in
   "Filter (n)", appear in the active-filter chips and are cleared by "Filter zurücksetzen".
   "Reste" stays the week plan's word; this feature says "Ich habe noch" and "Noch da".
3. **Design system:** reuses `ChipInput` (now with a `Max`), `IngredientSuggestions`, the
   active-filter chips and the empty state. No new pattern.
4. **Code architecture:** pure rule in `DAOlicious.Data/PantryCoverage.cs` (new overload with
   typed words, `CoversWord`), the view logic in `Recipes/RecipeListView.Have.cs` (partial record,
   keeps the main file under the size limit). Runtime is a string comparison over stored names
   (ADR 0001). Nothing restructured.

## Design
- Query `habe`, repeated per word; cleaned like tastes (`TasteRule.Clean`), at most 10 words.
- A word covers a canonical name as a pantry row does, or as the head of a compound ("Reis" for
  `basmatireis`) or its start with at least four letters ("Hähnchen" for `hähnchenschenkel`).
- With words, only recipes with at least one covered name stay. Default order: search
  relevance, more covered, fewer missing, traffic light; other sorts apply unchanged.
- Suggestions while typing: the canonical names of the evaluated list (no extra query).
- Empty state: "Kein Rezept braucht das" with the words, "Filter zurücksetzen".
- Help: "Was koche ich mit dem, was noch da ist?". News fragment with a spot on the filter button.

## Test strategy
- `HaveCoverageTests` (Data): words vs. pantry rule, compounds, short words, both together.
- `RecipeHaveFilterTests` (Web): filter, order, other sort, URL round trip, cleaning, limit,
  suggestions.
- E2E `have-filter.spec.ts` (phone and desktop): type two words as chips in the sheet (sheet stays
  open, focus kept), list with "Hast du", remove chips one by one, empty state and reset.

## Risks
- Canonical names can be generic ("gemüse allgemein" for a zucchini line in older rows): such a
  line is never "had". Conservative, the recipe page's "why" is unaffected.
- The start rule can be loose ("Milch" for `milchschokolade`); the row shows what counted.

## Acceptance criteria
- Two words in the sheet narrow the list to recipes using them, most used first; each row says
  what is there and what is missing; removing a chip widens the list; reset clears all.
- Red for the party stays hidden; the verdict never changes.

## Out of scope
- 28c (an LLM draft when nothing fits), amounts, synonyms, the `basic` stamp (27b).
