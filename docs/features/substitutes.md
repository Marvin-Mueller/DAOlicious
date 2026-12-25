# Substitutes: one sheet from the stored flag, household learning only reorders

> How the feature works and why. Formerly ADR 0056 (2026-12-08); kept as a feature description since the feature is live.

## Context
Wish 36 ([big-directions.md](../plans/big-directions.md#36-substitutes-look-up-and-learn)):
"What instead of parmesan?" in depth, and the household's own experience with substitutes.

What exists today:
- **The "why" sheets** on the recipe page (`<RecipeWhySheet>`, opened from the ingredient's name in the verdict sentence or the chip on its ingredient line; `.why`, `FlagText`): ingredient > substitute
  (`SwapTarget`: name, context such as "zum Backen", "schmeckt anders"), the note and the
  product hint (#98) below it, "only some of you" (`RecipePartialSwap`).
- **"Check an ingredient"** (#53, `IngredientCheck`): from the recipe search, per person of
  "Today for" the verdict and the substitute (`SwapTarget`), no page of its own.
- **The stored flag** (`FlaggedIngredientDto`, written at ingest): `SuggestedSubstitution`
  and all candidates in order (`Alternatives`), each `SubstitutionDto` with context,
  quality, note, product hint, ratio (ADR 0034), own unit per original unit (`units`), the load it still carries (`Remaining`)
  and its translations. `RecipeEvaluation` picks, per party, the first candidate that works
  for everyone; the adapted view (ADR 0034), the shopping list and the cooking mode show that
  one.
- **Household memories** that learn from use without touching the knowledge base: the own
  walking order per market, the remembered aisle (`ShoppingAisleMemory`), the usual product
  per item (11c, `ShoppingProductStore`).
- **"Vertragen?"** per person after cooking, on the recipe page (`RecipeTried`) and in one tap on the
  cooking mode's last screen ([after-cooking.md](after-cooking.md)); [features/rating.md](rating.md) adds the stars in the same rows ("Wie war's?").

Open questions: where the details of a substitute live, which facts may show (runtime reads
stored fields only), what "worked" means next to "tolerated", where it is stored and what it
may change.

## How it works
1. **One substitute sheet, opened from the substitute's name.** Wherever `SwapTarget`
   shows a substitute (the "why" rows, "Check an ingredient"), its name becomes a button that
   opens a bottom sheet (`[popover].sheet`, design system) for that flag. No new page, no new
   navigation (#53 decided that the check stays in the search). One component
   `<SubstituteSheet Flag Sub People>` serves both places, so they never drift apart. Its content
   (`<SubstituteFacts>`, and `<WhyReason>` for the "why" sheet) lives in `DAOlicious.UI`; the
   native app shows it in its own sheets.
   The cooking mode opens the same sheet: a line with a substitute (prepare screen, a
   step's "Dafür brauchst du", the "watch out" list) gets a quiet info button at its end, next to
   the tick-off target rather than inside it (same row pattern as the shopping list's aisle
   button). `CookSwapSheets` renders the sheets once into the page, so they open offline and
   running timers keep running.
2. **The sheet shows only what the stored flag carries** (runtime stays read-only, no
   knowledge-base lookup, CLAUDE.md), in this order:
   - title "Hafersahne statt Sahne";
   - **amount:** the ratio as words ("halb so viel", ADR 0034); without a ratio
     "gleich viel" (the data contract says a missing ratio is 1:1); a substitute with its own
     unit (`perUnit` in traits.json, `units` in the flags) reads "¾ TL statt 6 Blatt";
   - **where it works:** the context ("überall", "zum Backen", "zum Anbraten", "in Saucen",
     "als Topping"). "Not for" shows only what the data says: a context other than "Any" reads
     "nur zum Backen", and the curated note (e.g. "nicht zum Aufschlagen"). No derived
     "not for" list: a guess here would read like advice;
   - **taste:** the quality in words ("gleichwertig", "kaum anders", "schmeckt anders");
   - **what it still brings** for the party: the substitute's own load (`Remaining`), named
     per person it matters to ("bringt Gluten mit: Lena"), the same sentence logic as the
     "why" rows;
   - the **product hint** and the **note**;
   - **other substitutes** for this ingredient (`Alternatives`), each with one word whether
     it works for the party, so "what instead of parmesan?" has more than one answer. On the
     recipe page, each one that fits the whole party can be picked for that recipe
     (decision 7);
   - **your experience** (decision 4), only when there is any.
   A row without data is left out, never filled with a placeholder.
3. **"Hat der Ersatz geklappt?" is a household answer next to "Vertragen?".** In the
   "Wie war's?" section ([features/rating.md](rating.md)) a recipe that the party cooked with substitutes gets one
   extra row per substitute used: "Hafersahne statt Sahne · Hat's geklappt?" with two quiet
   buttons (yes, no), optional, no prompt or reminder. "Geklappt" means the dish worked
   (taste, texture, cooking), never tolerance: whether a person tolerated it stays the
   per-person "Vertragen?" answer, and the hint under the row says so. One answer per
   substitute, recipe and day; a second tap the same day replaces it. After cooking, "Alles gut"
   says yes for all of them and "Nicht ganz" offers each as "Ersatz klappte nicht".
4. **Stored as a household memory, counts only.** A new store
   `SubstituteExperienceStore` (`substitute-experience.json` in the household folder, built
   in `HouseholdStores`, listed in `DataFiles` so backup, export and restore carry it, ADR
   0027, 0036). Entry: original canonical name, substitute (its German display name, the
   stable key the ingest writes), recipe id, date, worked yes/no. Nothing goes to the
   knowledge base, the ingest or another household; a renamed substitute in the knowledge
   base starts with no experience (accepted, said in the plan).
5. **Learning only reorders, never decides tolerance.** Before `RecipeEvaluation` picks the
   substitute for a party, the candidates that work for everyone are ordered by the
   household's balance (answers "geklappt" minus "nicht geklappt"), ties keep the
   knowledge-base order. Consequences by construction:
   - the **verdict never changes**: it depends on whether some candidate works, not which
     one comes first;
   - a substitute that did not work **moves down but is never hidden**: if it is the only
     one that works for the party it is still offered (hiding it could turn Yellow into Red);
   - the chosen substitute is the same everywhere it is read (adapted view, shopping list,
     cooking mode, nutrition note), because the order is applied in the one place that picks
     it. A pure function `SubstituteRanking.Order(candidates, experience)` in Data, unit
     tested, deterministic (same file, same order).
6. **Words.** "Ersatz" and "geklappt" (dish worked), never "vertragen" for this answer. The
   glossary in `docs/design/README.md` gets the row "Ersatz hat geklappt" (don't say
   "vertragen", "bewährt" for it): the dish worked with the substitute; tolerance stays
   "vertragen".

7. **Another substitute for one recipe** (picked in the sheet, kept per recipe). Under "Andere
   Möglichkeiten", a candidate that fits everyone of the party gets "Für dieses Rezept
   nehmen"; the sheet of a picked substitute says "Für dieses Rezept gewählt." with "Wieder
   den Vorschlag nehmen". Stored in `SubstitutePickStore` (`substitute-picks.json`, household
   folder, in `DataFiles`): recipe id, original key, substitute's German name; one pick per
   recipe and ingredient. The pick works like the ranking of decision 5, only stronger: the
   reader (`RankedRecipeQuery`) puts the picked candidate first for that recipe, before the
   household's balance, so the adapted view, the shopping list, the cooking mode and the
   nutrition note follow it, and a written variant (ADR 0034) is found by the new swaps like
   any other. It never decides tolerance: a party the pick does not fit (a guest with a milk
   allergy and a picked lactose-free cream) gets the next candidate that fits, and the verdict
   stays the same by construction. Only the recipe page offers the pick (the sheet knows the
   recipe there); the cooking mode and "Check an ingredient" keep the sheet as information.
   Rejected: a pick per person (the dish is cooked once for the table) and a written variant
   per pick (a derived view already shows the substitute; writing stays on request, 15c).

8. **A swap that changes only the dough or the coating keeps the food in its name.** "Glutenfrei
   Paniertes" does not say what to buy, and the shopping list added up breaded cutlets and breaded onion rings.
   `KnowledgeBase.NameWithFood` names it from the line at ingest: "Glutenfrei panierte Zwiebelringe",
   "Schnitzel mit glutenfreier Panade" (the line says "Schnitzel, paniert"), "Glutenfreier Apfelkuchen". Other
   languages put the food behind the translated name ("Gluten-free breaded pieces: Onion rings"), in
   German when `names.json` does not know it, as the line itself is shown then; never in brackets, because the
   adapted steps and the pantry cut a name there. The plain name stays for a food that names the grain
   ("Dinkelkuchen"), several bakes, or a line whose coating is on a second food ("Salat mit panierten
   Hähnchenstreifen"). The shown name may have lost that second food ("Reis, panierte Schnitzel" is shown as
   "Reis"), so the raw line decides whether the coating is on the shown one (`CoatsShownFood`): only when every
   other word is known to say how the food is cut or cooked; any unknown word may be the breaded food, and the
   plain name stays. The load is that of the plain name; the shelf goes by `shelved_as`
   ([data contract](../data-contract.md)). The check whether a person does not tolerate the substitute itself
   (`VerdictRule.IsRefused`) reads the shown name, so what the food is *without* stays out of it ("Apfelkuchen
   ohne Ei" gives "Glutenfreier Apfelkuchen"). A swap with a new name starts without experience and picks
   (decision 4), and a written recipe version for the old name is no longer shown until one is written
   for the new name: its key holds the substitute's name, as does the household's "stop using it", which moved
   keys would lose.

## Consequences
- 36b: one sheet component, `SwapTarget` gains an optional sheet trigger, texts in all
  locales, a sheet test in `e2e/tests/sheets.spec.ts` and a tap test on the phone profile.
  No DB, contract or ingest change.
- 36c: one store, one endpoint (form post with `data-enhance`, like "Vertragen?"), the
  ranking function and one optional parameter on the evaluation; the experience row in the
  sheet. No change to the verdict, `VerdictRule` or the stored flags.
- The recipe list's cached rows are untouched; ordering runs per request on the parsed
  candidates (a few per flag).

## Rejected alternatives
- **A substitute page or a substitute index:** a second place to look things up; #53 put
  the check into the search on purpose, and the sheet answers the question where it comes up.
- **Looking up the knowledge base at runtime** for more facts (all substitutes of an
  ingredient across recipes, curated "not for" lists): breaks the ingest/runtime split; the
  stored `Alternatives` already carry every candidate of the flag.
- **"Worked" per person, or inside `TriedEntry`:** whether a dish worked with oat cream is
  one result for the table; per-person tolerance already has its answer, and mixing them
  would let "did not taste right" look like "did not tolerate".
- **Hiding substitutes that did not work** or letting experience change the verdict: the
  traffic light stays about tolerance (CLAUDE.md, ADR 0006); a ranking can only change
  which working substitute is offered first.
- **Learning into the knowledge base** (household answers changing `substitutions.json`
  or the ingest order): one household's taste is not curated knowledge, and it would need
  a re-rating for everyone.
- **Asking after every cooking** (pop-up, reminder): the row sits in "Wie war's?" where the
  household already answers; reminders are wish 30 and opt-in.
