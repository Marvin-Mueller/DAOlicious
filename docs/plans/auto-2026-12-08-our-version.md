# Our version of a recipe (wish 43b)

Status: planned, build not started · 2026-12-08 · origin: automatic (developer agent), wish
43b (`our-version`). Design, fit, UI, texts, test strategy and acceptance criteria:
[auto-2026-12-08-our-version-design.md](auto-2026-12-08-our-version-design.md) and
[ADR 0062](../adr/0062-our-version-as-a-household-base-variant.md). This file adds only the
build order and the code points found while reserving.

## Build order (stages inside this PR, or stacked if it grows past one review)
1. **Schema (one bump).** `recipe_variants.title TEXT` and `recipe_variants.nutrition_json
   TEXT`, both nullable, `ALTER TABLE` migration next to `techniques_json` in `write_db.py`.
   Version: the next free one. On 2026-12-08 13:20 UTC #346 (kids-help-steps) and #358
   (step-media) both claim schema 9; take the number after whichever merges, re-check
   `data/recipes-db-contract.json` on master and open PRs right before pushing. Contract,
   `SCHEMA_VERSION`, `RecipeDbSchema.KnownVersion`, fingerprint in `RELEASED_FINGERPRINTS`.
2. **Keep own rows when the original changes.** `write_db.upsert_recipe` deletes variants
   whose `source_hash` differs: add `AND base NOT LIKE 'own:%'`.
   `write_variant.stale_variants` must skip `own:*` rows (ADR 0062 decision 5: keep, show
   "changed since"), and `refresh_variants` must re-rate `own:*` rows from their **stored**
   lines (they are not "base + swaps"); adapted rows with `base = own:<id>` are stale when
   our version's own text changes.
3. **Write our version.** `import_draft --own-version --household <id>`: rate the draft's
   lines with the normal pipeline, `replaces` and `changes_json` from a line and step diff
   against the original (no LLM), `source_hash` of the original, `title` only when it
   differs. Python tests per design.
4. **Read.** `SqliteRecipeQuery`: `Variants(recipeId)` returns `original` rows and the
   request household's `own:<id>` only; list and detail take the own row first (title,
   flags, lines, steps, times); old DBs without the columns read NULL
   (`pragma_table_info`). C# tests with and without the columns, and that an own row (empty
   swaps key) is never picked as an adapted view.
5. **Web.** Edit page save button and hint for imported recipes; switch "Original · Unsere"
   / "Unsere · Angepasst" with summary, "Original ansehen" and "changed since";
   `?fassung=unsere|original` through cooking mode, print, share and the shopping list;
   "Unsere Fassung löschen" with confirmation (ingest job); help answer, tour step, texts in
   five locales, changelog fragment, feature map, README line, phone E2E in the fresh
   household.

## Out of scope
As in the design: sharing our version, translating it, several own versions per household.
