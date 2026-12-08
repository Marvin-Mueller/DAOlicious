# Plan: menu photo (wish 14c)

- Status: built (automatic, developer agent), 2026-12-08; parts 1 to 3 done, in review (PR #241), rebuilt on master after #231 landed
- Origin: Marvin's wish 14c in `docs/automation/ideas.md`; ADR 0033 point 2; design
  `docs/plans/auto-2026-12-08-eating-out-design.md` ("Speisekarte", "Domain sketch", "Data")
- Built on #231 (allergy card, `/auswaerts` with the segmented control), merged

## Problem and benefit

In a restaurant a person with intolerances guesses from a menu that names three ingredients
per dish. A photo of the menu, read once and checked by the household, gives every dish an
honest estimate for the party ("probably not" or "ask about X") with the reasons, using the
same rating as recipes.

## Alternatives considered

- **Rate from the vision call directly** (LLM says "safe" or not): not deterministic, not
  traceable, and it would be a second rating path; ADR 0033 rejects it.
- **A fourth import source in the "+" sheet**: a menu produces dishes to choose from, not
  recipes to keep (design stage, Fit 1).
- **Traffic light per dish**: a menu names too little to call anything Green; two answers only.

## Fit

1. **Flow**: the "Speisekarte" half of `/auswaerts` (segmented control from #231); the
   reading progress and the review reuse the photo import's job and draft review (ADR 0011).
2. **Concepts**: the party is "Today for"; dishes are rated by `VerdictRule` from ingest
   flags (one "recipe" per dish); the draft is a `DraftStore` draft of kind `menu`; hidden
   ingredients are knowledge-base data next to `traits.json`. New: the dish estimate.
3. **Design system**: rows, `VerdictBadge` colours for the two answers (the green style is
   never used), `EmptyState`, sheet for the "why".
4. **Architecture**: Domain `DishEstimate` (pure), Knowledge `HiddenIngredients` (ingest
   only), Python `menu_photo.py` (vision call like `extract_draft.py`), Ingest.Cli
   `rate-dishes`, Web `EatingOut/MenuStore` (`menus.json` via `HouseholdFolder`, in
   `DataFiles` and the backup) and `PythonMenuReader`. `recipes.db` does not change.

## Stages inside this PR

1. **Done** — Domain and knowledge:
   - `DishEstimate.For(assessment, isLikely)` → `ProbablyNot` only when a *described* flag
     would make a recipe Red; everything else `Ask`, also with no flags; points with a
     `likely` mark, described first (`DishEstimateTests`).
   - `data/hidden-ingredients.json` (14 dish types, keywords in de/en/fr/it/es/pt, likely
     German canonical names) and `HiddenIngredients.For(dishName, type, described)`
     (`HiddenIngredientsTests`). Note: a new embedded resource changes the scorer hash, so
     the deploy re-rates all recipes once (ADR 0019); expected.
2. Ingest:
   - **Done (2a)** `ingest/daolicious_ingest/menu_photo.py`: one vision call
     (`extract_draft.ask_claude` now takes its own system prompt and schema, same size limits
     and "no key → `llm_off`" path), transcription only, output `menu.json` v1
     `{ "v": 1, "language": "it", "dishes": [{ "name", "type": <one of DISH_TYPES or null>, "lines": ["…"] }] }`;
     `test_menu_photo.py` (fixed response, CLI error code, dish types equal the table's).
   - **Done (2b)** `DAOlicious.Ingest.Cli rate-dishes` (`MenuRating`, run by
     `menu_photo --rate`): reads the reviewed menu, adds `HiddenIngredients.For` lines with
     `likely: true`, flags every dish like a recipe, writes `dishes.json`
     `{ "v": 1, "dishes": [{ "name", "lines": [{ "text", "likely", "canonical_name", "role" }],
     "flags", "likely", "flags_version" }] }` (`docs/data-contract.md`); contract tested on
     both sides (ADR 0026 style). The menu read has its own request and job timeouts
     (300 s per request, `MenuReadTimeoutSeconds` 660) for up to 20k output tokens.
3. Web:
   - **Done (3a)** jobs `ReadMenu`/`RateMenu` (`IRecipeImporter.ReadMenuAsync`/`RateMenuAsync`
     run `menu_photo` and `menu_photo --rate`; the photo is deleted after reading like the
     photo import's inputs); `DraftStore.ReadMenu`/`WriteMenu`/`ReadDishesJson` (menu drafts
     share the draft folders, `menu.json` instead of `draft.json`, so they never show among
     open recipe drafts); `EatingOut/MenuStore` (`menus.json` in the household folder, in
     `DataFiles` and the backup, newest ten shown, 50 kept, remove with undo; adding the same
     draft twice keeps one); Data `DishRating.For(flagsJson, likely, party)` =
     `VerdictRule` + `DishEstimate`; error codes `not_menu`, `rating_failed`, `unreadable`
     with texts. Tests: `MenuDraftTests` (Web), `DishRatingTests` (Data).
     The rate job leaves `dishes.json` in the draft folder; the page (in the request, so
     the household is known) moves it into `MenuStore` once the job succeeded and marks the
     draft saved, so jobs need no household.
   - **Done (3b)** "Speisekarte" half of `/auswaerts`: empty state with "Speisekarte
     fotografieren" (upload form like the photo import, `DraftStore.CreateAsync` +
     `EnqueueReadMenu`), no-key notice, progress (reuse the import status polling), menu
     variant of the draft review (dish names and lines editable, dishes removable, language;
     saving writes `menu.json` and enqueues `RateMenu`), dish rows with the estimate badge
     and one "why" line for "Today for", sheet with the points per person, "Letzte
     Speisekarten" with delete and undo; texts in all locales; changelog fragment, tour
     step, help line, README feature line; E2E on the phone with a seeded `menus.json`
     (no vision call in CI); a11y and sheets specs get the tab. Menus still being read or
     rated, read and still to check, or rated and not opened yet are listed under "Noch
     nicht fertig" (`DraftStore.OpenMenus` + running jobs, `MenuPending`), so leaving the
     status page loses nothing. The rating merges the household's own experience
     (`RecipeEvaluation.WithOwnExperience`) per line; a likely line stays a likely point.

## Test strategy

Domain and knowledge unit tests (done), ingest tests on a fixed vision response and golden
dishes, Web tests for the store and the page with a fake reader, Playwright flow on `handy`.

## Risks

- Keywords can match the wrong type; harmless by design (likely lines only ever ask), but
  noisy questions annoy: lists stay short, tests pin typical dishes.
- Vision cost per menu like a photo import (one call, same limits); without the key the
  menu part is off and says so.

## Acceptance criteria

- No dish is ever shown as tolerable; "probably not" needs a described load-bearing problem.
- Every answer names its points; likely points are marked as such.
- The photo is deleted once the draft exists; `menus.json` holds no photo and no location.

## Out of scope

Questions per dish in the menu's language (14d), menus from restaurant websites.
