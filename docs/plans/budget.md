# Budget planning: shopping cost from the household's paid prices

> Feature design, formerly ADR 0044 (2026-12-08). Open stages are in [`ideas.md`](../automation/ideas.md); once the feature is live, this plan is deleted and what lasts moves to `docs/features/`.

## Context
Wish 27 ([big-directions.md](../plans/big-directions.md#27-budget-planning)): plan the week
against what the household actually pays, with an estimated cost per recipe, an optional
weekly budget and "Fill the week" preferring cheaper recipes. The app already knows what the
household paid: `PaidPrice` in `shopping-prices.json` (one entry per item and market, noted by
hand or from a receipt, ADR 0030), and the shopping list shows a trip total
(`ShoppingPriceStore.Total`: sum of known prices, "n of m items").

Four things have to be settled before any code:

- **What a "cost" is.** A paid price is for what was bought (a pack of cream, a bag of
  rice), not for the 200 ml a recipe uses. Dividing by a guessed pack size would be a
  guess; live shop prices are rejected (`docs/product/rejected.md`).
- **Which lines count.** Salt, pepper and oil are on almost every recipe and almost never
  bought for it.
- **Where the budget lives** and who sees it, without a new tab or a second plan.
- **How "cheaper" enters "Fill the week"** without touching the traffic light (ADR 0006).

## Design
1. **Shopping cost, not a calculated serving price.** The cost of a recipe for a party is
   the sum of the last paid prices (`ShoppingPriceStore.For`, market of the current trip when
   there is one, as on the list) of the **items the recipe would put on the shopping list**
   for that party: the same lines as "Auf die Einkaufsliste" (substitutes applied, amounts
   scaled, `ShoppingList` in `DAOlicious.Data`), each item once, as a whole pack. The week's
   cost is the same over the week's planned meals from today on, items shared by several
   meals counted once, which is exactly what "Woche auf die Einkaufsliste" would add.
2. **Basics do not count.** Lines "usually at home" (salt, pepper, oil, water, vinegar,
   sugar, flour, dried herbs and spices) are left out of the sum and named as "ohne
   Grundzutaten". Which line is a basic is decided **at ingest**, like its store department
   (ADR 0024): a hand-kept vocabulary `basics.json` next to `departments.json` stamps
   `basic: true` on the stored line next to its department (contract change with the
   `change-schema` skill; older rows count every line until re-rated). The runtime only reads the stamp, no
   name lookup (ADR 0001). The same stamp serves the planned "skip what you have" sheet
   (`list-pick-ingredients`) and the pantry's staples (wishes 20 and 47); once the pantry
   exists, items it holds leave the sum the same way.
3. **Unknown stays unknown.** Items without a paid price are counted and shown ("2 Zutaten
   ohne Preis"), never estimated. A recipe whose priced items cover **less than half** of its
   counted items shows no amount at all ("Noch zu wenig Preise"), so a nearly empty price
   memory never pretends a cheap recipe. No currency is stored or shown, as for the prices
   today (the household knows its own); numbers use the UI culture.
4. **Per serving later, only with known pack sizes.** Stage 27c may add an optional pack
   size to `PaidPrice` (`Pack`: amount and unit, from the receipt line the matcher already
   reads, or typed); then a line costs `needed / pack × price` where the units convert
   (g/kg, ml/l, pieces), the whole pack otherwise, and the recipe page can show a cost per
   serving. Until then nothing is divided by servings.
5. **Pure arithmetic at runtime over stored data** (ADR 0001): a pure `ShoppingCost`
   helper next to `ShoppingPriceStore.Total` in `Shopping/` (lines + prices + basics →
   sum, priced, unpriced, basics left out), unit-tested; no network, no lookup beyond the
   household's own files.
6. **Where it shows.**
   - **Recipe page:** one quiet line under "Auf die Einkaufsliste": "Einkauf ca. 14.30 ·
     2 Zutaten ohne Preis". Hidden when the household has no paid price at all.
   - **Week plan (`/woche`):** one line under the week's dates: "Einkauf ca. 86.40" and,
     with a budget, "von 120"; over the budget in plain words ("12.30 über dem Budget"), in
     the muted text colour, never red or green (those belong to the traffic light). A
     link ("Ändern", or "Budget festlegen" without one) opens a sheet with one number field and "Kein Budget".
   - **Recipe list:** no cost on the rows (they already carry verdict, time and scores).
7. **Weekly budget: one number per household.** Stored in a new small household file
   `plan-settings.json` (`PlanSettings`, a single record, not a list: `meal-plan.json` stays
   the list of meals) in the household folder (ADR 0027, ADR 0036), in `DataFiles`, the
   backup and the export. It is a household setting, so it is set on `/woche`, not per
   person and not in the settings tab.
8. **"Fill the week" may prefer cheaper, never above fit.** With a budget set, `WeekFill`
   orders the candidates **within** the same category rank and after the green-only and
   variety rules by their cost (unknown cost sorts as the median of the known ones, so a
   recipe is not preferred for missing prices), and stops suggesting once the week's cost
   reaches the budget, leaving the remaining evenings open with a hint. Without a budget
   `WeekFill` is unchanged. Cost never changes a verdict, never hides a recipe and never
   ranks a yellow recipe above a green one.

## Consequences
- One new pure helper, one new household file with its store, one small contract change
  (`basic` per line, stamped at ingest like the department); no new dependency.
- The cost line depends on how many prices the household has noted; receipts (11a to 11c)
  make it useful quickly, a fresh household sees nothing until it notes prices.
- `docs/architecture.md` lists `plan-settings.json` with the other household files when
  stage 27b builds it.
- The pantry and the "skip what you have" sheet share the `basic` stamp instead of keeping
  their own list.

## Rejected alternatives
- **Cost per serving from guessed pack sizes or national average prices:** looks precise,
  is a guess; the app never guesses (principles item 1).
- **Shop prices from the chains' websites:** rejected before (live prices,
  `docs/product/rejected.md`); only the household's own prices count.
- **Cost on every list row and a "cheapest first" sort:** crowds the rows and competes with
  "Passende"; cheaper only matters when planning a week.
- **Budget per person or per month:** the household shops together and plans by week; a
  month view can sum weeks later if asked for.
- **Budget inside `meal-plan.json`:** that file is a list of meals read by several places;
  changing its shape for one number risks every reader.
- **Red or green for over or under budget:** those colours mean "fits" and "does not fit"
  in this app.

## Addendum 2026-12-08 (stage 27b, part 1)

- Point 1: the cost uses the **last price paid anywhere**, not the current trip's market,
  because a recipe page has no trip yet (see the plan).
- Point 2: the basics vocabulary reads only the item part of the canonical name or raw line
  (before a comma, "mit", "in", "und"), so "Thunfisch in Öl" stays counted; English "pepper"
  after a colour or chili word is the vegetable, counts fresh herb
  stems ("Rosmarinzweig", "Stängel") as bought, and leaves special products (almond flour,
  sesame oil, dextrose) counted; bare "Zucker", "Mehl", "Öl" are basics only as whole words.
  When basics were left out, the line says so ("ohne Grundzutaten"), but only when no
  ingredient without a price is named, so the phone line stays short.

## Addendum 2026-12-08 (stage 27c, cost per serving)

- Point 4 built: `PaidPrice.Pack` (optional `PackSize`: amount in g, ml or pieces). It is read
  only from what the receipt prints: the size in the line's name times the packs on the line
  ("Vollmilch UHT 1l  2  1.40  2.80" = 2000 ml for 2.80; "4x125g" = 500 g), or the weight of a
  weighed row ("0.512 kg x 2.90"). Prices typed by hand carry no pack; a line without a size
  stays unknown, nothing is guessed. The pack travels through the receipt check form (hidden
  field per matched row, and inside the value of a picked line) and is stored with the price.
- `ShoppingCost` sums the needed amount per item (lines in g/kg/mg, ml/cl/dl/l or pieces;
  "EL", "Bund", "Dose" do not convert) and, with a known pack in the same base unit, counts
  `ceil(needed / pack)` whole packs for the shopping sum and `needed / pack × price` as the
  used share. Without a pack, or when the units differ, the whole pack counts for both.
- The recipe page adds a line "Pro Portion ca. X" (used shares divided by the portions the lines are
  scaled to) only when the sum itself is shown and at least half of the priced items know
  their share, so a price of whole packs is never passed off as a serving price. The week
  shows no serving price.

## Amendment 2026-12-08 (wish 27b stage 2, part 1)

Point 7 is built as decided: `PlanSettingsStore` (`plan-settings.json`, one record) in the
household folder, in `DataFiles` and `deploy/restore-data.sh`; set on `/woche` in a sheet
(`POST /woche/budget`). The line shows "Budget 120.00 pro Woche", or how far the estimated
week is over it; with too few prices (point 3) it shows only the budget. Point 8 ("Fill the
week" by cost) follows as part 2 on the same field.

## Design stage plan

From the design stage (Budget planning: design (wish 27a)).

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 27a
(`budget-design`), direction 27 of [big-directions.md](big-directions.md#27-budget-planning).
Decision: [plans/budget.md](#design).
Mock-up: [`docs/design/mockups/budget.js`](../design/mockups/budget.js).

### Problem and benefit
Cooking around intolerances costs more (lactose-free products, fresh instead of preserved,
substitutes). Households want to see what a week of planned dishes will cost and plan within
a budget, without the app guessing prices. The household already notes what it pays
(prices per market, receipts); nothing turns that into a cost per recipe or week yet.

### Alternatives considered
- **Serving price from pack sizes or national averages:** a guess dressed as a number.
  Rejected ([plans/budget.md](#design)); per serving only with known pack sizes (27c).
- **Shop prices from websites:** rejected earlier (`docs/product/rejected.md`).
- **Cost on every recipe row, "cheapest first" sort, red/green budget colours, budget in
  `meal-plan.json`, per person or per month:** see [plans/budget.md](#design), "Rejected alternatives".

### Fit (developer.md 4b)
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
   ADR 0004 (pages get data through services). Recorded in [plans/budget.md](#design).

### Design

#### Data
- `basics.json` (ingest, next to `departments.json`): stems of "usually at home" items
  (salz, pfeffer, öl, essig, wasser, zucker, mehl, getrocknete kräuter, gewürze). The line
  gets `basic: true` next to `department`; substitutes keep their own stamp. Contract
  change, older rows: no stamp, every line counts.
- `plan-settings.json` (household folder): `{ "weeklyBudget": 120.00 }`; absent = no
  budget. Store `PlanSettingsStore` (single record, write-then-move, household gate), listed
  in `DataFiles`, backup and export. Validation: same parsing and bounds as `PaidPrice`
  (`TryParse`, more than 0, below 10 000).

#### Rule (runtime, pure)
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

#### UI (draft wording, German; keys in `Locales/*.json` for all languages when built)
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

### Architecture
- `ingest/daolicious_ingest`: `basics.json` + stamp in the departments step; contract
  `data/recipes-db-contract.json` (skill `change-schema`), re-rating picks it up.
- `DAOlicious.Data`: read `basic` into the line read model and `ShoppingEntry`.
- `DAOlicious.Web/Shopping`: `ShoppingCost` (pure, unit tests).
- `DAOlicious.Web/Planning`: `PlanSettings`, `PlanSettingsStore`, budget endpoint
  (antiforgery, self-posting form like the other plan forms), `WeekFill` overload.
- Components: `RecipeCost.razor` (recipe page, own file), `PlanBudget.razor` (week line and
  sheet).
- No new project, no network, no LLM.

### Stages
- **27b `budget-week`:** basic stamp (contract change), `ShoppingCost`, recipe-page line,
  week line, budget sheet and store, `WeekFill` preference, help answer, tour step on the
  week line. E2E (phone): note two prices, the recipe page shows the cost; set a budget on
  `/woche`, the line shows "von"; "Kein Budget" removes it.
- **27c `budget-per-serving`** (new row for the idea agent): optional pack size on
  `PaidPrice` from receipt lines or typed, share-of-pack line cost, cost per serving on the
  recipe page.

### Test strategy
- Unit: `ShoppingCost` (all priced, some unpriced, coverage below half, basics left out,
  duplicate items, market-first price), `PlanSettingsStore` (round trip, absent file, bad
  input), `WeekFill` with a budget (never above a better rank, never yellow over green,
  stops at the budget, unchanged without one, unknown cost as median).
- Ingest: `basics.json` stems match their lines and nothing else (counterexamples:
  "Ölsardinen" is not oil, "Zuckerschoten" is not sugar, "Pfefferminze" is not pepper).
- E2E (phone profile): the flows above in light and dark; sheet in `sheets.spec.ts`.

### Risks
- **Few prices, misleading sums:** the half-coverage rule and "ohne Preis" counts keep it
  honest; nothing is shown without prices.
- **Whole packs overstate a single recipe:** labelled "Einkauf" (what you buy), not "Kosten
  pro Portion"; per serving waits for pack sizes (27c).
- **Basic stems matching too much:** counterexample tests in the ingest, as for traits.
- **Budget pressure on food choice:** cost never changes the verdict or hides a recipe;
  "Fill the week" only reorders within the same rank.

### Acceptance criteria
- [plans/budget.md](#design) accepted, plan and mock-up in the repo, ideas rows 27b and the new 27c match the
  stages.
- Mock-up rendered at 390 px in light and dark (recipe line, week line, budget sheet)
  without horizontal scrolling or console errors.

### Out of scope
- Any product code (27b, 27c).
- Monthly views, spending history, charts.
- Prices per serving before pack sizes exist; price comparison between markets beyond what
  the list already shows.
