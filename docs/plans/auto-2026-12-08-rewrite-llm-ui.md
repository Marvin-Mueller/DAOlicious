# Ask for the written version (wish 15c, stage 2)

Status: built (parts 1 and 2) · 2026-12-08 · origin: automatic (developer agent),
row 15c· (`rewrite-llm-ui`). Design: stage 2 of
[auto-2026-12-08-rewrite-llm.md](auto-2026-12-08-rewrite-llm.md), ADR 0034 with addendum.

## Problem and benefit
Stage 1 (#260) can write an adapted version of a recipe once per set of substitutes (steps,
times, helper ingredients, every change with a reason), but only from the command line.
The household needs to ask for it from the recipe page, review it once, and then cook from it.

## Fit
- Lives on the recipe page under the "Original · Angepasst" switch (`RecipeAdaptSwitch`), the
  place where the adapted view already is; no new page or setting.
- The request runs as one more kind of the existing import job queue (`ImportJobKind.Variant`),
  like products and photo drafts, so progress, limits and logging are shared.
- The household's review answer lives in `recipe-extras.json` next to favourites and
  "Tolerated it?" (`RecipeExtras.Variants`), no new store.
- Pure choice of the variant in `DAOlicious.Data` (`WrittenVariants`), next to `AdaptedRecipe`.

## Design
1. **Pick (built):** `WrittenVariants.SwapKeyOf(adapted)` gives the party's swaps in the stored
   key format; `Pick` takes the variant with that key whose own flags are not Red for the party;
   `NeedsReview` / `IsAccepted` read the household's answer.
2. **Review answer (built):** `RecipeExtrasStore.SetVariantAnswer(recipe, key, accepted)`.
3. **Request job (built):** `IImportJobScheduler.EnqueueVariant(recipe, swaps)`, one job per
   recipe and swaps; `PythonRecipeImporter.WriteVariantAsync` runs `write_variant` at low
   priority with one `--swap` argument per swap (validated), only `written` counts as success.
4. **Page (next part):** under the switch, for a Yellow recipe with an adapted view and no
   variant for its swaps: "Schritte und Zeiten anpassen lassen" (only when an API key is set);
   while the job runs a calm progress line (polling like the scan sheet); a new variant shows
   the review card "Neue angepasste Fassung: einmal prüfen" with the changes and reasons and
   "Übernehmen" / "Nicht übernehmen"; an accepted variant is the adapted view (lines "statt …"
   and "neu", changed steps marked, times). Endpoints with antiforgery: request, answer.
5. **Everywhere (next part):** cooking mode, print, share text and shopping list follow the
   accepted variant through `?fassung` as in 15b/15d.
6. Help question, tour step on the request button, changelog fragment (`new`), E2E on the
   phone profile with a variant seeded into the demo DB (no LLM in CI).

## Part 2 as built
- `WrittenVariantState` (Web, pure): None, CanRequest, Writing, Review, Accepted, Declined from the
  stored variants, the household's answers and the job queue. A variant written for the same
  swaps but Red for the party shows nothing and is not written again.
- `RecipeVariantEndpoints`: `POST /rezept/fassung/schreiben` and `/rezept/fassung/antwort`, both
  binding the form (antiforgery). The swaps always come from the party's adapted view on the
  server, never from the form; an answer counts only for the key the page shows.
- `RecipeWrittenVariant` + `RecipeWrittenChanges` under the switch (only under "Angepasst"):
  request button with hint (and a warning after a failed request), a writing line that
  re-renders itself (`data-autorefresh`), the review card, and once answered a quiet
  disclosure with the reasons and "Diese Fassung nicht mehr verwenden" / "Doch übernehmen".
  Styles in `css/written-variant.css`.
- The taken variant replaces ingredients and steps on the recipe page, in the share text, on
  paper and in cooking mode (`AcceptedVersion`); "Original" stays the recipe as written.
- Demo data: `seed_demo.py` writes one variant for the demo mash through the real
  `write_variant` path with a static writer, for screenshots and the E2E.

## Test strategy
Unit: `WrittenVariantsTests` (key, pick, review), `VariantAnswerTests` (store), `VariantJobTests`
(queue dedupe, argument validation, outcome mapping). Part 2: page tests for every state,
E2E with a seeded variant.

## Risks
- LLM cost: one call per recipe and swap set, only on request; the job stays at low priority.
- A stale variant is deleted at ingest (stage 1), so the page never shows one for old text.

## Out of scope
Variants for other languages (translation follows ADR 0008), automatic writing without a request.
