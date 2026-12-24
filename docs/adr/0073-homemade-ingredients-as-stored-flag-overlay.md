# 0073. Homemade ingredients: a household's own recipe stands in for a line, merged at ingest

- Status: proposed
- Date: 2026-12-09

## Context
A household cooks some building blocks itself: vegetable stock without yeast extract, pesto
without cheese, a dough, a spice mix. Today every recipe line "Gemüsebouillon" or "Pesto" is
rated as the bought product (yeast extract for histamine, "may contain" nuts and milk for pesto),
so soups and pasta come out "Mit Anpassung" or "not sure" although the household's own version
fits everyone. Recipes live once in the shared `recipes.db` and join households by membership
(ADR 0036); per-person verdicts come from stored flags at runtime (ADR 0001). A link "this
line is our recipe X" is per household, but the flags of a recipe row are shared. Design:
[plans/base-recipes-fit.md](../plans/base-recipes-fit.md).

## Decision
1. **A link is per household and per ingredient, stored in `recipes.db`.** A new table
   `homemade_links` (`household_id`, `canonical_name`, `recipe_id`, `linked_at`; key
   household and canonical name): in this household, every line whose canonical name is
   `canonical_name` is the household's recipe `recipe_id`. Written only by the ingest (a job
   like an import, ADR 0011), because the startup re-rating (ADR 0019) needs the links without
   the web app. The linked recipe must be one the household has (ADR 0036).
2. **Merged at ingest into a per-household flag overlay.** A new table
   `recipe_homemade_flags` (`recipe_id`, `household_id`, `flags_json`, `flags_version`,
   `verdict`, `links_stamp`; key recipe and household) holds the flags of a recipe for a
   household that links at least one of its lines. Only recipes with a linked line get a row.
   The runtime reads the row in place of `recipes.flags_json` for that household, as it reads
   an own version first (`own:<household>` rows, features/our-version.md); `VerdictRule` is
   unchanged. An own version is rated with the household's links directly and needs no overlay.
3. **The merge rule is pure domain code, run by the ingest CLI.** For a linked line, the
   line's own flags from the knowledge base (load, "may contain", knowledge gaps) are dropped
   and replaced by the linked recipe's stored flags, each marked with `via` (the linked recipe's
   id) in `flags_json` (`flags_version` 8; a reader that ignores `via` rates the same).
   A carried flag is load-bearing only when the host line is load-bearing **and** the flag is
   load-bearing in the linked recipe; otherwise it keeps the linked recipe's substitute (the
   fix happens inside the homemade recipe). Amounts scale by the host line's amount over the
   linked recipe's yield when both convert (ml, l, g, kg, portions); otherwise the amount
   class is `unknown` (ADR 0028: nothing turns small by guessing). Links inside linked recipes
   resolve up to depth 3; a cycle between recipes drops the link and
   leaves the line as bought. A line that names the ingredient its own recipe stands for (yoghurt
   started with yoghurt) is bought in that recipe only; other recipes still follow the link.
4. **Freshness by stamp.** `links_stamp` hashes the household's links that the recipe uses and
   the `rules_stamp` and flags of each linked recipe. Setting or removing a link, saving or
   re-rating a linked recipe, and the startup re-rating rebuild the overlay rows whose stamp
   no longer matches, for that household only.

## Consequences
- One rating path: a homemade stock is rated by the same knowledge base and scorer as any
  recipe, and the "why" names the ingredient inside it ("Tomate in Unsere Gemüsebouillon").
- The list, the recipe page, the week plan, the shopping list and the API read one more
  optional row per recipe and household; older files without the tables read as "no links".
- Two schema additions and a `flags_version` bump in one PR (skill `change-schema`).
- Written variants keyed on the original's concerns (ADR 0034) may stop matching when a
  link removes a concern; the page then falls back to the per-line substitutes. Accepted.
- An architecture test that pages read the overlay only through the query interfaces is
  wanted; the automation cannot change `tests/DAOlicious.Architecture.Tests`, so it is listed
  for the maintainer in stage b.

## Rejected alternatives
- **Merging at runtime** (read the linked recipe's flags when a page renders): amount scaling
  and role rules are scoring, which ADR 0001 keeps out of the runtime; every list query would
  join and merge per row.
- **Rewriting the shared recipe row:** other households of the same recipe would see our
  stock in their rating.
- **An own version per linked recipe** (`own:<household>` rows): forks the text of every soup
  only to change how one line is rated, and stops following the original.
- **Links stored in the household folder** (`RecipeExtras`, ADR 0027): the startup re-rating
  runs in the ingest and must read them without the web app.
- **A link per recipe line only** (as recipe managers link sub-recipes): the household would
  link the same stock in every soup by hand; the per-ingredient link with a per-recipe
  exception (a later stage) covers both.
