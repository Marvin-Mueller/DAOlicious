# Substitutes: look up and learn (design, wish 36a)

Status: designed · 2026-12-08 · origin: automatic (developer agent, wish 36a)
Decision: [ADR 0056](../adr/0056-substitute-sheet-and-household-learning.md). Mock-up:
[`docs/design/mockups/substitutes.js`](../design/mockups/substitutes.js). Builds: 36b
`substitute-sheet`, 36c `substitute-learning` ([ideas.md](../automation/ideas.md)).

## Problem and benefit
"Was statt Parmesan?" gets one name today: the substitute in the "why" row or in "Check an
ingredient" (#53), with "zum Backen" or "schmeckt anders" at most. What a cook needs at the
stove is in the data but scattered or hidden: how much of it (ratio, ADR 0034), where it
works, what it still brings for someone at the table, what to look for when buying it, and
which other substitutes exist. And the household learns nothing: oat cream that split in
the sauce last week is offered first again.

Benefit: the substitute is the heart of "Yellow" (CLAUDE.md, the central rule). Depth there
makes Yellow recipes cookable with confidence; learning makes the app feel like it knows
the household without touching the traffic light.

## Alternatives considered
- **A substitutes page or index** ("all substitutes A–Z"): a second place to look up, the
  opposite of #53's decision; rejected (ADR 0056).
- **Richer facts from the knowledge base at runtime:** breaks the ingest/runtime split;
  the stored `Alternatives` of a flag already carry every candidate with its context,
  quality, ratio, note, product hint and remaining load.
- **Experience per person or inside "Vertragen?":** mixes "did not taste right" with "did
  not tolerate"; rejected.
- **Learning that hides or vetoes a substitute:** could turn Yellow into Red and makes the
  traffic light depend on taste; only reordering is allowed.

## Fit (developer.md 4b)
- **Flow and navigation:** no new page, tab or header button. The sheet opens from the
  substitute name where it already shows (the "why" rows, "Check an ingredient"); the
  experience question sits in the "Wie war's?" section (ADR 0055) the household already
  answers after cooking, on the recipe page and on the cooking mode's last screen.
- **Concepts:** the sheet reuses the flag's stored `Alternatives` and `SubstitutionDto`; the
  learning is one more **household memory** next to the remembered aisle, the walking order
  and the usual product (11c), not a new kind of setting. "Ersatz" keeps its glossary
  meaning; "geklappt" is new and is kept apart from "vertragen".
- **Design system:** the existing bottom sheet (`[popover].sheet`), `.why` row typography,
  the product hint (`.product-hint`, tag icon) and quiet secondary buttons as in
  "Vertragen?". New: a definition list pattern for the sheet's facts (`.facts`: term and
  value per row, terms in `--color-text-2`), added to the catalogue (`/design`) by 36b so
  later sheets (techniques 34b, restaurants 46b) reuse it.
- **Code architecture:** `SubstituteSheet` and the experience row are Web components; the
  ranking is a pure function in Data next to `RecipeEvaluation`; the store is built in
  `Household/HouseholdStores` (ADR 0036) and listed in `DataFiles` (backup, export,
  restore). Nothing in Domain, ingest or the DB contract changes.

## Design

### 36b: the substitute sheet
- `SwapTarget` gets an optional `SheetId`; with it the name is a `button` with
  `popovertarget` (44 px tap height, underline on hover/focus, `aria-haspopup="dialog"`).
  Without it (print, share text, shopping list) it stays plain text.
- `<SubstituteSheet Flag Sub People Id>` renders the sheet (ADR 0056 decision 2):
  - title: `Swap.Sheet.Title` "{substitute} statt {original}";
  - facts (`.facts`): Menge (`Swap.Sheet.Amount.Same` "gleiche Menge" or the ratio words
    the adapted view already uses), Wofür (`Swap.Context.*`, "überall" for Any, "nur
    {context}" otherwise), Geschmack (quality: "gleichwertig", "kaum anders", "schmeckt
    anders"), Bringt mit (per person of the party whose settings the remaining load hits,
    the same reason sentence as the "why" rows), Beim Einkauf (product hint), Hinweis (note);
  - "Andere Möglichkeiten": the other `Alternatives` of the flag with "passt für alle",
    "passt nicht für {Name}" (from the same evaluation the page already ran);
  - "Bei euch" (36c): "2× geklappt, 1× nicht" when there are answers.
  Rows without data are left out.
- In "Check an ingredient" the flag is `IngredientInfo.Flag`; the sheet gets the people of
  "Today for" like the advice rows.
- One sheet per "why" row with a substitute (a recipe has a handful), server-rendered,
  works without JavaScript like every sheet.

### 36c: learning
- **Question:** in "Wie war's?" (ADR 0055), below the person rows and only when the party's
  evaluation used substitutes: one row per substitute, "Hafersahne statt Sahne", "Hat's
  geklappt?", buttons "Ja" / "Nein" (`btn--secondary`, check and x icons as in "Vertragen?"),
  hint `Swap.Worked.Hint` "Geschmack und Kochen, nicht das Vertragen. Gute Ersatz-Zutaten
  kommen bei euch zuerst.". After an answer the row shows the state with a small "ändern".
- **Store:** `SubstituteExperienceStore` on `JsonListFile` (`substitute-experience.json`),
  entries `SubstituteAnswer(string Original, string Substitute, string RecipeId, DateOnly On,
  bool Worked)`; one entry per (original, substitute, recipe, day), a later tap replaces it.
  `Balance(original, substitute)` = worked minus not worked. Deleting a recipe keeps the
  answers (they are about the substitute, not the recipe).
- **Ranking:** `SubstituteRanking.Order(IReadOnlyList<SubstitutionDto> candidates,
  Func<string, int> balance)` returns the candidates in a stable order: balance descending,
  then the knowledge-base order. `RecipeEvaluation` gets an optional `balance` and applies it
  to the candidates that work for everyone before it picks the first. Without experience the
  result is identical to today (tested).
- **Endpoint:** `POST /rezept/ersatz-geklappt` (antiforgery, `data-enhance`), validates
  that the substitute belongs to the recipe's flags.

## Architecture
- Runtime only, read-only towards the recipe DB. No LLM, no network, no knowledge-base
  lookup. The sheet and the ranking read fields the ingest stored (`flags_json`).
- Data: `SubstituteRanking` (pure) and the optional parameter on `RecipeEvaluation`.
- Web: `SubstituteSheet`, the experience row (part of the "Wie war's?" component), the
  store (`Recipes/` next to `RecipeExtrasStore`), the endpoint, locale keys.
- Household: the store in `HouseholdStores`, the file in `DataFiles.NextToProfiles`.
- Determinism: same files, same order; ties keep the stored order.

## Test strategy
- 36b: bUnit/Web tests for the facts (ratio words, context words, rows left out without
  data, other substitutes with their fit), E2E on `handy`: tap a substitute in the "why"
  row and in "Check an ingredient", the sheet opens with the facts, closes, no horizontal
  scroll, no console error; the sheet joins `sheets.spec.ts`.
- 36c: unit tests for `SubstituteRanking` (balance order, ties, a disliked only candidate
  still chosen, verdict unchanged for every combination in the golden recipes), store tests
  (replace same day, keep different days and recipes), E2E: answer "Nein" for one
  substitute of a recipe with two candidates, the other one shows in the adapted view and on
  the shopping list.

## Risks
- People read "geklappt" as "vertragen": the hint under the row and the glossary row keep
  them apart; the "Vertragen?" row stays right above.
- A household answers "nicht geklappt" for the only substitute that works: it stays offered
  (by design); the sheet shows the experience so the cook knows.
- Knowledge-base renames of a substitute drop its experience (key = German display name):
  rare, accepted; no migration.
- Many sheets on a page: one per substitute row, a handful per recipe.

## Acceptance criteria
- Tapping a substitute in a "why" row or in "Check an ingredient" opens one sheet with
  amount, where it works, taste, what it brings for the party, product hint, note and the
  other substitutes; nothing is shown that the stored flag does not carry.
- After "Hat's geklappt? Nein" for the first substitute of an ingredient, the next working
  candidate is offered first on that recipe, in the adapted view, on the shopping list and
  in the cooking mode for that household; the verdict is the same as before.
- Another household's answers never change this household's order.

## Out of scope
- Choosing a different substitute for one recipe by hand (an "Ideas for later" item).
- Substitutes for whole dishes or recipes, new knowledge-base entries, a "not for" list
  that the data does not hold.
- Sharing experience between households (17e may carry it later).

## Ideas for later
- **Pick another substitute for this recipe:** from the sheet's "other substitutes", kept
  per recipe (would reuse the variant model of 15a/43).
- **"Did not work" notes:** a short reason ("ist ausgeflockt") shown in the sheet.
