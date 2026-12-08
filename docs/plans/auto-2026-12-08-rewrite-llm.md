# Plan: adapted steps and cooking times (wish 15c, `rewrite-llm`)

- Status: stage 1 built (storage, ingest job, reader); stage 2 (request, review, display) next
- Date: 2026-12-08
- Origin: automatic (developer agent), Marvin's wish 15c in `docs/automation/ideas.md`
- Builds on: [ADR 0034](../adr/0034-recipe-variants.md) (with its 15c addendum),
  [design 15a](auto-2026-12-08-rewrite-design.md), [15b](auto-2026-12-08-rewrite-deterministic.md)

## Problem and benefit

Stage 15b names the substitute in every line and step, but it cannot know that oat cream
thickens less than cream when baked, that lactose-free cheese melts differently or that a
gluten-free flour needs more liquid. The cook still has to know that. A variant written once
per recipe and set of substitutes, reviewed once by the household, turns "Yellow with
substitutes" into a recipe one can simply cook.

## Alternatives considered

- **LLM at runtime:** against ADR 0001 (cost, latency, no determinism). Rejected.
- **Write a variant for every recipe in bulk at import:** cost for recipes nobody cooks, and
  the substitutes depend on the party. Rejected: on request only (ADR 0034).
- **Key by trait or axis names** (as first sketched in ADR 0034): the runtime would have to
  name concerns from flags, and two parties with the same concern but different chosen
  substitutes would get the same text. Keyed by the swaps instead (addendum).
- **Keep stale variants and hide them at runtime by hash:** the runtime would need to compute
  the ingest's text hash. Re-rating removes them instead, the runtime only reads.

## Fit

- **Flow:** no new page, tab or setting. Stage 2 puts the request and the one-time review on
  the existing adapted switch of the recipe page (`RecipeAdaptSwitch`), as designed in 15a
  (`news-hint` card, "Passt so" / "Beim Original bleiben"); cooking mode, print, share and the
  list follow the switch as in 15b.
- **Concepts:** reuses the import job pattern (Python in the ingest strand, ADR 0011), the LLM
  plumbing of the translations (`llm_client.BudgetedClaude`, answer cache next to the DB, time
  budget, graceful fallback), the same source hash as the translations, the same rating
  pipeline (`_build_recipe_dict`, scorer) and re-rating (ADR 0019). The review answer goes to
  `recipe-extras.json` (ADR 0012), no new store.
- **Design system:** stage 1 has no UI. Stage 2 uses `news-hint`, `mark.adapted` and
  `.adapted__was` from 15b; "neu" next to a helper ingredient like "statt …".
- **Architecture:** ingest writes (`write_variant.py`, `llm_variant.py`), runtime reads
  (`SqliteRecipeQuery.Variants`, `StoredVariant`, default method on `IRecipeQuery`, so pages
  get it through the interface). Contract change: schema version 4 (ADR 0026).

## Design (stage 1, this PR)

- Table `recipe_variants` (key `recipe_id, base, concerns`): lines (each with `replaces`),
  steps, flags, changes (`kind`: ingredient, new_ingredient, step, time; `where`; `reason`),
  verdict, times, `flags_version`, `rules_stamp`, `source_hash`, `written_at`.
- `llm_variant.py`: prompt (swap exactly the given lines, change steps, amounts and times only
  where the substitute cooks differently, at most two helper ingredients, every change with a
  reason, no medical claims), JSON schema output, strict validation against the base
  (`parse_variant`), cache `llm-variant-cache.sqlite`, switch `DAOLICIOUS_VARIANTS=off`.
- `write_variant.py`: job `write_variant(db, recipe_id, {line: substitute})` returns
  `written`, `missing`, `off` or `failed`; rates the variant with the import pipeline; CLI
  `python -m daolicious_ingest.write_variant --recipe <id> --swap 1=Hafersahne`;
  `refresh_variants` (called by `rerate.py`) removes stale and re-rates old variants.
- C#: `StoredVariant` (lines with `Replaces`, changes, `Key`, `SwapKeyOf`, `On(original)` as
  a `RecipeDetail` for the same evaluation), `IRecipeQuery.Variants(id)`.

## Stage 2 (next PR, stacked)

1. Request: on the adapted switch, "Schritte und Zeiten anpassen lassen" (only with an API
   key, only for a Yellow recipe whose derived view exists and no variant for its swaps);
   POST runs the job in the background like the photo import, calm progress state.
2. Pick: a pure `WrittenVariants.Pick` in Data: the variant whose `SwapKey` equals the
   party's derived swaps and whose own flags evaluate Green or Yellow for the party.
3. Review once: card "Neue angepasste Fassung: einmal prüfen" with the listed changes and
   reasons; the answer in `recipe-extras.json` (`variants: { key: accepted | declined }`).
4. Show: an accepted variant is the adapted view (lines marked "statt …" / "neu", changed
   steps marked, times); cooking mode, print, share and list follow `?fassung` as in 15b.
5. Help, tour, changelog (`new`), E2E on the phone profile.

## Test strategy

- Python: `test_write_variant.py` (parsing and every rejection rule, cache key, writer
  switch, job outcomes, storage, staleness, re-rating, a failing re-rate keeps the row),
  `test_db_contract.py` (new table and fingerprint).
- C#: `StoredVariantTests` (no table on an old DB, reading, broken changes, `On`, key format
  shared with Python), `RecipeDbContractTests` (version 4).

## Risks

- An LLM answer that changes more than needed: strict validation rejects rewritten untouched
  lines and missing swaps; every change is listed; stage 2 shows it once for review and the
  original stays one tap away.
- Cost: one call per recipe and set of swaps, only on request, cached; nothing in bulk.
- Old DB on the volume: the table is created on the next ingest run; the reader returns no
  variants when it is missing.

## Acceptance criteria (stage 1)

- A requested variant is written, validated, rated and stored; a bad answer stores nothing.
- Re-rating removes variants of changed recipes and re-rates the rest under new rules.
- The app reads variants through `IRecipeQuery` and an old DB without the table still works.

## Out of scope

Stage 2 above; translations of variant texts (ADR 0008 step 2, later); our version (43).
