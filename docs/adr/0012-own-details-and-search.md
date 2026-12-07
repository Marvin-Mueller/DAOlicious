# 0012. Own details on the recipe next to the DB, search and filters at runtime

- Status: accepted
- Date: 2026-12-07

## Context
Recipe management is growing: favourites, search, filters and sorting, then own
tags, notes, own photos, videos and delete with undo
([plan](../plans/recipe-management.md)). These details belong to the household, not to the
recipe from the source. The ingest writes `recipes.db` with `INSERT OR REPLACE`; every
"re-rate" replaces the whole row.

## Decision
1. **Own details live in `recipe-extras.json`** next to `profiles.json` (like people,
   groups and shopping list), one entry per recipe ID (`RecipeExtrasStore`). Empty
   entries are removed. Re-rating, editing via the ingest and restores
   of the DB leave them untouched. Large files (own photos) go into a folder
   next to it, the file only holds references.
2. **Search, filters and sorting run at runtime in memory** over the fields read
   (title, ingredient names, total time, rating, favourite) and the own details
   (note and categories count as search terms). That is a comparison
   per recipe like the rating per person (ADR 0001): no index, no network, no LLM,
   same input gives the same result. With a few hundred recipes this stays below
   one millisecond per request.
3. **Fault tolerance** (`RecipeSearch` in `DAOlicious.Data`): every search word must match a word
   of the recipe, as a whole word, word start, word part ("tomate" in
   "Kirschtomaten") or with a small typo (Damerau-Levenshtein 1, from 8
   characters 2). Upper/lower case, accents and umlaut spellings ("Käse", "Kaese", "Kase")
   count the same. Title matches count double.
4. **The state of the list is in the URL** (`q`, `showRed`, `zeit`, `favoriten`,
   `kategorie`, `sort`):
   shareable, Back works, usable without JavaScript. With JavaScript the field searches
   while typing and replaces the history entry as it does so.

5. **Categories** (stage 2): at import the ingest suggests fixed keys
   (`categorize.py`: title words, schema.org `recipeCategory`/`keywords`, filling
   main ingredient → main course) and stores them in the column `tags_json`; older rows
   are filled in by `create_schema` at the next import. If the household changes them, its
   selection (fixed keys and own words) replaces the suggestion entirely and lives in
   `recipe-extras.json` (`Tags`, null = the suggestion applies). The keys are
   translated in the app (`Tag.*`), own words stay as they are written. A test keeps the
   list in Python and C# the same. `first_ingested_at` is kept on re-rating
   and drives "Newest first".

6. **Own photos and videos** (stage 3): photos are files in `recipe-photos/`
   next to the DB, named with a random ID (`<32 hex>.jpg|png|webp`), `recipe-extras.json`
   only holds the names. The browser downscales to at most 1600 px before uploading
   (JPEG); the server only checks type (by the first bytes), size (4 MB), count (12 per
   recipe) and total space (300 MB), so the 1 GB volume (cost cap) never fills up.
   Served under `/rezept/foto/<name>` behind the site password (`nosniff`). The
   daily backup (GitHub artifact, 500 MB storage in the free plan) only includes them with
   `?bilder=1`; they are protected by the daily Fly volume snapshots. Videos are only links; YouTube
   (youtube-nocookie) and Vimeo (dnt) are embedded, but only load after a tap
   (iframe in a closed `<details>`), other sites stay links.

## Consequences
- Multilingual search: as soon as the ingest stores translated titles and ingredients
  (table `recipe_translations`, ADR 0008 step 2), they are added as further search terms;
  the search itself does not change.
- The backup (`/ops/backup`, ADR 0009) contains `recipe-extras.json` and
  `shopping-list.json`; `deploy/restore-data.sh` restores both.
- If a recipe ID is deleted, its entry must be deleted with it (comes with
  deleting).

## Rejected alternatives
- **Columns in `recipes.db`:** would be lost on every re-rate or would need
  merge logic in the ingest; the DB stays the ingest result.
- **SQLite full-text search (FTS5):** needs a schema change and triggers, cannot handle
  typos and only pays off with tens of thousands of recipes.
- **Search in the browser (load all recipes, filter in JS):** duplicate logic in JS, hard
  to test, more data onto the phone.
