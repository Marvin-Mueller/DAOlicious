# 0062. Our version of a recipe: a household base text next to the original

- Status: accepted
- Date: 2026-12-08

## Context
Wish 43 ([big-directions.md](../plans/big-directions.md#43-our-version-of-a-recipe)): a
household changes a recipe the way it really cooks it (less chili, a different side, an extra
step) and keeps that as "our version", with the original one tap away. Plan:
[auto-2026-12-08-our-version-design.md](../plans/auto-2026-12-08-our-version-design.md).

What exists today:
- **Editing (#63, ADR 0011):** `/recipe/{id}/bearbeiten` reuses the import draft form; the
  ingest (`import_draft`) overwrites the recipe row in place, sets `origin = edited` and
  re-rates it. The original text is gone, and "Neu bewerten" from the source is hidden.
- **Households (ADR 0036):** recipes live in one shared `recipes.db`, a household sees its
  rows through `recipe_households`. Editing a recipe that another household has too is
  refused (`SharedRecipeError`); "a copy per household" is open for 17c.
- **Variants (ADR 0034):** `recipe_variants` with key `(recipe_id, base, concerns)`, its own
  lines (each with `replaces`), steps, times, flags and changes, rated by the ingest; a switch
  "Original · Angepasst" on the recipe page that cooking mode, print, share and the shopping
  list follow (`?fassung=`). Decision 6 there sketched our version as a variant with
  `base = original` and empty `concerns`, adapted views on top with `base = own`. That key has
  no household, so two households keeping their own version of the same shared recipe would
  overwrite each other.

Open questions: how our version is keyed per household, how it is made, what the switch
shows, which text the list, plan, diary and shopping list use, what happens when the original
changes, and how a household goes back.

## Decision
1. **Stored as a variant row whose base names the household.** Our version is a row of
   `recipe_variants` with `base = 'own:<household id>'` and `concerns = ''` ("the base text
   itself, nothing resolved"). Adapted variants written on top of it (15c) use the same
   `base` with their swaps as `concerns`; adapted variants of the original keep
   `base = 'original'`. This refines ADR 0034 decision 6 (household in the key) without a new
   table or a key change: the primary key stays `(recipe_id, base, concerns)`. One own version
   per household and recipe.
2. **Made from the edit page, for recipes from elsewhere.** The edit form stays the one form.
   For a recipe imported from a link, a portal, the extension or a social post (a text from
   elsewhere), "Speichern" becomes "Als unsere Fassung speichern": the ingest
   (`import_draft --own-version --household <id>`) writes the own variant row, rates its lines
   with the same pipeline as a recipe (flags, roles, verdict, techniques), and leaves the
   recipe row untouched. The household's own texts (origin `photo`, `text`, `edited`,
   `generated`: typed, photographed or drafted and checked by the household) are still edited
   in place: there is no original to protect. This
   also answers the open 17c point: a shared recipe is no longer refused, each household
   edits into its own version.
3. **What our version may change.** Title (new nullable column
   `recipe_variants.title`, NULL = the base's title), servings, times, ingredient lines and
   steps. Every line keeps `replaces` (the original line it stands for, -1 = new); the ingest
   derives the changes list from a line and step diff (no LLM: the household wrote the text),
   so the page can mark what differs from the original, as for adapted texts. Photos, notes,
   stars, "Vertragen?", favourite and plan entries stay with the recipe id: they belong to the
   dish, not to a text.
4. **One switch, three texts at most.** With an own version, the household's base is "Unsere"
   everywhere: the list row (title and verdict from our version's flags for the party), the
   recipe page, cooking mode, print, share, the week plan, the shopping list and the diary
   (nutrition from our version once 43b computes it, until then the original's values with
   the note "Nährwerte vom Original"). The recipe page switch reads:
   - our version needs no substitutes for the party: "Original · Unsere" (default Unsere);
   - our version needs substitutes: "Unsere · Angepasst" (default Angepasst, adapted on top
     of our version: derived at runtime, or a written variant with `base = own:<id>`); the
     summary line below names both ("Unsere Fassung: 2 Zutaten und 1 Schritt geändert. Für
     Standard: 1 Zutat ersetzt.") and ends with a quiet "Original ansehen" link.
   Without an own version nothing changes ("Original · Angepasst" as today). Mock-up:
   [`docs/design/mockups/our-version.js`](../design/mockups/our-version.js).
   The query parameter grows one value: `?fassung=original|unsere`, absent = the best text
   (adapted if any, else ours). Same URL, same text, also for print and share.
5. **The original changes: keep ours, say so.** A re-import or "refresh all" that changes the
   original's text never removes an own version (it is household work, unlike written
   variants, which are regenerated on request). It does remove adapted variants written on
   top of the changed text, as today. Our version keeps the `source_hash` of the original it
   was made from; when it differs from the recipe's current hash, the switch's summary line adds
   "Das Original wurde seither geändert." before its one "Original ansehen" link. The runtime compares
   two stored strings: no lookup, no network (ADR 0001 holds). Re-rating (ADR 0019) re-rates
   own versions from their stored lines like any variant.
6. **Going back.** "Unsere Fassung löschen" in the recipe's actions, with a confirmation,
   removes the own row (and adapted variants on top of it) through an ingest job; the
   original shows again. Export and backup include own versions (they are rows of the
   household's recipes in the shared DB); a household purge removes its own rows.
7. **Words.** "Unsere Fassung" / "Unsere" in the switch (de), "Our version" / "Ours" (en),
   "Nuestra versión" / "Nuestra" (es). Never "Kopie", "Variante" or "Version" in the UI: the
   switch already says "Fassung".

## Consequences
- 43b: an `own:<household>` base in `write_db` and the readers, `--own-version` in
  `import_draft`, the nullable `title` column (and a nullable `nutrition_json` for our
  version's values) in one schema bump with the contract, the list and detail readers taking
  the household's own row first, the switch with three states, "Original ansehen", the
  "changed since" line, delete with confirmation, help, tour step, E2E on the phone.
- The 17b reader rule holds: `Variants(recipeId)` returns only `original` rows and the
  request household's `own:<id>` rows; another household's version is never read.
- 17e (share vetted recipes) can later send our version as the receiver's own version of the
  same recipe; not decided here.
- Translations: our version is shown as the household wrote it (no translation job); the
  rest of the page follows the UI language as today.

## Rejected alternatives
- **A copy as a new recipe row:** doubles the list, favourites, plan, diary and stars, and the
  two drift apart (ADR 0034 rejected the same for adapted texts).
- **Editing in place, original only in a history:** loses the original for every other
  household of the shared row and for "refresh from source".
- **A new table `recipe_own_versions`:** a second shape for the same thing a variant row
  already holds (lines with `replaces`, flags, times, changes); the readers and the rating
  pipeline would grow a second path.
- **Household id as a new key column:** the primary key cannot change (data contract: never
  recreate a table); the base string carries it without a migration.
- **Deleting our version when the original changes:** throws away the household's work; a
  note is enough.
