# Idea backlog

Prioritized backlog of the automatic development. Maintained by the idea agent
([idea-finder.md](idea-finder.md)); the developer agents pull the top free entries
in parallel ([developer.md](developer.md), section 4). Feature PRs do not change
this file (avoids conflicts), they name new ideas in the PR body.
The overall picture is in [`docs/product/feature-map.md`](../product/feature-map.md).
Ideas rejected entirely belong in [`docs/product/rejected.md`](../product/rejected.md).

**Score = (N + U) ÷ (A + R)**: N everyday benefit 1–5, U relation to the
unique selling point 0–2, A effort 1–5, R risk 0–2 (details in idea-finder.md).
An entry is reserved as soon as an open PR on `auto/<slug>` exists.
Before everything else come open issues `prod-error`, then `feedback` (from the app).
Every idea and wish starts with a short bold title of 2 to 6 words (`**Share a recipe**: …`);
the roadmap page in the app (`/entwicklung`, ADR 0022) shows only that title. Entries
under "Needs Marvin" read `- YYYY-MM-DD · **Title**: …` and go once they are settled.

## Marvin's wishes (always first, in this order)

As of 2026-12-08. Wishes 0a to 6b are done (see "Done"). Wishes 7a to 10d come from Marvin
asking for more intolerances (2026-12-08); shared scope, sources, accuracy and medical limits
for all of them are in [more-intolerances.md](../plans/more-intolerances.md) (read it before planning one).
Wishes 11a to 11e (prices and products from receipts and the chains' websites) are from 2026-12-08 too.
Fit, not bolt-on (Marvin, 2026-12-08): prices, products and receipts touch the list, the trip, markets and import. 11a therefore starts with a short plan (`docs/plans/receipts-prices.md`) and an ADR: where receipts, paid prices and products live in the information architecture and navigation (no new tab or button glued onto `/einkauf` without checking the whole shopping flow), how the receipt draft reuses the import drafts instead of a second draft system, and how `PaidPrice` grows (date, source, product) instead of a parallel store. Later stages follow that plan; when one no longer fits, update plan and ADR first.
Wishes 12a to 12h come from Marvin asking for nutrition values, a score and tracking
(2026-12-08); sources, scores and limits are in [nutrition.md](../plans/nutrition.md), 12a moves the diary,
the home of tracking, into the main navigation, and 12b (design and architecture) comes before
any nutrition code.
Wishes 48a to 48f (one shopping trip across several markets, Marvin 2026-12-08) extend the
market trip (#74), prices per market (#159) and the own walking order per market (#102)
instead of adding a second shopping flow: one list, each line may carry a market, the trip
becomes a sequence of markets. The usual market and product per item are 11c's household
memory (one store, set by hand, learned later); 48 only reads it as the default. Shopping together in different markets (42c, PR #196) reuses
48b's per-line market instead of its own split, and adds only who shops which part. No
guessed stock or shelf data: suggestions come only from the household's own prices, products
and receipts (#159, 11a to 11c) and from the kind of shop (drugstore, organic).
Rows without a dependency can be built in parallel. Wish 7· comes first for the rows that
add per-person options (Marvin, 2026-12-08: features are not bolted on, the app adapts).

| # | Slug | Wish | Depends on |
|---|---|---|---|
| 7· | `intolerance-settings-fit` | **Intolerance settings that scale** (fit stage, docs and design only): plan plus ADR for how a person's intolerance settings grow from a dozen chips to about 40 traits with per-trait options, before any of them is built: one picker for allergens, sugars, FODMAP groups and plant families (groups, search, common choices on top) instead of new sections; per-trait options such as "small amounts are fine" and test results from FODMAP reintroduction live inside the trait, not as a separate switch list; "low FODMAP" is a preset that ticks six traits, not a new concept; FODMAP phases reuse the diary phases (ADR 0025) instead of a second kind of phase; how the recipe's "why?" panel stays short with more traits. Phone mock-ups light and dark of the person page and the picker | |
| 7a | `fructose-hidden-sugars` | **Hidden fructose**: fructose and sorbitol in processed ingredients ("Fruktose-Glukose-Sirup" contains, "Glukose-Fruktose-Sirup" depends on the product, apple and pear juice, concentrates and "Dicksaft"), knowledge base and golden set only |  |
| 7b | `trait-dose` | **Small amounts are fine**: ingest stores an amount class per flag (`small`/`large`/`unknown`) from the amount per serving and a per-trait threshold from a published source; per person and trait a switch "small amounts are fine" (first fructose, sorbitol), the runtime skips `small` flags, `unknown` always counts. Flag contract change (`change-schema` skill, ADR, `flags_version`); the switch's place follows the fit stage | `intolerance-settings-fit` |
| 8a | `fodmap-groups` | **FODMAP groups**: traits `Fructans`, `Gos`, `Mannitol` (with fructose, sorbitol and lactose all six groups), choice "low FODMAP" per person avoids all six, each group also alone; substitutes garlic oil and green of spring onion; sources only published groups and public leaflets, never Monash app values | `intolerance-settings-fit` |
| 8b | `fodmap-phases` | **FODMAP phases**: elimination, reintroduction one group at a time with the diary's test-food marker, personal result per group into the profile; reuses the diary phases (ADR 0025), guidance only, with dietitian and doctor note | `fodmap-groups`, `intolerance-settings-fit` |
| 8c | `fodmap-dose` | **FODMAP per serving**: thresholds per serving for FODMAP groups where a published source gives one (a few almonds, a little avocado) | `trait-dose`, `fodmap-groups` |
| 9a | `salicylates` | **Salicylates**: trait for foods high in every source (dried herbs and spices, dried fruit, berries, tomato paste, mint, tea, wine); "why?" and sources say the data is less certain than SIGHI |  |
| 9b | `nickel` | **Nickel**: trait for foods low-nickel diets agree on (cocoa, soy, legumes, nuts, oats, whole grain, canned foods depend on the product); text: for diagnosed nickel allergy, content varies with soil and cookware |  |
| 10a | `single-tree-nuts` | **Single tree nuts**: eight sub-traits under nuts (like pork under meat), so "only hazelnut" works; generic nut mixes depend on the product; coconut, nutmeg, chestnut are counterexamples | `intolerance-settings-fit` |
| 10b | `nightshades` | **Nightshades**: trait for tomato, potato, peppers, chili, paprika powder, aubergine, goji, physalis; spice mixes depend on the product; black pepper and sweet potato are counterexamples |  |
| 10c | `legumes` | **Legumes**: trait for beans, lentils, peas, chickpeas, soy, peanut, lupin, fenugreek, on top of the allergen traits |  |
| 10d | `traits-picker-groups` | **Grouped allergy picker**: once "More" passes about 25 choices, group it (allergens, sugars and FODMAP, plant families, other) with a search field; common six stay on top; builds the picker the fit stage designed | `single-tree-nuts`, `intolerance-settings-fit` |
| 11a | `receipt-import` | **Prices from a receipt photo**: on `/einkauf` (or the trip), "Add receipt" takes a photo or a PDF (digital receipts from the chains' loyalty apps are PDFs with clean text). Reading runs as a background job in the Python strand like the photo import (ADR 0001, ADR 0011): with `ANTHROPIC_API_KEY` one vision call per receipt, without it only text PDFs and pasted text, parsed heuristically (line = name, amount, price; chain from the header; date). The result is a draft the household checks (lines, market, date) before saving; saving writes one `PaidPrice` per line and market with the receipt date. Privacy: the image is deleted once the draft exists; loyalty card numbers, payment card digits and cashier names are never stored; only lines, prices, market and date go into the household folder (backup and export). ADR first (receipt boundary, storage, privacy). | |
| 11b | `receipt-match` | **Receipt lines to ingredients**: match receipt lines ("M-Budget Vollmilch UHT 1l", "LF Milch") to shopping-list items and knowledge-base ingredients: heuristic normalisation (brand prefixes, abbreviations, sizes) plus a household-kept alias memory (receipt text to item, `receipt-aliases.json`); a line nobody could match is assigned once in the draft and remembered. Lines that are not food (bags, deposit, discounts) are skipped, discounts are netted into their line. | 11a |
| 11c | `preferred-product` | **Where we buy it and which product**: a lasting household memory per item: the usual market and the exact product (per market, for example a lactose-free milk brand at Coop), set and edited by hand on the list line first, later also suggested from receipts (11b) and prices; one shared store for the whole household, not per person (grows on the price entry as `receipts-prices.md` plans, inside the household folder of ADR 0027 so several households stay apart); when the item lands on the list it takes the usual market and shows the product, the trip shows the one for the chosen market. Pure display, no tolerance claim about the product (no medical promise); a product name that says "lactose-free" may give a small hint, never a different verdict. |  |
| 11d | `shop-sites-research` | **Check the chains' websites (research only)**: for Migros, Coop, Denner, Aldi Suisse, Lidl Switzerland, Volg, Spar and Farmy (and Edeka, REWE for Germany) check official APIs or open data, terms of use, robots.txt and how stable the product pages are; also open sources such as Open Food Facts (product names, barcodes; ODbL). Result: `docs/plans/shop-sites.md` with a verdict per chain (allowed and stable / only with permission / ruled out). Per-store availability is almost never public, note it per chain. Every chain ruled out entirely goes into `docs/product/rejected.md` with date and reason, and Marvin is told. Note: live prices were rejected on 2026-12-07 for lack of APIs; this re-check is per chain and does not reopen scraping against the terms. Docs only, no code. | |
| 11e | `shop-sites-import` | **Product data from cleared chains**: only for chains 11d marks as allowed and stable: an ingest job (Python, on a button press, rate-limited, tool character) fetches product name and current price for the items on the list and stores them next to the paid prices, marked as "from the shop's site" with date. Runtime reads only the stored data. If 11d clears no chain, this wish moves to Done as dropped (with the rejected.md rows from 11d). | 11d |
| 12a | `diary-tab` | **Diary in the main navigation**: the food diary (`/tagebuch`) becomes its own tab next to Plan and Shopping instead of sitting under Settings → Health, because it is daily use and will hold nutrition tracking; walk the whole navigation (five tabs on phones, top bar on desktop, tours, app-icon shortcut, help) and move what no longer belongs in Settings |  |
| 12b | `nutrition-design` | **Nutrition: design and architecture**: no code yet; ADR "nutrition as its own axis" (per-line amounts at ingest, runtime only sums and scales), where it lives (recipe page summary, list badge, diary totals, person settings, no new menu entry), phone mockups light and dark with the `ui-design` skill, so it fits in and is not bolted on ([nutrition.md](../plans/nutrition.md)) |  |
| 12c | `nutrition-ingest` | **Nutrition values at import**: BLS 4.0 (CC BY) as source, ingredient-to-food mapping in the knowledge base, amounts to grams, per-line values for original and substitute, coverage per recipe; contract change (`change-schema` skill), existing recipes via re-rating | `nutrition-design` |
| 12d | `nutrition-recipe-page` | **Nutrition per serving**: calm summary on the recipe page for "Today for" (energy, fat, saturates, carbs, sugars, fibre, protein, salt, share of reference intake), substitutes counted, "not counted" and estimate note | `nutrition-ingest` |
| 12e | `nutrition-scores` | **Nutri-Score and balanced plate**: letter from the 2023 Nutri-Score method (own badge, not the logo) and the "optimal plate" check, computed at ingest; per person choose which shows (or none), optional badge and filter in the list | `nutrition-ingest` |
| 12f | `nutrition-diary` | **Track nutrition in the diary**: logged meals keep the eaten portion's values, day and week totals per person against reference intake or an own target, totals in the doctor report; no second log | `nutrition-recipe-page` |
| 12g | `nutrition-export` | **Nutrition CSV export**: diary nutrients per meal and per day for a period, for spreadsheets and other tracking apps | `nutrition-diary` |
| 12h | `apple-health-shortcut` | **Add to Apple Health**: diary button opens a one-time iOS Shortcut with the meal as JSON, the shortcut writes the nutrients to Health; help page with set-up steps | `nutrition-diary` |
| 48a | `multi-market-design` | **Shop across markets: design**: no code; short plan (`docs/plans/multi-market.md`) plus ADR: a line's market lives on the line in `shopping-list.json` (empty = anywhere), the trip holds an ordered list of markets instead of one, `/einkauf` shows one section per market, each in that market's own walking order (#102, ADR 0024), "anywhere" lines last; how 11c's product per market, #159's prices and 42c (together in different markets) build on the same field; walk the whole shopping flow (list, trip, markets, share, Bring!, print, offline sync ADR 0017) so nothing is glued on; phone mockups light and dark with the `ui-design` skill |  |
| 48b | `line-market` | **Which market for each item**: per line a quiet "where" choice from the trip's markets; a new line takes the item's usual market from 11c's household memory (else the current trip market), and changing it can be kept as the new usual one; the list groups by market sections in their walking order, sharing, print and Bring! follow the sections | `multi-market-design` |
| 48c | `market-suggest` | **Suggested market per item**: per line a suggestion from the household's own data only, in this order: usual market and product (11c), lower last paid price (#159, receipts 11a), shop kind (lactose-free and free-from items to a drugstore or organic market when one is on the trip); the reason shows ("2.40 at Migros last time"), accept per line or all; pure ranking at runtime over stored data, never a stock claim | `line-market` |
| 48d | `multi-market-route` | **Route through the markets**: order the trip's markets (open now and closing soonest first, then distance), one "Route" link with all stops, the total per market and for the whole trip (#166) | `line-market` |
| 48e | `shop-kinds` | **Kind of shop**: markets carry a kind (supermarket, drugstore, organic) from the chain list in `markets.py`; chain chips group by kind, 48c uses it | `multi-market-design` |
| 48f | `own-market` | **Shops that are no chain**: add an Asian shop, farm shop or health-food store that the chain search does not find (tap on the map or by name and address) as a household market, so lines can go there too | `multi-market-design` |

## In progress (manual threads, do not duplicate)

Nothing open.

## Ready (sorted by score)

Rows with an open auto PR are reserved.

| Slug | Idea | N | U | A | R | Score | Depends on |
|---|---|---|---|---|---|---|---|
| `today-card` | **Today at a glance**: on the recipe list, a small card with today's planned dish(es) from the week plan, the party and their traffic light, plus a line for perishable ingredients of the next days ("Buy the salmon today for Thursday", trait from `fresh-fish-timing`); read-only over the plan and stored flags, hidden when nothing is planned (idea from #154; UX walkthrough: the plan is only reachable via the tab) | 3 | 1 | 2 | 0 | 2.0 | |
| `leftovers-cook-once` | **Cook once, eat twice**: when the same dish is planned on two days in a row, offer "plan as leftovers": the second day is marked as leftovers and the shopping list counts the amounts once (doubled) instead of two separate lines; the histamine hint from `leftovers-histamine` stays (freeze) (idea from #153) | 3 | 1 | 2 | 0 | 2.0 | |
| `import-open-drafts` | **Open drafts on the import page**: list unfinished drafts from photo, PDF or text (from `DraftStore`) with "Continue" and "Discard", so a draft is not lost when the person leaves the page (idea from #164) | 2 | 0 | 1 | 0 | 2.0 | |
| `perishable-cook-day-on-list` | **Cooking day on perishable lines**: once a list entry knows the planned day of its recipe, show "for Thursday: buy on the day or frozen" right on fish and minced-meat lines (idea from #154) | 2 | 2 | 2 | 1 | 1.3 | |
| `forget-remembered-aisle` | **Forget a remembered aisle**: a small "reset" in the move sheet when a remembered department is shown (idea from #155) | 1 | 0 | 1 | 0 | 1.0 | |
| `price-other-market` | **Compare market prices**: next to the current market's last price show the other known one ("Coop 2.80 · Migros 2.40") (idea from #159) | 1 | 0 | 1 | 0 | 1.0 | |
| `total-mixed-prices` | **Honest trip total**: mark the "together" line as partial when it mixes prices from other markets (review note on #159, idea from #166) | 1 | 0 | 1 | 0 | 1.0 | |
| `price-e2e-retry` | **Price E2E fully retried**: wrap the final "re-add and see the price" step of `shopping-prices.spec.ts` in `toPass` too, or use a line name no other spec clears (idea from #168) | 1 | 0 | 1 | 0 | 1.0 | |
| `extension-late-jsonld` | **Late recipe data in the extension**: re-check for a schema.org Recipe added after hydration on single-page portals (idea from #151) | 1 | 0 | 1 | 0 | 1.0 | |
| `extension-any-site` | **Traffic light on any site**: optional host permission per site from the extension's options page, so people add their own portals (check ToS stays with the person; idea from #151) | 2 | 1 | 2 | 1 | 1.0 | |
| `extension-list-badges` | **Badges on portal list pages**: batch lookup by `web-` ID for recipe cards whose links are known (idea from #151) | 2 | 1 | 3 | 1 | 0.8 | |
| `household-gate-required` | **Household lock only**: all stores now take the `HouseholdFolder` gate (ADR 0027 stage 3, #163–#174); make the gate parameter required and drop the `gate ?? new()` fallbacks in the remaining stores (profiles, groups, diary, accounts, markets, notes, walking orders, share, extras) | 1 | 0 | 1 | 1 | 0.5 | |
| `roadmap-titles-localized` | **Roadmap in the UI language**: `/entwicklung` shows the English backlog titles to German users; add optional per-slug title keys in `Locales/*.json` with the English title as fallback (UX walkthrough) | 1 | 0 | 2 | 0 | 0.5 | |
| `e2e-empty-favourites` | **E2E without favourites**: a second seeded household folder (or test-only reset) so specs cover the empty-favourites state without racing `walk-order.spec.ts` (idea from #158) | 1 | 0 | 2 | 0 | 0.5 | |

## Recent idea runs

| Date | Source | New entries |
|---|---|---|
| 2026-12-08 | UX walkthrough (demo data, phone and desktop, interaction check all calm; market favourite flow skipped without network; roadmap shows English titles in German UI); ideas for later from #151–#174 (offline department picks skipped, reserved by #175; one ID function done in #166); all 13 Ready rows to Done | 14 |
| 2026-12-08 | Feature map gaps (map almost complete; two histamine gaps in planning and shopping: leftovers and fresh fish); ideas for later from #121–#150 (skipped: print a week range and the sheet check on desktop, too little benefit for the CI time; partial substitute amounts need per-person portions first; diary hints already count meals without complaints); 25 merged entries to Done, `more-portals` reworded (extension traffic light, reserved by #151), feature map status fixed | 12 |
| 2026-12-07 | Duplication sweep (149 clones incl. tests, 2.3 %; 3 groups entered; dark tokens in `tokens.css` left alone on purpose, the two blocks must stay identical for auto and explicit dark; `app.css` repeats too small and scattered for one row); ideas for later from #93–#120 (`csp-enforce` held back: nothing reports CSP violations yet, so "ran clean" cannot be checked); 27 merged entries and wish 6b to Done | 8 |
| 2026-12-07 | Feature map gaps (own walking order per market still open); ideas for later from #34–#88; 33 merged entries and all wishes but 6b to Done, feature map status fixed | 15 |
| 2026-12-07 | Architecture check (manual review: SQLite concurrency, list performance, JSON stores, security headers) | 4 |
| 2026-12-07 | UX walkthrough (demo data, phone and desktop, all flows calm; group flow of the check skipped); ideas for later from #13, #18, #24, #25, #26; tastes, tolerated-it, offline mode to Done, manual threads #10, #19, #22, #24, #26 listed as in progress | 9 |
| 2026-12-07 | Feature map gaps (new public repo: wishes stage 3/4 to Done, `shopping-live` in progress #1; disclaimer only on the profile page, PDF export, a11y 🟡) | 3 |
| 2026-12-07 | Principles and quality (backup, PWA, a11y, error pages checked: a11y and error pages fine); ideas for later from #74, #75, #76; #74, #77 to Done | 7 |
| 2026-12-07 | Comparison with recipe, planner and histamine apps (web search); issue #70, review note #65; #52, #65, #69 to Done | 7 |
| 2026-12-07 | UX walkthrough (demo data, phone, all flows calm) plus issue #53, ideas from #62; M rows "Tolerated it?" and fructose/sorbitol added; 12 entries to Done | 9 |

## Manual only (protected paths, the automation must not)

- `sqlite-out-of-home`: remove the SqliteException from `Home.razor`, delete the exception in
  `LayerRulesTests.KnownSqliteLeaks` (architecture tests are protected).
- `drop-import-legacy-cap`: drop the `import_recipes.py` entry from `legacy_cap` in
  `scripts/guardrails.sh` now that the module is split (#137; guardrails are protected).

## Needs Marvin

Nothing open. (Login via Google/Apple was replaced by `accounts-passkeys` on 2026-12-07.)

## Done

- Upload the recipe DB to Fly via a script (#3)
- LLM decides borderline cases of the structural role at import (#4, review fixes #7)
- Browser extension talks to the online app (#5)
- Cooking context from the preparation steps (#6)
- Asynchronous import with a progress display (#7)
- Pipeline for fully automatic development (#8)
- Rating per person, profiles (#9)
- Extension tooling on TypeScript 7, Vitest 5, jsdom 31 (#29)
- Shopping list stage 1 (#26)
- Multilingual UI de/en/es and Swiss dialects (#36)
- Operations: backup, rollback, monitoring (#40)
- Recipe list: search, filters (time, favourites), sorting, favourites (#55)
- Import from any page, app installable (#50); photo, PDF, text, Instagram/TikTok, share target (#56)
- News after updates, tours, help (#49)
- Recipes and ingredient names translated (#54)
- Feedback button in the app (#57)
- Categories (#58), own note (#59), own photos and videos (#60)
- Delete a recipe with undo (#61), edit a recipe (#63)
- Diets and allergies stage 1, aged cheeses on the histamine side (#62)
- Filter by diet (#66)
- Red recipes: shopping list not as the main button (#52)
- Recipe page at a glance: one line per tricky ingredient (#65)
- Diets and allergies stage 2: setting per person (#69)
- Settings: "Add group" collapsed (#67)
- Shopping list stage 2: hand-over to Bring! (#74)
- Share the shopping list via an icon, plan for multiple logins (#77)
- Shopping list stage 3: favourite markets (#75) and stage 4: hints per chain (#76)
- Public repo with private data repo (#43; numbers up to here are from the archived repo)
- Re-rate recipes automatically after updates (#2)
- Open in Bring! with a single tap (#9), markets from fallback Overpass instances (#11)
- Offline mode for recipes and shopping list, criteria for native apps (#13)
- Tastes per person, stage 1 (#18)
- News entries with a tour first (#20)
- Recipes in Zurich and Bernese German (#23)
- "Tolerated it?" per person (#25)
- Shopping list live for everyone (#1), week plan (#26), fructose and sorbitol (#28)
- Vegan stays vegan with rennet (#31), share a recipe (#34), tastes on the list (#35)
- "Tolerated it?" on the list (#37), check off ingredients (#38), complete backup (#39)
- Disclaimer once (#40), print and PDF (#44), "Tolerated it?" after cooking (#45)
- Tolerable alternatives (#47), fill the week (#48), fish fillets (#51), less duplication (#52)
- Privacy notice (#54), diet texts (#55), version in the app (#56), app icon shortcuts (#58)
- Tour fixes (#59, #72), first-visit setup (#60), substitutes name the right people (#61)
- Cooking timers on the lock screen (#64), cooking mode (#24, #76), markets on a map (#22)
- Markets open now (#65), market notes (#67), market trip (#74), list by department (#78)
- Golden set (#69), own tolerance (#70), own recipes (#71), learn from "not tolerated" (#79)
- Servings scaled to "Today for", stored servings, quantities to Bring! (#33)
- Add items offline (#87), accessibility pass (#88), sign-out clears offline data (#10)
- Slim Bootstrap: obsolete, Bootstrap is no longer shipped
- Settings in sections (#91), SQLite WAL (#92), security headers (#93), duplication gate (#94)
- News card without vague link (#95), recipe list parsed once (#96), better logging (#97)
- Product hints for substitutes (#98), docs cleanup (#100), UI check covers groups (#101)
- Own walking order per market (#102, wish 6b), dislikes in every language (#103)
- Check an ingredient (#53), export everything as ZIP (#86)
- Common ingredient in "not tolerated" (#104), own tolerance as chips (#106), varied week (#107)
- Food diary with hints, doctor report and elimination phases (#105, #113)
- Oat cream in gratins (#109), tick off in the cooking mode (#110), people and access in one place (#114)
- Same market again (#115), times for own recipes (#116), empty states (#117)
- Substitute for most people (#118), delete your own account (#119), accessibility in CI (#120)
- Print shopping list and week (#121), diary without the DB (#123), partial substitute on the list (#124)
- Department for own entries (#125), weigh "Yes" answers (#128), less duplication (#129, #131, #132, #147)
- a11y gate on more pages and every sheet (#130, #150), choose market chains (#134), data contract (#135)
- Restore from the ZIP (#136), split the import module (#137), household folder stages 1–2 (#138, #146)
- Last paid prices and trip total (#139, #141), configurable CLI path (#140), untick all (#144)
- Week plan fail-safe query (#143), schema mismatch alert (#148), move a line to another aisle (#149)
- Leftovers hint (#153), buy fish fresh (#154), traffic light on more portals (#151), remembered aisle (#155)
- Default market from chains (#158), price per market (#159), cookie lifetime (#156), price E2E (#157)
- Shared test fixtures (#161, #168), CLI path follows the SDK (#162), one recipe ID function (#166)
- Household folder stage 3 for every store (#163, #167, #169–#174), restore own recipes and diary (#164, #165)
- `share-recipe-link` rejected (#133, see rejected.md)
