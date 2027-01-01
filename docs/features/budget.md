# Budget planning: shopping cost from the household's paid prices

> How the feature works and why. Formerly ADR 0044 and then the plan `docs/features/budget.md` (2026-12-08); kept as a feature description since all stages (27a to 27c) are live. The numbered points stay, so references such as "point 8" still hold.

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
   memory never pretends a cheap recipe. A household with one
   currency sees bare numbers. With two, everything is added up in its own and prices whose
   currency nobody knows stay out; the budget keeps the currency it was set in ([ADR 0102](../adr/0102-prices-in-two-currencies.md)). Numbers use the UI culture.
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
   - **Week plan (`/week`):** one line under the week's dates: "Einkauf ca. 86.40" and,
     with a budget, "von 120"; over the budget in plain words ("12.30 über dem Budget"), in
     the muted text colour, never red or green (those belong to the traffic light). A
     link ("Ändern", or "Budget festlegen" without one) opens a sheet with one number field and "Kein Budget".
   - **Recipe list:** no cost on the rows (they already carry verdict, time and scores).
7. **Weekly budget: one number per household.** Stored in a new small household file
   `plan-settings.json` (`PlanSettings`, a single record, not a list: `meal-plan.json` stays
   the list of meals) in the household folder (ADR 0027, ADR 0036), in `DataFiles`, the
   backup and the export. It is a household setting, so it is set on `/week`, not per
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
household folder, in `DataFiles` and `deploy/restore-data.sh`; set on `/week` in a sheet
(`POST /week/budget`). The line shows "Budget 120.00 pro Woche", or how far the estimated
week is over it; with too few prices (point 3) it shows only the budget. Point 8 ("Fill the
week" by cost) follows as part 2 on the same field.

## Amendment 2026-12-08 (wish 27b stage 2, part 2: point 8)

Point 8 is built (`WeekFill.Fill` with a `WeekFillBudget`, costs from `PlanCost`):
- A candidate's cost is `ShoppingCost.ForRecipe` for the party under "Today for", the same
  lines "Auf die Einkaufsliste" adds; it counts only when the sum is shown (point 3),
  otherwise it is unknown and counts as the median of the known costs (0 without any, so the
  order stays as without a budget and the fill never stops).
- Order: category rank, then Green before "Mit Anpassung" before "Ungeprüft", then what somebody dislikes last
  ([learned taste](../plans/learned-taste.md)), then cost, then the week's stable shuffle.
  Season and variety still choose among them as without a budget, so an in-season or varied
  dish may come before a cheaper one of the same rank.
- The week starts from the known prices of what is already planned from today (`PlanCost.Week`,
  the same sum as the week line). A pick that would take the week over the budget (season
  or variety can put a dearer dish first) gives way to a dish of an equally good category and verdict that fits,
  a disliked one only when no other does; the fill stops once none fits. A recipe's cost counts all its items, also those another meal of the week
  buys, so the fill rather stops early than goes over. The notice then says that the other
  evenings stay open (`?budget-full=1`).
- Exchanging a dish (`docs/features/week-fill.md`) does not look at the budget: the cost line shows it.
