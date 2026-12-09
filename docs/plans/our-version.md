# Our version of a recipe: a household base text next to the original

> Feature design, formerly ADR 0062 (2026-12-08). Open stages are in [`ideas.md`](../automation/ideas.md); once the feature is live, this plan is deleted and what lasts moves to `docs/features/`.

## Context
Wish 43 ([big-directions.md](../plans/big-directions.md#43-our-version-of-a-recipe)): a
household changes a recipe the way it really cooks it (less chili, a different side, an extra
step) and keeps that as "our version", with the original one tap away. Plan:
[our-version.md](our-version.md).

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

## Design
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

## Design stage plan

From the design stage (Our version of a recipe (design, wish 43a)).

Status: designed · 2026-12-08 · origin: automatic (developer agent, wish 43a)
Decision: [plans/our-version.md](#design) (refines ADR 0034
decision 6). Mock-up: [`docs/design/mockups/our-version.js`](../design/mockups/our-version.js).
Builds: 43b `our-version` ([ideas.md](../automation/ideas.md)).

### Problem and benefit
A household rarely cooks a recipe exactly as written: less chili, rice instead of couscous,
an extra step it learned. Today "Bearbeiten" overwrites the recipe in place: the original is
gone, "Neu bewerten" from the source is hidden, and a recipe another household also has
cannot be edited at all (ADR 0036). "Unsere Fassung" keeps the household's text next to the
original: cooked, planned, shopped and rated as the household cooks it, with the original one
tap away.

Benefit: edits stop being destructive, shared recipes become editable per household (an open
17c point), and the rating follows the text that is really cooked.

### Alternatives considered
- **A copy as a new recipe:** doubles list, favourites, plan, diary and stars; rejected in ADR
  0034 already for adapted texts.
- **History of edits, original in a history view:** still overwrites the shared row for every
  other household and for "refresh from source".
- **A table of its own:** the same shape as a variant row (lines with `replaces`, flags, times,
  changes); a second reader and rating path.
- **A household id column in the key:** the primary key of `recipe_variants` cannot change
  (data contract); the base string `own:<household>` carries it.
- **Drop our version when the original changes:** throws away household work; a note is
  enough.

### Fit (developer.md 4b)
- **Flow and navigation:** no new page, tab or setting. Made where editing already happens
  (`/recipe/{id}/bearbeiten`, the save button and one hint change for imported recipes);
  shown through the switch the recipe page already has ("Original · Angepasst", ADR 0034),
  which gains "Unsere" as a segment; going back is one action in the recipe's existing
  actions ("Unsere Fassung löschen", with confirmation).
- **Concepts:** reuses the variant model (ADR 0034: lines with `replaces`, changes, flags,
  times, the `?fassung=` parameter that cooking mode, print, share and the shopping list
  follow), the edit form (ADR 0011) and household membership (ADR 0036). New is only the word
  "Unsere (Fassung)" next to "Original" and "Angepasst"; "Fassung" is already the switch's
  label. No second notion of "version".
- **Design system:** the segmented control `.segmented--fill`, `.hint` with a quiet link,
  the edit form's footer and the existing `mark.adapted` marks for changed text. No new
  component or token.
- **Code architecture:** the ingest writes the own row (`import_draft --own-version`), the
  runtime only reads it (ADR 0001). The readers (`SqliteRecipeQuery`, `Variants`) take the
  household's own row first; the per-household rule of ADR 0036 applies to `own:<id>` rows.
  No logic in pages: which text shows is one pure choice next to `AdaptedRecipe`.

### Design

#### UI
- **Edit page, imported recipe** (origin `web`, portal, extension, `social`): hint above the
  buttons "Das Original bleibt erhalten und ist auf der Rezeptseite einen Tipp entfernt.",
  button "Als unsere Fassung speichern". With an own version already there, the form opens
  with our version's text and the button reads "Unsere Fassung speichern". Own texts
  (`photo`, `text`, `edited`, `generated`) keep today's "Speichern und bewerten".
- **Recipe page switch** (mock-up states `switch`, `changed`):
  - no own version: unchanged;
  - own version, no substitutes needed for the party: "Original · Unsere" (default Unsere),
    summary "Unsere Fassung: 2 Zutaten und 1 Schritt geändert.";
  - own version with substitutes: "Unsere · Angepasst" (default Angepasst), summary
    "Unsere Fassung: 2 Zutaten und 1 Schritt geändert. Für Standard: 1 Zutat ersetzt.
    Original ansehen";
  - original changed since: the summary adds "Das Original wurde seither geändert." before
    the one link.
- **Recipe actions:** "Unsere Fassung löschen" (destructive, confirmation sheet like delete).
- **List row:** our title and verdict from our version's flags for the party; no badge (the
  household knows its recipes; the recipe page says it).
- Texts in de, en, es, gsw-zh, gsw-be (43b): `Recipe.Adapt.Ours`, `Recipe.Adapt.OursSummary`,
  `Recipe.Adapt.OriginalChanged`, `Recipe.Adapt.ShowOriginal`, `Edit.SaveOurs`,
  `Edit.SaveOurs.Hint`, `Recipe.DeleteOurs` and its confirmation, a help answer "Was ist
  „Unsere Fassung“?" and a tour step on the switch.

#### Data (43b, one schema bump)
- `recipe_variants` rows with `base = 'own:<household>'`, `concerns = ''`; adapted variants on
  top use the same base with their swaps.
- New nullable columns `recipe_variants.title` (NULL = base title) and
  `recipe_variants.nutrition_json` (NULL = not computed; the page then shows the original's
  values with "Nährwerte vom Original").
- `upsert_recipe` keeps `own:*` rows when the original's text changes and only drops adapted
  variants of the changed base; `rerate.py` re-rates `own:*` rows from their lines. Purge of a
  household drops its `own:<id>` rows; export and backup carry them with the DB.

### Architecture
- Ingest: `import_draft --own-version --household <id>` rates lines with the normal pipeline,
  derives the changes list from a line and step diff against the original (no LLM: the
  household wrote the text), stores `source_hash` of the original.
- Runtime: reads only; picks the base (own row of the request's household, else the original),
  then the adapted view on top (ADR 0034 decision 2); compares two stored hashes for the
  "changed since" line. No LLM, no network, no knowledge-base lookup. The verdict for a list
  row comes from the own row's stored flags through `VerdictRule`, like any variant.
- Households: `Variants(recipeId)` returns `original` rows and the request household's
  `own:<id>` rows only (architecture test in 43b lists it under "Known limits" if the
  protected test project cannot change).

### Test strategy (43b)
- Python: own row written, original untouched; changes list from the diff; re-import keeps
  own rows and drops adapted variants of the changed text; re-rating re-rates own rows;
  another household's edit does not touch the first one's row; contract and fingerprint.
- C#: base choice (own first, request household only), switch states, `?fassung=unsere` and
  `original` in cooking mode, print, share and the shopping list, list title and verdict from
  the own row, "changed since" from the hashes.
- E2E (phone, fresh household): edit an imported demo recipe, save as our version, the switch
  shows "Unsere", "Original ansehen" shows the original, delete with confirmation brings the
  original back; no console error.

### Risks
- **Confusion between three texts:** at most two segments are ever shown; the third is a link.
- **Shared DB growth:** one row per household and edited recipe, small.
- **Older app image (rollback):** an old reader ignores `own:*` rows only if it filters by
  base; today's reader matches variants by swaps key, and an own row has an empty key, which
  no adapted view produces, so it is never picked by mistake (checked in 43b with a test).

### Acceptance criteria (for 43b)
- Editing an imported recipe keeps the original and shows our version by default, everywhere
  the recipe's text appears; the original is one tap away.
- Another household with the same recipe sees only its own text.
- A changed original never removes our version and says so once.
- Deleting our version brings back the original after a confirmation.

### Out of scope
- Sharing our version with another household (17e may build on it).
- Translating our version (shown as written).
- Several own versions per household.

### Ideas for later
- "Unsere Fassung" from the cooking mode's end: "Did you change something? Save it as our
  version" with the step notes taken over.
- Show what our version changed in a compact diff view next to the original.

## Build stages (43b)

| Stage | What | State |
|---|---|---|
| 1 | Data and ingest: schema 11 (`recipe_variants.title`, `nutrition_json`, `servings`), `variant_store.py` (table, keep `own:*` rows on re-import), `own_version.py` (save from the edit form's draft with a line and step diff, delete), re-rating own rows from their lines; readers: `Variants` returns `original` rows and the request household's `own:<id>` only, `StoredVariant.On` takes our title, servings and values, `WrittenVariants.Pick` never picks rows on an own base; a household that lets go of a recipe takes its own version along | done (#366) |
| 2 | Web: the household's base text everywhere (`OwnVersionRecipeQuery`: `GetById` returns our version, `GetOriginal` the original), edit page "Als unsere Fassung speichern" for recipes from elsewhere (draft `source_kind: own`, which `import_draft` hands to `own_version save`; saving the original's text unchanged removes ours), the switch "Original · Unsere" / "Unsere · Angepasst" with summary and "Original ansehen", `?fassung=unsere\|original` through cooking mode, print, share, the shopping list and the pantry, "Unsere Fassung löschen" with confirmation (a runtime command like delete, ADR 0013), help answer, News spot on "Bearbeiten", texts in five locales, changelog, feature map, README line, phone E2E | done (#407) |
| 3 | List row title and verdict from our version (`SqliteRecipeQuery.OwnRows.cs`: the household's own row on top of the cached list row, its lines for search, tastes and diets, its values for the scores), "Das Original wurde seither geändert." (schema 12: `recipes.source_hash` stored at ingest and backfilled, compared with the own row's hash), our version next to the original in the data export (`recipes.json` field `ours`) | this PR |
| 4 | Written variants on top of our version (`write_variant` on `own:<id>`, `WrittenVariants.Pick` by base); a restore that brings our version back from `ours` | open |

Notes for stage 4 (from stage 3):
- A restore re-imports a recipe from its link and does not bring our version back yet; the export
  carries it as `ours` (title, servings, times, lines, steps), enough to save it again from the edit page.
- The list shows our own title untranslated in every UI language (`HasOwnTitle`); a list row's
  scores come only from our version's own values (scores index the flags they were computed with).

Notes for stage 3 (from stage 2):
- Our version's nutrition values come from the scorer at save (`nutrition_json`); season masks,
  step pictures, techniques and step tags of the original stay only while no line (season) or
  step changed (`OwnVersions.Apply`).
- Deleting our version is a runtime command (`IRecipeCommands.DeleteOwnVersion`), not an ingest
  job: it rates nothing, like deleting a recipe (ADR 0013).

Notes for stage 2:
- Changes of an own version carry the reason `own` (worded by the app) and two extra kinds,
  `removed_ingredient` and `removed_step`, whose `where` is the index in the original.
- Adapted variants on top of our version (`base = own:<id>`, non-empty swaps) are dropped
  whenever our version is saved again; nothing writes them yet (`write_variant` writes on
  `original` only). `WrittenVariants.Pick` ignores them until stage 2 adapts on top of ours.
- "Changed since": compare the own row's `SourceHash` with the hash of the recipe's current
  text. The runtime has no hash of the recipe row; stage 2 either stores the original's hash
  on the recipe row at ingest or compares the own row's lines with `replaces` against the
  original's lines (no network, ADR 0001 holds).
