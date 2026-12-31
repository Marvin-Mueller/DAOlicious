# Recipe from leftovers: a coverage filter on the recipe list, and an LLM draft only through the reviewed import

> How the feature works and why. Formerly ADR 0048 (2026-12-08); kept as a feature description since the feature is live.

## Context
Wish 28 (decided 2026-12-08, [big-directions.md](../plans/big-directions.md#28-recipe-from-leftovers)):
"I still have zucchini, rice and chicken": find a recipe that uses them, or build one.
What exists:

- The recipe list (`RecipeListView`) already has a search (every word must match, ADR 0012),
  a filter sheet (time, category, diet, favourites, tried, sort) and hides Red for the party.
- Every list item carries the canonical ingredient names stored at ingest
  (`RecipeListItem.CanonicalNames`) and the defining ones (`MainIngredients`); tastes
  already match typed words against canonical names (`TasteRule.Matches`).
- `ChipInput` turns typed words into chips with suggestions from the recipes' ingredient
  names (dislikes, tolerated words).
- Own recipes from photo, PDF or text go through an import draft the household checks
  before saving, unless the reading is certain
  ([ADR 0095](../adr/0095-one-scan-for-everything.md), decision 15) (ADR 0011: `ExtractDraft` job in the Python strand, `import-drafts/`,
  optional `ANTHROPIC_API_KEY`).
- The pantry design (wish 20, [features/pantry.md](pantry.md), open) plans "cook with what I have" (20d) as a list
  filter by pantry coverage.

## How it works
1. **Finding is a list filter, not a page.** The filter sheet gets "Ich habe noch" as a
   `ChipInput` (query `habe`, up to 10 words). With words set, the list keeps only recipes
   that use at least one of them and sorts by coverage; a removable chip row above the list
   shows the words, and they count as an active filter ("Filter zurücksetzen" clears them).
   The search field stays a search (all words must match); leftovers are a different rule.
2. **Coverage is computed at runtime from stored names.** A word counts as "had" for a
   recipe when it matches one of its canonical names (`TasteRule.Matches`, the same rule as
   dislikes). Order: more words used first, then fewer missing defining ingredients
   (`MainIngredients` not covered), then the usual fit order (Green before Yellow,
   "Mit Anpassung" before "Ungeprüft", then title). Lines stamped `basic` at ingest ([features/budget.md](../features/budget.md): salt, pepper, oil, water, vinegar,
   sugar, flour, dried herbs, spices from the hand-kept `basics.json`) never count as
   missing; there is no second staple list. Until the stamp exists (stage 27b), 28b either
   ships the stamp first or waits for 27b. Pure, deterministic, no scoring and no
   knowledge-base lookup at runtime (ADR 0001).
3. **The traffic light still rules.** Red for the party stays hidden as everywhere; coverage
   only orders what the list would show anyway, never lifts a recipe above the verdict
   rules. A row shows "Hast du: …" and "Fehlt: …" (defining lines only) in its meta line.
4. **One filter for the pantry too.** Wish 20d does not add a second "cook with what I
   have" ranking: it fills the same `habe` words from the pantry's items ("Von zu Hause
   übernehmen") and reuses rule 2.
5. **Building is an import draft (28c).** When nothing matches, the empty state offers
   "Rezept daraus entwerfen" (only when `ANTHROPIC_API_KEY` is set). It starts a new job
   kind `GenerateDraft` in the Python strand (`generate_draft.py`, `llm_client` like the
   photo import) with the words and the party's restrictions as trait and diet keys only
   (never names or other personal data). The result is an import draft marked
   `generated`; the household checks and edits it on the existing draft page; saving runs
   the normal pipeline (parse, roles, flags, scoring), so the draft is rated like any
   recipe. The draft's `source_kind` is a new origin `generated` next to photo, text and
   social (`DRAFT_ORIGINS`), so the saved recipe says "Von der KI entworfen, von dir geprüft"
   where own recipes name their origin today.
6. **Limits for the LLM path.** At most 5 generated drafts per household and day (counted in
   the job records), a timeout like the photo import, and the same "no medical promise"
   line on the draft page. Without the key the button is not shown; finding still works.

## Consequences
- No new page, tab or store for 28b; one query parameter and a small pure ranking in
  `DAOlicious.Data` (`LeftoverCoverage`), tested like `RecipeSearch`. It reads the `basic`
  stamp of [features/budget.md](../features/budget.md) and so depends on 27b (or ships that stamp itself).
- 28c adds a job kind and one Python module; drafts, review and saving are reused. The
  only data change is one more allowed origin value; if the DB contract lists origins, it
  is updated through the `change-schema` skill in 28c.
- Running cost: only the existing API key, one call per press, capped per day.
- 20d becomes a small "fill from pantry" step on top of 28b.
- Budget (27), pantry (20) and leftovers (28) share one notion of "usually at home": the
  `basic` stamp.

## Rejected alternatives
- **Use the search field with OR semantics when several words are typed**: changes what the
  search means for everyone and cannot show "Fehlt".
- **A separate "Reste" page**: a second recipe list with its own filters; the list already
  does the hard part (verdict for the party, filters, empty state).
- **Generate recipes at runtime and show them directly**: an LLM call on the runtime path
  and an unrated, unreviewed recipe; both break ADR 0001 and the "no medical promise" rule.
- **A staple name list in `DAOlicious.Data`**: a second version of [features/budget.md](../features/budget.md)'s basics that
  would drift from it, and a name lookup on the runtime path.
- **Ranking by share of the recipe's lines covered**: punishes big recipes and counts
  spices; "words used, then defining ingredients missing" answers the actual question.

## Amendment 2026-12-08 (stage 28b)
Stage 20d (pantry, #297) was built first with its own coverage rule (`PantryCoverage`: all
canonical names minus a short staple list, "Fehlt noch" on the row). To keep point 4 (one rule
for every "what I have" question), 28b builds on that rule instead of a second one:
- Typed words and pantry rows go through `PantryCoverage.Of(names, pantry, words)`. A typed word
  also covers a compound whose head or start it is ("Reis" for `basmatireis`, "Hähnchen" for
  `hähnchenschenkel`, at least four letters for the start); a pantry row keeps the stricter
  product rule of 20d.
- "Missing" is every non-staple name, as in 20d, not only the defining lines; the row lists at
  most three. Basics are `PantryCoverage.Staples` until the `basic` stamp of [features/budget.md](../features/budget.md) (27b) lands;
  then both stages switch to the stamp together.
- The words show in the existing active-filter chips ("Noch da: Reis"), not in a new chip row,
  so the design system needs no new pattern.
- Order with words and the default sort: search relevance, more covered names, fewer missing,
  then the traffic light; any other chosen sort still applies.

## Amendment 2026-12-08 (stage 28c)
Building reuses the photo import's job instead of adding a `GenerateDraft` kind: the web app
writes `generate.json` (words, restriction keys, portions) into a new draft folder and queues
the existing `ExtractDraft` job; `extract_draft.py` hands such a folder to
`generate_draft.py`. Same queue, status page and error codes (plus `no_dish`), one Python
entry point. The daily cap of point 6 is counted in `generated.log` next to the drafts (last
24 hours), so it survives restarts and deleted drafts instead of living in the in-memory job
records.
