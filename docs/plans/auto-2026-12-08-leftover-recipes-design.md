# Recipe from leftovers: design (wish 28a)

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 28a
(`leftover-recipes-design`), direction 28 of [big-directions.md](big-directions.md#28-recipe-from-leftovers).
Decision: [ADR 0048](../adr/0048-leftovers-as-a-list-filter-and-a-reviewed-draft.md).
Mock-up: [`docs/design/mockups/leftovers.js`](../design/mockups/leftovers.js).

## Problem and benefit
Half a zucchini, cooked rice, a chicken breast: households with intolerances throw away more
because fewer recipes fit, and with histamine, leftovers must be used quickly. Today the
search needs every word to match, so "Zucchini Reis Hähnchen" finds nothing although two
recipes use two of the three. A ranking by "how much of what I have does this use", within
what suits the party, answers the actual question; when nothing fits, a reviewed draft
closes the gap without an unrated recipe ever showing.

## Alternatives considered
- **OR search in the search field**: changes the meaning of the search for everyone and
  cannot say what is missing.
- **A separate leftovers page**: a second list with its own filters and empty states.
- **LLM recipe at runtime**: breaks ADR 0001 and shows an unrated, unreviewed recipe.
- **Rank by share of lines covered**: punishes big recipes and counts spices.

## Fit (developer.md 4b)
1. **Flow and navigation:** leftovers are a way of choosing a recipe, so they live in the
   recipe list: one more field in the filter sheet ("Ich habe noch"), a chip row above the
   list while it is active, and the list's empty state for 28c. No new page, tab or button.
   The pantry (20d) later fills the same field from "At home".
2. **Concepts:** reuses the canonical names stored at ingest (`CanonicalNames`,
   `MainIngredients`), the word rule of tastes (`TasteRule.Matches`), the filter sheet,
   active-filter count and reset, `ChipInput` with ingredient suggestions, and for 28c the
   import draft (ADR 0011) with its review page. One rule for coverage, shared with the
   pantry instead of a second "cook with what I have" ranking (ADR 0048 point 4).
   Wording: "Reste" already means planned leftovers of a cooked dish in the week plan
   ("Als Reste planen"), so this feature says "Ich habe noch" and "Hast du", never "Reste",
   in the UI; the help question reads "Was koche ich mit dem, was noch da ist?".
3. **Design system:** `ChipInput`, chips, row meta and the empty state exist. New: the
   **filter chip row** above the list (removable chips for an active word filter). It goes
   into `/design` with 28b; other word filters (e.g. a future "ohne") can reuse it.
4. **Code architecture:** ranking is pure runtime logic in `DAOlicious.Data` next to
   `RecipeSearch`; the view model in `DAOlicious.Web/Recipes` (`RecipeListView`); generation
   is a job in the Python strand like `ExtractDraft`. Fits ADR 0001, 0011 and 0012. Recorded
   in ADR 0048.

## Design

### 28b: find
- **Query:** `habe` (repeatable, up to 10 words, each up to the dislike length limit), kept
  in the list URL like the other filters and counted in "Filter (n)".
- **Rule (`LeftoverCoverage`, pure):** per recipe, `had` = words matching one of its
  canonical names (`TasteRule.Matches`); recipes with `had = 0` drop out. `missing` =
  defining ingredients (`MainIngredients`) not matched by any word and not stamped `basic`. Order:
  `had` descending, `missing` count ascending, then the list's fit order (Green before
  Yellow, title). The chosen sort in the sheet still applies after `had` when it is not
  "Passendste zuerst".
- **Basics:** lines stamped `basic: true` at ingest (ADR 0044, hand-kept `basics.json`
  shared with budget and pantry) never count as missing. No staple list of its own: the
  stamp comes from stage 27b, so 28b depends on 27b (or ships the stamp first if 27b is not
  built yet).
- **Row:** the meta line shows the verdict, then "Hast du: Hähnchen, Reis · Fehlt: Ingwer"
  (time and flags move off the row while the filter is active, the "why" stays on the
  recipe page).
- **Empty:** "Kein Rezept braucht das" with the words and "passt allen am Tisch"; actions
  "Filter zurücksetzen" and, in 28c, "Rezept daraus entwerfen".

### 28c: build
- Button in the empty state, only with `ANTHROPIC_API_KEY`. Starts `GenerateDraft` with the
  words, the party's active trait keys, diet and portions (no names, no settings ids).
- `ingest/daolicious_ingest/generate_draft.py`: one call through `llm_client` (cache, model,
  time budget as the photo import), prompt asks for a short home recipe using the given
  ingredients, avoiding the listed traits, German, with amounts and steps; output written
  as an import draft with `source_kind = "generated"`. The draft page shows a calm note
  "Von der KI entworfen. Prüfe Zutaten und Schritte; bewertet wird beim Speichern."
- Saving runs the normal pipeline; the recipe's origin line says "Von der KI entworfen, von dir geprüft".
- Limit: 5 generated drafts per household and day; over the limit the button explains it.

### UI (draft wording, German; keys in all locale files under `Locales/` when built)
- Filter sheet: label "Ich habe noch", placeholder "z. B. Spinat", hint "Rezepte, die am
  meisten davon brauchen, kommen zuerst. Salz, Pfeffer, Öl und Wasser zählen nicht als
  fehlend."
- Chip row: "Ich habe noch:" + chips with remove.
- Row: "Hast du: …", "Fehlt: …".
- Footer: "2 Rezepte brauchen etwas davon".
- Empty: title "Kein Rezept braucht das", text "Keines deiner Rezepte enthält {words} und
  passt allen am Tisch.", button "Rezept daraus entwerfen", hint "Die KI schreibt einen
  Entwurf, der wie jedes Rezept bewertet wird. Du prüfst ihn, bevor er gespeichert wird."
- Help: question "Was koche ich mit dem, was noch da ist?". Tour (28b): one step on the new field.

### Mock-up
Rendered at 390 px in light and dark from `docs/design/mockups/leftovers.js` (states
`filter`, `list`, `empty`). Self-check: the chip row reads as part of the filter, not as a
new section; "Hast du" stays quieter than the verdict; the AI note sits right under its
button so nobody presses it without knowing.

## Architecture
- `DAOlicious.Data`: `LeftoverCoverage` (pure); reads the stored `basic` stamp (ADR 0044),
  no name list of its own.
- `DAOlicious.Web/Recipes`: `RecipeListView.Have` (words), ordering and row meta;
  `RecipeFinder.razor` gets the field; a small `RecipeHaveChips.razor` for the chip row.
- 28c: `ImportJobKind.GenerateDraft`, `ImportJobScheduler.EnqueueGenerate`,
  `ingest/daolicious_ingest/generate_draft.py`, `DRAFT_ORIGINS` gets `generated`, draft page
  note. Contract: one more origin value (skill `change-schema` if the contract lists them).
- No new store, no network at runtime, no new secret.

## Stages
- **28b `leftover-recipes-find`** (depends on 28a and 27b for the `basic` stamp): filter field, ranking, chip row, row meta, empty state
  without the build button, help, tour, `/design` entry. E2E (phone): type two words in the
  sheet, the list shows only recipes using them with "Hast du", removing a chip widens it,
  "Filter zurücksetzen" clears.
- **28c `leftover-recipes-build`**: job, Python module with a fake LLM in tests, draft note,
  daily limit. E2E: with a stubbed generator, the empty state's button leads to a draft page.
- **20d** (pantry) fills `habe` from "At home"; no second ranking.

## Test strategy
- `LeftoverCoverage`: no word, one word, word matching two lines counts once, lines
  stamped `basic` ignored, order by `had` then `missing` then verdict, Red never appears (filtered before),
  umlaut and plural matching as `TasteRule`.
- View: `habe` round-trips in the URL, counts as active filter, reset clears it, limit of
  10 words.
- Python (28c): prompt carries only trait keys and words, output parses into a valid draft,
  timeout and missing key handled, daily limit.

## Risks
- **Canonical names missing for some lines:** such a line never counts as "had"; the
  ranking stays conservative and the "why" on the recipe page is unaffected.
- **Generated recipes look authoritative:** they are drafts, marked as AI-written, rated by
  the normal pipeline and saved only after review; the "no medical promise" line stays.
- **Cost:** one call per press with a daily cap, only with the existing key.

## Acceptance criteria
- ADR 0048 proposed, plan and mock-up in the repo, ideas rows 28b and 28c match the stages.
- Mock-up rendered at 390 px in light and dark, no horizontal scrolling.

## Out of scope
- Any product code (stages 28b, 28c).
- Amounts ("I have 200 g rice"), expiry dates (pantry, wish 20), voice input.
- Suggesting leftovers automatically from the week plan's "cook once" days.
