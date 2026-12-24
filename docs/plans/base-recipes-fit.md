# Homemade ingredients: our own recipes inside other recipes

- Status: plan (design stage `base-recipes-fit`), 2026-12-09, automatic (core track: how
  sure a verdict is, better substitutes)
- Decision: [ADR 0073](../adr/0073-homemade-ingredients-as-stored-flag-overlay.md)
- Extends: [ADR 0036](../adr/0036-households-as-tenants.md) (per-household data in the shared
  DB), [ADR 0019](../adr/0019-re-rating-after-updates.md) (re-rating),
  [ADR 0028](../adr/0028-dose-class-per-flag.md) (amount class), [features/our-version.md](../features/our-version.md)
  (per-household rows read first)
- Mock-up: [`docs/design/mockups/homemade.js`](../design/mockups/homemade.js) (states `swap`,
  `line`, `mark`)

## Stages

| Stage | Slug | What | State |
|---|---|---|---|
| a | `base-recipes-fit` | This plan, ADR 0073, mock-up | this PR |
| b | `homemade-links` | Ingest: tables `homemade_links` and `recipe_homemade_flags` (schema 18), merge rule in the C# domain (`HomemadeMerge`), `via` in `flags_json` (flags version 9), `homemade.py` link, unlink and rebuild (also on every start), runtime reads the overlay for the household (list, recipe page, plan, API) | done |
| c | `homemade-ui` | "Selbst gemacht für …" sheet on the homemade recipe (job kind `Homemade` for `homemade.py link`/`unlink`, "Wird neu bewertet …" while it runs), the quiet line link, "Why?" text with "in …", help entry, e2e test | done |
| c2 | `homemade-swap-group` | The "Selbst gemacht" group in the substitute sheet ("Bei uns immer selbst gemacht"; in the "Why?" sheet when a line has no substitute), "Kommt in 9 eurer Rezepte vor" from the stored lines, yield in ml/g from the recipe text (`homemade_yield.py`), rebuild after saving or importing a recipe (a job of its own, `homemade.py refresh`, so it never eats into the save's time limit), own versions rated in place with the household's links (`homemade_own.py`), the dot of a linked line from its carried flags | done |
| d | `homemade-shop-cook` | Shopping list and cooking mode follow the link (below); per-recipe exception "Hier gekaufte nehmen"; per-line matching of the shopping list skips flags with `via`, which keep the homemade recipe's canonical names (line marks, the adapted view and "take one portion out" do already); "Darauf achten" in cooking mode names the own recipe a carried flag sits in, as the "Why?" sheet does | open, after c2 |
| e | `homemade-nutrition` | Nutrition of a linked line from the homemade recipe's stored values, scaled like the flags | idea, after b |

## Problem and benefit
Many households with histamine or lactose trouble cook building blocks themselves because the
bought ones do not fit: stock without yeast extract, pesto without aged cheese, a spice mix
without additives, a dough with lactose-free butter. The app rates every "Gemüsebouillon" or
"Pesto" line as the bought product: yeast extract makes a soup "Mit Anpassung", pesto carries
"may contain" nuts and milk, so the verdict is less sure than it needs to be and the swap the
app suggests ("Bouillon ohne Hefeextrakt, Etikett prüfen") is something this household never
buys. Recipe managers (Paprika, Mela) let a line link to another recipe, but only as a
shortcut to the text; none rates through it.

Benefit: verdicts follow what this household really cooks. A soup with homemade stock is
"Passt" with a reason the household can check ("Gemüsebouillon: selbst gemacht, Unsere
Gemüsebouillon"), "may contain" doubts disappear where the household knows the contents, and a
problem inside the homemade recipe still shows, named where it sits ("Tomate in Unsere
Gemüsebouillon").

## Alternatives considered
- **Merge at runtime:** scoring work (amount scaling, roles) on the read path; ADR 0001 (ADR
  0073, rejected alternatives).
- **Link per line only, as Paprika and Mela do:** the household links the same stock in every
  soup by hand and forgets new imports. A link per ingredient with a per-recipe exception
  (stage d) covers both.
- **A "basics" pantry entry with a free text of contents** (no recipe): a second way to describe
  ingredients that the knowledge base cannot rate, and no amounts.
- **Our version of every soup** (features/our-version.md): forks every text to change how one
  line is rated.
- **A new recipe kind "Grundrezept" with its own list:** a second kind of recipe; a homemade
  recipe is an ordinary recipe of the household that stands for an ingredient.

## Fit
- **Flow and navigation:** no new page, tab or setting. A recipe gets "Selbst gemacht für …"
  in its existing actions (where "Drucken" sits) and the sheet sets what it stands for. The
  other way in is the substitute sheet a flagged line already opens: when the household has a
  homemade recipe for that ingredient, it is the first group, "Selbst gemacht", with one button.
  A linked line on any recipe page carries a quiet accent link to the homemade recipe. The
  household page gets no list of its own in this feature; the homemade recipe's page shows
  what it stands for, and removing the link sits in the same sheet.
- **Concepts:** reuses recipes, household membership, the substitute sheet ("Andere
  Möglichkeiten" stays), the "Why?" list and the per-household row read first (our version).
  New is only the term "Selbst gemacht" (UI) / "homemade" (code). Not "Grundrezept" or
  "Basis": the app already says "Grundzutaten" for salt, oil and flour, and the ingest's
  `basic` line flag means exactly those pantry staples (`basics.py`).
- **Design system:** sheet (`.sheet`, `.swap-sheet`), `.swap-sheet__group` and
  `.swap-sheet__others`, `.chip-choices` for the ingredient, `.btn--secondary` / `--primary`,
  the line action of `RecipeIngredients` in the accent colour (a link, not a warning). No new
  component or token.
- **Code architecture:** the ingest writes links and overlay rows (ADR 0073), the runtime only
  reads them through the recipe query interfaces. The merge rule is pure code in the domain,
  next to the scorer, run by the ingest CLI; no page logic.

## Design

### Linking (stage c, mock-up states `mark` and `swap`)
- **On the homemade recipe:** action "Selbst gemacht für …" opens a sheet. Hint: "Steht in
  einem Rezept diese Zutat, zählt bei euch, was in diesem Rezept steckt, statt der gekauften."
  Chips offer the canonical names found in the title ("Unsere Gemüsebouillon" →
  Gemüsebouillon) plus a field to type one (matched like a recipe line). Each says
  "Kommt in 9 eurer Rezepte vor", counted from the stored lines. How many of them would then
  fit is left out: it needs a dry pass of the scorer before anyone has decided anything. Button "Als selbst gemacht
  nutzen". With a link, the sheet shows it and offers "Nicht mehr selbst gemacht".
  One ingredient links to one recipe per household; linking another replaces it (the sheet
  says which).
- **From the substitute sheet:** a flagged line whose ingredient a household recipe is by its
  title (`HomemadeTitles`: whole words at the end, so "Pasta mit Pesto" is no pesto) shows the group "Selbst gemacht" above "Andere Möglichkeiten", with the
  recipe's name, the use count and its verdict for the party, and the button "Bei
  uns immer selbst gemacht". Without a homemade recipe for it, nothing is added (no nudge).
- **After linking:** a job (like saving our version) rebuilds the overlay; until it is done,
  the sheet says "Wird neu bewertet …" and the page shows the earlier rating (the import
  job status the app already polls for our version tells when it is done).

### How a linked line shows (mock-up state `line`)
- The line keeps its text ("100 ml Gemüsebouillon"); under it, in the accent colour, "›
  Selbst gemacht: Unsere Gemüsebouillon", a link to that recipe. Its dot follows the
  carried flags: no flag, no dot. One carried flag opens with "Warum?"; with several, each has its
  own chip with the ingredient's name, blocking ones first; a food that recipe lists twice has one chip.
  The adapted view never replaces a line by a carried flag's swap, and no portion without the line
  is offered for it.
- "Why?" names a carried flag with its place: "Tomate in Unsere Gemüsebouillon", and its swap
  is the homemade recipe's swap ("dort durch … ersetzen").
- A linked line whose homemade recipe is in the trash or no longer the household's counts as
  bought again (overlay rebuilt), and the sheet on the line's recipe says nothing.

### Merge rule (stage b, ADR 0073 point 3)
- The line's own flags are dropped and the homemade recipe's flags carried, marked `via`.
- Load-bearing only when the line is load-bearing and the flag is load-bearing in the homemade
  recipe; otherwise the homemade recipe's substitute applies.
- Amounts: host amount ÷ homemade yield (servings or a yield in ml/l/g/kg read from the
  recipe's yield text at ingest) scales the homemade lines for the amount class; without a
  convertible pair the class is `unknown`.
- Depth 3, cycles between recipes drop the link; an own recipe that contains the ingredient it
  stands for counts that line as bought and is still followed elsewhere. The overlay's default `verdict` follows the same rule as
  `recipes.verdict` (default settings).

### Shopping list and cooking mode (stage d)
- **Shopping list:** a linked line is not bought. It shows under its department as "Unsere
  Gemüsebouillon (selbst gemacht)" without a tick box; "Zutaten dazunehmen" adds the homemade
  recipe's lines scaled to the amount, once. The pantry (`/shopping/pantry`) is untouched.
- **Cooking mode:** the ingredients overview marks the line "selbst gemacht, vorher
  kochen"; tapping it opens the homemade recipe's lines and steps in a sheet, read-only. Steps
  of the host recipe are not merged.
- **Portions:** the link opens the homemade recipe scaled to the line's amount when it
  converts (`?menge=` maps to portions), else at its own portions.
- **Per-recipe exception:** in the line's sheet, "Hier gekaufte nehmen" keeps this one recipe
  on the bought product (a row with `recipe_id` in a small exceptions list of the link,
  written by the same job).

### Texts and limits
- No medical promise changes: the homemade recipe is rated by the same list; "Passt" still
  means "according to the list".
- A homemade recipe the household did not cook as written (forgot to leave out the yeast
  extract) is the household's responsibility; the sheet's hint says "was in diesem Rezept
  steckt".
- Only the household that links sees the effect; sharing a recipe (17e) sends the original
  rating.

## Architecture
- **Ingest (Python):** `homemade.py` with `link`, `unlink` and `rebuild` commands (job kinds
  next to `own_version`), writes `homemade_links` and `recipe_homemade_flags`; `rerate.py`
  rebuilds stale overlay rows after re-rating rows (stamp compare, ADR 0073 point 4).
- **Domain / ingest CLI (C#):** `HomemadeMerge` (pure): host flags, linked line indexes, host
  line amounts and roles, the linked recipes' flags and yields in; merged flags out. Unit
  tests in the domain tests. The CLI gets the linked recipes' stored flags as input; no
  second scoring of the linked recipe.
- **Contract:** two tables, `flags_version` 8 with optional `via`; one schema version (the
  next free one when stage b starts; check open PRs), `RecipeDbSchema.KnownVersion`, contract
  file, fingerprints, `docs/data-contract.md` (skill `change-schema`).
- **Runtime (C#):** `SqliteRecipeQuery` takes the overlay row for the household before
  `recipes.flags_json`, in the same place it prefers an own version; `RecipeEvaluation` and
  `VerdictRule` unchanged. The API (`/api/verdict`, `/api/app/v1`) returns the household's
  flags as today, with `via` passed through.
- **Web:** two sheet components (`HomemadeSheet.razor`, a `SubstituteSheet` group), one line
  in `RecipeIngredients`, locale keys in all five languages.

## Test strategy
- Domain: merge rule (drop own flags, carry with `via`, role rule both ways, amount scaling
  with and without convertible units, depth 3, cycle).
- Ingest: link and unlink write and remove rows; only recipes with a linked line get overlay
  rows; another household sees no change; stamp changes when the homemade recipe is
  re-rated; trash and membership loss rebuild as bought; contract tests.
- Runtime: list and recipe page take the overlay for the household, older file without the
  tables reads as before; "Why?" text with "in …".
- E2E (stage c, phone profile): link from the substitute sheet, the line shows the link and
  no dot, unlink from the homemade recipe's sheet.
- Golden lines: a soup with stock turns "Passt" for histamine with a clean homemade stock.

## Known limits
- "Spaghetti Pesto" (no connecting word) counts as pesto by its title. It is offered only when the
  recipe has no pesto line of its own, and nothing is linked without the person's tap.
- Written variants on top of an own version are rated without the links.
- Nutrition of a recipe with a linked line still follows the bought product (stage e).
- Deleting the household's own version of a homemade recipe reaches the other recipes with the
  next save, link or start.

## Risks
- A household links a homemade recipe that is itself "Mit Anpassung": the soup stays "Mit
  Anpassung" with the swap inside the stock. Right, but surprising; the "Why?" text names
  where.
- Yield parsing for liquids is weak in imported recipes; the amount class falls back to
  `unknown`, which counts in full (safe side).
- More overlay rows to rebuild on a rules change: one per household and linked recipe, small.

## Acceptance criteria
- With "Unsere Gemüsebouillon" linked for Gemüsebouillon, a soup whose only flag came from the
  bought stock is "Passt" for the household and unchanged for another household.
- A tomato inside the homemade stock shows on the soup as "Tomate in Unsere Gemüsebouillon".
- Unlinking restores the earlier verdict after the job.
- The runtime does no knowledge-base lookup or scoring for it (architecture tests stay green).

## Out of scope
- Linking to recipes of another household, to products (scanner) or to written variants.
- Merging the homemade recipe's steps into the host's cooking mode.
- Stock levels of homemade things in the pantry ("noch 2 Gläser Pesto"): an idea for later.
- Automatic links without the household asking.
