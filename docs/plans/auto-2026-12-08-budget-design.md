# Budget planning: design (wish 27a)

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 27a
(`budget-design`), direction 27 of [big-directions.md](big-directions.md#27-budget-planning).
Decision: [ADR 0044](../adr/0044-budget-from-paid-prices.md).
Mock-up: [`docs/design/mockups/budget.js`](../design/mockups/budget.js).

## Problem and benefit
Cooking around intolerances costs more (lactose-free products, fresh instead of preserved,
substitutes). Households want to see what a week of planned dishes will cost and plan within
a budget, without the app guessing prices. The household already notes what it pays
(prices per market, receipts); nothing turns that into a cost per recipe or week yet.

## Alternatives considered
- **Serving price from pack sizes or national averages:** a guess dressed as a number.
  Rejected (ADR 0044); per serving only with known pack sizes (27c).
- **Shop prices from websites:** rejected earlier (`docs/product/rejected.md`).
- **Cost on every recipe row, "cheapest first" sort, red/green budget colours, budget in
  `meal-plan.json`, per person or per month:** see ADR 0044, "Rejected alternatives".

## Fit (developer.md 4b)
1. **Flow and navigation:** cost matters when deciding to cook something and when planning
   the week, so it shows next to "Auf die Einkaufsliste" on the recipe page (the moment the
   cost is incurred) and as one line on `/woche` under the dates, where the budget is also
   set (a "Budget" link opening a sheet). "Fill the week" on the same page uses it. No new
   page, tab, header button or settings section; the shopping list keeps its trip total.
2. **Concepts:** no second price memory: `PaidPrice` and `ShoppingPriceStore.For` stay the
   only source, with the same "this trip's market first" rule as the list. The recipe's
   items are the lines `ShoppingList` already builds for "Auf die Einkaufsliste"; the week's
   items are those of "Woche auf die Einkaufsliste". The partial total wording reuses the
   list's "n von m" pattern (`Shopping.Prices.TotalPartial`). "Basics" is one stamp at
   ingest shared with the planned "skip what you have" sheet and the pantry staples, not a
   third list. The only new store is `plan-settings.json` for the weekly budget; the plan
   file stays a list of meals.
3. **Design system:** cost lines are the existing quiet `hint` text under a button; the
   budget sheet is the standard sheet (`sheet`, one `field` with `inputmode="decimal"`, a
   primary "Speichern" and a quiet "Kein Budget"); over-budget wording uses muted text, never
   the traffic-light colours. Nothing new for the `/design` catalogue except an example of a
   "sum line" (hint with tabular numbers) shared with the list total.
4. **Code architecture:** a pure `ShoppingCost` next to `ShoppingPriceStore.Total`
   (`Shopping/`), the budget store in `Planning/` with the plan, `WeekFill` takes an optional
   cost function and budget; the basic stamp is an ingest vocabulary like `departments.json`.
   Fits ADR 0001 (runtime arithmetic over stored data), ADR 0027/0036 (household folder),
   ADR 0004 (pages get data through services). Recorded in ADR 0044.

## Design

### Data
- `basics.json` (ingest, next to `departments.json`): stems of "usually at home" items
  (salz, pfeffer, öl, essig, wasser, zucker, mehl, getrocknete kräuter, gewürze). The line
  gets `basic: true` next to `department`; substitutes keep their own stamp. Contract
  change, older rows: no stamp, every line counts.
- `plan-settings.json` (household folder): `{ "weeklyBudget": 120.00 }`; absent = no
  budget. Store `PlanSettingsStore` (single record, write-then-move, household gate), listed
  in `DataFiles`, backup and export. Validation: same parsing and bounds as `PaidPrice`
  (`TryParse`, more than 0, below 10 000).

### Rule (runtime, pure)
- `ShoppingCost.Of(lines, prices, market)` → `(Sum, Priced, Unpriced, BasicsLeftOut)`:
  distinct item keys of the non-basic lines; priced = those with `ShoppingPriceStore.For`.
- Shown only when `Priced * 2 >= Priced + Unpriced` and `Priced > 0`; otherwise "Noch zu
  wenig Preise" (recipe page) or nothing (week line without any price).
- Week: lines of all planned meals from today to Sunday (party and portions per meal, as
  "Woche auf die Einkaufsliste"), items shared by meals once.
- `WeekFill` with a budget: inside each category rank, after green-only and variety rules,
  cheaper first (unknown = median of known); add suggestions while the running week cost
  stays within the budget; evenings left open get the hint "Budget erreicht, Rest von Hand
  planen".

### UI (draft wording, German; keys in `Locales/*.json` for all languages when built)
- Recipe page, under "Auf die Einkaufsliste": "Einkauf ca. 14.30 · 2 Zutaten ohne Preis"
  (that basics are left out is said in the help and the budget sheet, not on every recipe);
  full coverage drops the second part; too few prices: "Noch zu wenig
  Preise für eine Schätzung"; no price at all: no line.
- Week plan, under the dates: "Einkauf ca. 86.40 von 120 Budget" · link "Ändern"
  (accessible name "Budget ändern"); over:
  "Einkauf ca. 132.70, 12.70 über dem Budget"; without a budget: "Einkauf ca. 86.40" ·
  link "Budget festlegen"; without prices: only the link.
- Budget sheet: title "Budget pro Woche", field "Betrag" (no currency), hint "Gilt für jede
  Woche. Grundzutaten zählen nicht mit.", buttons "Speichern" and "Kein Budget".
- "Fill the week" hint with a budget: "… und bleibt möglichst im Budget".
- Help: question "Wie rechnet die App die Kosten?" with the rule (last paid price per item,
  whole packs, basics left out, nothing guessed).

## Architecture
- `ingest/daolicious_ingest`: `basics.json` + stamp in the departments step; contract
  `data/recipes-db-contract.json` (skill `change-schema`), re-rating picks it up.
- `DAOlicious.Data`: read `basic` into the line read model and `ShoppingEntry`.
- `DAOlicious.Web/Shopping`: `ShoppingCost` (pure, unit tests).
- `DAOlicious.Web/Planning`: `PlanSettings`, `PlanSettingsStore`, budget endpoint
  (antiforgery, self-posting form like the other plan forms), `WeekFill` overload.
- Components: `RecipeCost.razor` (recipe page, own file), `PlanBudget.razor` (week line and
  sheet).
- No new project, no network, no LLM.

## Stages
- **27b `budget-week`:** basic stamp (contract change), `ShoppingCost`, recipe-page line,
  week line, budget sheet and store, `WeekFill` preference, help answer, tour step on the
  week line. E2E (phone): note two prices, the recipe page shows the cost; set a budget on
  `/woche`, the line shows "von"; "Kein Budget" removes it.
- **27c `budget-per-serving`** (new row for the idea agent): optional pack size on
  `PaidPrice` from receipt lines or typed, share-of-pack line cost, cost per serving on the
  recipe page.

## Test strategy
- Unit: `ShoppingCost` (all priced, some unpriced, coverage below half, basics left out,
  duplicate items, market-first price), `PlanSettingsStore` (round trip, absent file, bad
  input), `WeekFill` with a budget (never above a better rank, never yellow over green,
  stops at the budget, unchanged without one, unknown cost as median).
- Ingest: `basics.json` stems match their lines and nothing else (counterexamples:
  "Ölsardinen" is not oil, "Zuckerschoten" is not sugar, "Pfefferminze" is not pepper).
- E2E (phone profile): the flows above in light and dark; sheet in `sheets.spec.ts`.

## Risks
- **Few prices, misleading sums:** the half-coverage rule and "ohne Preis" counts keep it
  honest; nothing is shown without prices.
- **Whole packs overstate a single recipe:** labelled "Einkauf" (what you buy), not "Kosten
  pro Portion"; per serving waits for pack sizes (27c).
- **Basic stems matching too much:** counterexample tests in the ingest, as for traits.
- **Budget pressure on food choice:** cost never changes the verdict or hides a recipe;
  "Fill the week" only reorders within the same rank.

## Acceptance criteria
- ADR 0044 accepted, plan and mock-up in the repo, ideas rows 27b and the new 27c match the
  stages.
- Mock-up rendered at 390 px in light and dark (recipe line, week line, budget sheet)
  without horizontal scrolling or console errors.

## Out of scope
- Any product code (27b, 27c).
- Monthly views, spending history, charts.
- Prices per serving before pack sizes exist; price comparison between markets beyond what
  the list already shows.
