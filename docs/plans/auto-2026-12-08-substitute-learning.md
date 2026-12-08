# Substitutes that worked for us (wish 36c)

Status: built · 2026-12-08 · origin: automatic (developer agent, wish 36c)
Design: [substitutes-design](auto-2026-12-08-substitutes-design.md), decision in
[ADR 0056](../adr/0056-substitute-sheet-and-household-learning.md) (points 3 to 6). The
substitute sheet (36b, #339) is built in parallel; its "Bei euch" row reads this store later.

## Problem and benefit
Oat cream that split in the sauce last week is offered first again: the household learns
nothing about substitutes. One tap after cooking ("Hat der Ersatz geklappt?") lets the app put
the substitutes that worked for this household first, without touching the traffic light.

## Alternatives considered
- **Reorder inside `VerdictRule` / pass a preference into every evaluation call:** about 15
  call sites (recipe page, cooking mode, shopping list, week plan, diary nutrition, API) would
  each need the household's answers; one forgotten site would name a different substitute.
  Rejected for one reader that applies the order before any evaluation.
- **Hide substitutes that did not work:** could turn Yellow into Red (ADR 0056, rejected there).
- **Per person or inside "Vertragen?":** mixes taste with tolerance (ADR 0056).

## Fit (developer.md 4b)
- **Flow and navigation:** no new page or setting. The question is a section right below
  "Wie war's?" on the recipe page and on the cooking mode's last screen (open rows only), where
  the household already answers after cooking.
- **Concepts:** a household memory like the remembered aisle and the usual product (11c); the
  words keep "geklappt" apart from "vertragen" (glossary row in `docs/design/README.md` exists).
- **Design system:** reuses the "Wie war's?" row pattern (`.tried__row`, `.tried__state`,
  `.tried__quick` with two `btn--secondary` buttons, check and x icons); `aria-pressed` marks the
  stored answer. No new CSS.
- **Code architecture:** ranking is a pure function in Data (`SubstituteRanking`), the store
  lives in `Household/HouseholdStores` and `DataFiles` (backup, export, restore), the reader
  (`RankedRecipeQuery`) wraps the household's `IRecipeQuery` at registration, so every reader of
  a recipe detail sees the same order. Nothing in Domain, ingest or the DB contract changes.

## Design
- `SubstituteAnswer(Original, Substitute, RecipeId, On, Worked)` in
  `substitute-experience.json`; one answer per original, substitute, recipe and day (a second
  tap the same day replaces it). Keys: the flag's canonical name and the substitute's German
  display name.
- `SubstituteRanking.Orders(germanDetail, balance)` gives per flag the candidates sorted by
  balance ("worked" minus "did not work"), stable for ties; `Apply(detail, orders)` reorders
  `Alternatives`, moves the stored nutrition per candidate along (`nutrition_json` indexes
  candidates) and lets the suggestion follow the first candidate. Orders come from the German
  detail (the keys) and apply to the detail in the shown language (aligned lists).
- `RankedRecipeQuery` (Web) does this in `GetById`; lists, ingredient names, variants and
  "Check an ingredient" pass through.
- `RecipeSubstituteWorked` component: rows are the substitutes the party uses now plus the ones
  answered for this recipe (after a "no" the next one takes over, the answer stays visible).
  `POST /rezept/ersatz-geklappt` (antiforgery, `data-enhance`) stores only substitutes that
  belong to the recipe's flags.

## Architecture
Runtime only: file read plus a sort over the stored candidates. No LLM, no network, no
knowledge-base lookup. The verdict is unchanged by construction: it depends on whether some
candidate works, not on which one comes first (tested).

## Test strategy
- Data: `SubstituteRankingTests` (no experience = unchanged, a "no" picks the next working
  candidate, ties keep order, the only working candidate stays, verdict unchanged over several
  answer sets and parties, nutrition moves along, orders apply to a translated detail).
- Web: `SubstituteExperienceTests` (store replace per day and balance, broken file, reader in
  German and English, rows, `Belongs`), `DataFilesTests` (file listed).
- E2E `substitute-worked.fresh.spec.ts` on the phone (fresh household): answer, pressed
  state, second tap replaces, only working substitute stays, light unchanged.

## Risks
- A renamed substitute in the knowledge base loses its experience (key = German name): rare,
  accepted (ADR 0056).
- Two cached reads per recipe detail when the UI language is not German and the household has
  answers: cheap (row cache).

## Acceptance criteria
- "Hat der Ersatz geklappt?" shows below "Wie war's?" for the substitutes the party uses;
  "Ja" or "Nein" is stored and shown.
- After "Nein" for a substitute, another substitute that works for everyone is used on that
  recipe and every other recipe of the household (page, adapted view, shopping list, cooking
  mode); the verdict never changes; the only working substitute stays.
- Another household's answers never change this household's order (one store per household).

## Out of scope
- The "Bei euch" line in the substitute sheet (36b, #339): reads `SubstituteExperienceStore`
  once both are merged.
- Picking another substitute for one recipe by hand; notes on why it did not work.
