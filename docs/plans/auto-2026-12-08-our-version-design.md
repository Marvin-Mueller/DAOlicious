# Our version of a recipe (design, wish 43a)

Status: designed · 2026-12-08 · origin: automatic (developer agent, wish 43a)
Decision: [ADR 0062](../adr/0062-our-version-as-a-household-base-variant.md) (refines ADR 0034
decision 6). Mock-up: [`docs/design/mockups/our-version.js`](../design/mockups/our-version.js).
Builds: 43b `our-version` ([ideas.md](../automation/ideas.md)).

## Problem and benefit
A household rarely cooks a recipe exactly as written: less chili, rice instead of couscous,
an extra step it learned. Today "Bearbeiten" overwrites the recipe in place: the original is
gone, "Neu bewerten" from the source is hidden, and a recipe another household also has
cannot be edited at all (ADR 0036). "Unsere Fassung" keeps the household's text next to the
original: cooked, planned, shopped and rated as the household cooks it, with the original one
tap away.

Benefit: edits stop being destructive, shared recipes become editable per household (an open
17c point), and the rating follows the text that is really cooked.

## Alternatives considered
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

## Fit (developer.md 4b)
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

## Design

### UI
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

### Data (43b, one schema bump)
- `recipe_variants` rows with `base = 'own:<household>'`, `concerns = ''`; adapted variants on
  top use the same base with their swaps.
- New nullable columns `recipe_variants.title` (NULL = base title) and
  `recipe_variants.nutrition_json` (NULL = not computed; the page then shows the original's
  values with "Nährwerte vom Original").
- `upsert_recipe` keeps `own:*` rows when the original's text changes and only drops adapted
  variants of the changed base; `rerate.py` re-rates `own:*` rows from their lines. Purge of a
  household drops its `own:<id>` rows; export and backup carry them with the DB.

## Architecture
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

## Test strategy (43b)
- Python: own row written, original untouched; changes list from the diff; re-import keeps
  own rows and drops adapted variants of the changed text; re-rating re-rates own rows;
  another household's edit does not touch the first one's row; contract and fingerprint.
- C#: base choice (own first, request household only), switch states, `?fassung=unsere` and
  `original` in cooking mode, print, share and the shopping list, list title and verdict from
  the own row, "changed since" from the hashes.
- E2E (phone, fresh household): edit an imported demo recipe, save as our version, the switch
  shows "Unsere", "Original ansehen" shows the original, delete with confirmation brings the
  original back; no console error.

## Risks
- **Confusion between three texts:** at most two segments are ever shown; the third is a link.
- **Shared DB growth:** one row per household and edited recipe, small.
- **Older app image (rollback):** an old reader ignores `own:*` rows only if it filters by
  base; today's reader matches variants by swaps key, and an own row has an empty key, which
  no adapted view produces, so it is never picked by mistake (checked in 43b with a test).

## Acceptance criteria (for 43b)
- Editing an imported recipe keeps the original and shows our version by default, everywhere
  the recipe's text appears; the original is one tap away.
- Another household with the same recipe sees only its own text.
- A changed original never removes our version and says so once.
- Deleting our version brings back the original after a confirmation.

## Out of scope
- Sharing our version with another household (17e may build on it).
- Translating our version (shown as written).
- Several own versions per household.

## Ideas for later
- "Unsere Fassung" from the cooking mode's end: "Did you change something? Save it as our
  version" with the step notes taken over.
- Show what our version changed in a compact diff view next to the original.
