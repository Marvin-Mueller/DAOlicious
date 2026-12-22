# Our version of a recipe: a household base text next to the original

> How the feature works and why (wish 43, stages 43a to 43b stage 4). It refines decision 6
> of [ADR 0034](../adr/0034-recipe-variants.md) (household in the variant's base); this
> document keeps the lasting parts of the former plan `our-version.md` (formerly ADR 0062).
> Mock-up: [`docs/design/mockups/our-version.js`](../design/mockups/our-version.js).

## What it does

A household changes a recipe the way it really cooks it (less chili, a different side, an
extra step) and keeps that as "Unsere Fassung", with the original one tap away. Edits of a
text from elsewhere are no longer destructive, and a recipe another household also has can be
changed by each household for itself.

## How it works (numbered points are referenced from code)

1. **Stored as a variant row whose base names the household.** Our version is a row of
   `recipe_variants` with `base = 'own:<household id>'` and `concerns = ''`. Adapted variants
   written on top of it use the same base with their swaps as `concerns`; adapted variants of
   the original keep `base = 'original'`. The primary key stays `(recipe_id, base, concerns)`.
   One own version per household and recipe.
2. **Made from the edit page, for recipes from elsewhere.** For a recipe imported from a link,
   a portal, the extension or a social post, "Als unsere Fassung speichern" sends the draft
   with `source_kind: own`; `import_draft` hands it to `own_version.save`, which rates our
   version with the normal pipeline and leaves the recipe row untouched. Saving the original's
   text unchanged removes ours. The household's own texts (origin `photo`, `text`, `edited`,
   `generated`) are still edited in place (`OwnVersions.KeepsOriginal`).
3. **What our version may change.** Title, servings, times, ingredient lines and steps. Every
   line keeps `replaces` (the original line it stands for, -1 = new); the changes list comes
   from a line and step diff (no LLM), with reason `own` and the extra kinds
   `removed_ingredient` and `removed_step` (index in the original). Photos, notes, stars,
   favourite and plan entries stay with the recipe id. Our version's nutrition values come
   from the scorer at save; season masks, step pictures, techniques and step tags of the
   original stay only while no line (season) or step changed (`OwnVersions.Apply`).
4. **One switch, three texts at most.** With an own version, `OwnVersionRecipeQuery.GetById`
   returns it, so the list row (title untranslated, verdict and scores from our version's own
   flags and values, `SqliteRecipeQuery.OwnRows.cs`), the recipe page, cooking mode, print,
   share, the week plan, the shopping list and the diary all follow it; `GetOriginal` reads
   the original. The switch reads "Original · Unsere" when our version needs no substitutes
   for the party, "Unsere · Angepasst" when it does, with a summary line and a quiet "Original
   ansehen" link; `?version=original|unsere` picks a text. Without an own version nothing
   changes.
5. **The original changes: keep ours, say so.** A re-import never removes an own version or
   what stands on it; it removes adapted variants of the original's changed text, as before.
   The summary line adds "Das Original wurde seither geändert." when the own row's
   `source_hash` differs from `recipes.source_hash` (two stored strings, ADR 0001).
6. **Going back.** "Unsere Fassung löschen" (with confirmation) is a runtime command like
   deleting a recipe (`IRecipeCommands.DeleteOwnVersion`, ADR 0013): it removes the own row
   and the adapted variants on top of it. A household that lets go of a recipe takes its own
   version along. Where the household makes ingredients itself (ADR 0073), a job
   then rates the recipes that use this one again.
7. **Words.** "Unsere Fassung" / "Unsere" (de), "Our version" / "Ours" (en), "Nuestra
   versión" / "Nuestra" (es). Never "Kopie", "Variante" or "Version" in the UI.
8. **Written versions on top of ours.** The adapted view of a recipe with our version is
   derived from our lines, so its swap key names our line numbers. `WrittenVariants.BaseOf`
   says which base the page's view stands on, `WrittenVariants.Pick` and
   `WrittenVariantState` only take variants and requests on that base, and the request job
   carries it (`ImportJob.VariantBase`, `write_variant --base own:<household>`), so the
   written version adapts our text, never the original's with the same key. It is rated on
   our lines and stays when the original changes; saving our version again drops it.
9. **Export and restore.** The data export lists our version next to the original
   (`recipes.json` field `ours`: title, servings, times, lines, steps). A restore queues the
   recipe's import first and then saves `ours` again as our version (`QueueOurs`); the queue
   runs one job after the other, so the original is there first. If the original changed
   since the export, our version is diffed against the new text.
10. **Keep what we cooked.** When the person cooked the adapted view of a recipe from elsewhere,
   the cooking mode's last screen offers one quiet link, "Mit Ersatz als unsere Fassung behalten" ("… in unsere Fassung übernehmen" once there is one). It opens the edit page with
   `?with=ersatz`, which fills the form with the party's substitutes in place: the line names the
   substitute instead of the original, a step names it with the step note the cooking mode showed
   ("(Menge × 0,5)", `AdaptedDraftText`), always in German like the form. Nothing is stored until
   the person saves; saving then works as in point 2. Not offered for the household's own texts
   (they would be overwritten), for a written version (it already is a text of its own) or when
   the person cooked a text as written.

## Households

`Variants(recipeId)` returns the `original` rows and the request household's `own:<id>` rows
only; another household's version is never read (ADR 0036).

## Rejected alternatives

- **A copy as a new recipe row:** doubles the list, favourites, plan, diary and stars, and the
  two drift apart (ADR 0034 rejected the same for adapted texts).
- **Editing in place, original only in a history:** loses the original for every other
  household of the shared row and for "refresh from source".
- **A new table `recipe_own_versions`:** a second shape for what a variant row already holds.
- **Household id as a new key column:** the primary key cannot change (data contract); the
  base string carries it.
- **Deleting our version when the original changes:** throws away household work.

## Limits

- One own version per household and recipe; no sharing with another household (17e may build
  on it), no translation (shown as written).
- A restore whose original import fails leaves `ours` unsaved (the job fails quietly; the
  export still holds the text).
