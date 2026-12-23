# Written version: adapted steps and times, written by itself

> How the feature works and why (wish 15c). The structural decisions (stored variants, key
> by swaps, stale means removed) are in [ADR 0034](../adr/0034-recipe-variants.md) and its
> 15c addendum; this document keeps the rest of the former plans `written-version.md` and
> `auto-2026-12-08-rewrite-llm-ui.md`.

## What it does

The derived adapted view (15b) names the substitute in every line and step, but it cannot
know that oat cream thickens less when baked or that gluten-free flour needs more liquid.
For a Yellow recipe, opening "Angepasst" asks once for a **written version**: an LLM rewrites
only the steps, amounts and times that cook differently with the chosen substitutes (at most
two helper ingredients), every change with a reason. It shows as soon as it is written, with
no review step (decided 2026-12-11; the request button and the review card are gone), and the
household can stop using it.

## Where it lives

- Recipe page, under the "Original · Angepasst" switch (`RecipeAdaptSwitch`), only under
  "Angepasst": `RecipeWrittenVariant` + `RecipeWrittenChanges`, styles in
  `css/written-variant.css`. No page, tab or setting of its own.
- States (`WrittenVariantState`, pure): None, CanRequest (only with a Claude key: the page
  queues the job itself when it renders "Angepasst"; after a failed request it shows a
  warning and a retry button instead of asking again on every visit), Writing (a line that
  re-renders itself, `aria-live`), Accepted (the default once written) and Declined (a quiet
  disclosure with the reasons and the way back).
- A taken version replaces lines and steps on the recipe page, in the share text, on paper
  and in cooking mode (`RecipeVariantEndpoints.AcceptedVersion`); "Original" stays the recipe
  as written. While the household takes a portion out for somebody
  ([split-portion.md](split-portion.md)), no written version is shown or asked for.

## Rules

- **Ingest writes, runtime reads.** The LLM runs only in the ingest job `write_variant`
  (`llm_variant.py`, cache `llm-variant-cache.sqlite`, switch `DAOLICIOUS_VARIANTS=off`),
  queued as `ImportJobKind.Variant` at low priority when "Angepasst" is first shown (the page
  only queues; the job never runs in the request), one job per recipe and swaps. The variant is rated with the import pipeline and stored in `recipe_variants`; the
  page reads it through `IRecipeQuery.Variants` and evaluates its stored flags like any recipe.
- **Pick:** `WrittenVariants.Pick` takes the variant whose swap key equals the party's
  derived swaps and whose own flags are not Red for the party. A variant for the same swaps
  that is Red for the party shows nothing and is not written again.
- **Swaps come from the server.** Both posts (`/recipes/version/write`,
  `/recipes/version/answer`, antiforgery) derive the swaps from the party's adapted view; an
  answer counts only for the key the page shows. Malformed keys and `-` ids are refused
  before any process starts.
- **Shown unless dropped, per household.** Only "stop using it" is stored, in
  `recipe-extras.json` (`RecipeExtras.Variants`, key → accepted; no entry means shown); sending a recipe to another household does not
  copy it. Only the household's own requests show as "being written" (ADR 0036).
- **The change list names ingredients without amount:** the written amount is for the
  recipe's servings; the scaled amount stands in the ingredient list right below.
- **Stale means removed** (ADR 0034 addendum): edits, re-imports and re-rating delete
  variants of changed text; the page then falls back to the derived view.

## Deliberate limits

- Variant texts are German (ADR 0008 step 2); in other languages the taken version shows
  German lines and steps.
- The shopping list still buys the derived substitutes, not the taken version: the list is
  built from the party's flags when a recipe is added, and following a version would need
  the household's answer and the variant in that path. A helper ingredient the version adds
  is therefore shown on the page but not bought. Follow-up idea, not built.
- Lines of the taken version are not marked "statt …" / "neu" yet, although each stored line
  carries `replaces`.
- No bulk writing at import: cost for recipes nobody cooks, and the swaps depend on the party.

## Rejected alternatives

- LLM at runtime: against ADR 0001 (cost, latency, no determinism).
- Key by trait names: two parties with different chosen substitutes would get the same text.
- Keep stale variants and hide them by hash at runtime: the runtime would compute ingest hashes.

## Tests and demo data

`WrittenVariantsTests`, `WrittenVariantStateTests`, `VariantAnswerTests`, `VariantJobTests`,
`RecipeVariantEndpointsTests`, `StoredVariantTests`; Python `test_write_variant.py`; phone E2E
`written-variant.fresh.spec.ts`. `seed_demo.py` writes one variant for the demo mash through
the real `write_variant` path with a static writer (no LLM in CI).
