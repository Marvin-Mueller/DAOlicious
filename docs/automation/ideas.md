# Idea backlog

Prioritized backlog of the automatic development. Maintained by the idea agent
([idea-finder.md](idea-finder.md)); the developer agents pull the top free entries
in parallel ([developer.md](developer.md), section 4). Feature PRs do not change
this file (avoids conflicts), they name new ideas in the PR body.
The overall picture is in [`docs/product/feature-map.md`](../product/feature-map.md).
Ideas rejected entirely belong in [`docs/product/rejected.md`](../product/rejected.md).

**Score = (N + 2·U) ÷ (A + R)**: N everyday benefit 1–5, U relation to the
unique selling point 0–2 (counts double since 2026-12-08), A effort 1–5, R risk 0–2 (details in idea-finder.md).
An entry is reserved as soon as an open PR on `auto/<slug>` exists.
Before everything else come open issues `prod-error`, then `feedback` (from the app).
Every idea and wish starts with a short bold title of 2 to 6 words (`**Share a recipe**: …`);
the roadmap page in the app (`/entwicklung`, ADR 0022) shows only that title. Entries
under "Needs Marvin" read `- YYYY-MM-DD · **Title**: …` and go once they are settled.

## Marvin's wishes (first in the breadth track, in this order)

As of 2026-12-08. Wishes 0a to 6b, 7a, 7·, 8a to 8c, 9a, 9b, 10d, 11a, 11b, 11c, 11d, 12a to 12h, 13a to 13e, 14a to 14d, 15a to 15d (15c stage 1), 16a to 16c, 17a, 17b, 17d, 18a, 18b, 19a to 19c, 20a to 20d, 21a to 21c, 22a, 22b, 23a, 23b, 24b, 24c, 25b, 26b (stages 1 to 3), 27b (stages 1 and 2 without the budget-aware fill), 27c, 28b, 28c, 29b, 30a, 31b, 32a, 32b, 34a, 34b, 35a, 35b, 36a to 36c, 37a, 38a, 39a, 40c, 41a, 17c, 17f (stage 1), 31c, 33b, 37b, 38b, 39b, 41b (stage 1) and the design rows 24a to 29a, 31a, 33a, 40a, 42a to 46a and 48a are done, 11e is dropped (see "Done"). Wishes 7a to 10d come from Marvin
asking for more intolerances (2026-12-08); shared scope, sources, accuracy and medical limits
for all of them are in [more-intolerances.md](../knowledge-base/more-intolerances.md) (read it before planning one).
Wishes 11a to 11e (prices and products from receipts and the chains' websites) are from 2026-12-08 too.
Wishes 12a to 12h come from Marvin asking for nutrition values, a score and tracking
(2026-12-08); sources, scores and limits are in [nutrition.md](../knowledge-base/nutrition.md), 12a moves the diary,
the home of tracking, into the main navigation, and 12b (design and architecture) comes before
any nutrition code.
Wishes 13a to 47b are direction-setting features Marvin approved on 2026-12-08 (product
scanner, eating out, rewritten recipes, personal thresholds, several households, native app,
seasonal, pantry, cooking for guests, voice, knowledge, meal prep, travel, kids, budget,
leftover recipes, sharing with a doctor, reminders, voting, monthly review, occasions,
techniques, rating, substitutes, surprise me, plate photo, course paths, cookbook pages,
step media, shopping together, our version, nutrient gaps, accessibility, restaurant memory,
restocking); shared rules, architecture
and order are in [big-directions.md](../plans/big-directions.md). Every feature starts with
its `a` row (design and architecture, docs only); all `a` rows are independent and can run
in parallel.
Wishes 48a to 48f (one shopping trip across several markets, Marvin 2026-12-08) extend the
market trip (#74), prices per market (#159) and the own walking order per market (#102)
instead of adding a second shopping flow: one list, each line may carry a market, the trip
becomes a sequence of markets. The usual market and product per item are 11c's household
memory (one store, set by hand, learned later); 48 only reads it as the default. Shopping together in different markets (42c) reuses
48b's per-line market instead of its own split, and adds only who shops which part. No
guessed stock or shelf data: suggestions come only from the household's own prices, products
and receipts (#159, 11a to 11c) and from the kind of shop (drugstore, organic).
Rows without a dependency can be built in parallel. Wish 7· comes first for the rows that
add per-person options (Marvin, 2026-12-08: features are not bolted on, the app adapts).

| # | Slug | Wish | Depends on |
|---|---|---|---|
| 15c· | `rewrite-llm-ui` | **Ask for the written version**: stage 2 of 15c (#260): request button on the adapted switch, one-time review card, the written steps in the adapted view, help, tour and E2E | |
| 17e | `households-share-recipes` | **Share vetted recipes**: send a recipe with own notes, photos and "tolerated" marks to another household's account; the receiver gets a copy; no public link | `households-invite` |
| 17f· | `households-delete` | **Delete a household**: 17f stage 2 (#338): the household's own admin, or household one, deletes a household after typing its name; memberships purged, its folder last (plan `docs/plans/public-readiness.md`) | |
| 17f·· | `households-ops` | **Watch the households**: 17f stage 3 (#338): household one sees per household created, accounts, recipes and size and can pause one; `/ops/status` shows volume use and household count against the limits; never more machines without Marvin | |
| 18c | `native-app-core` | **App on every device**: MAUI app for iOS, iPadOS, Android and macOS with sign-in, recipe list and page, shopping trip and cooking mode, native screens; CI builds and tests in simulator and emulator, Android APK and Mac build as artifacts; no paid account needed | `native-api` |
| 18d | `native-scanner` | **Scanner in the app**: native camera barcode scanning with torch for the product scanner | `native-app-core`, `scanner-ingest` |
| 18e | `native-widgets-health` | **Widgets and health apps**: iOS widgets and Live Activity for cooking timers (Swift extensions), Android widget, diary nutrition written to Apple Health and Health Connect (replaces the shortcut of 12h) | `native-app-core` |
| 18f | `native-watch` | **Cooking mode on the Watch**: small SwiftUI companion with steps and timers, fed by the phone app | `native-app-core` |
| 18g | `native-distribution` | **On your phone**: TestFlight and Play internal testing for the household; needs Marvin's Apple developer account (99 USD per year) and Google Play (25 USD once) | `native-app-core`, Marvin |
| 26b··· | `kids-help-steps` | **Kids can help**: 26b stage 4: steps children can help with are tagged at ingest and marked on the recipe page and in the cooking mode ([plans/kids.md](../plans/kids.md) point 5) | |
| 27b·· | `budget-fill` | **Fill the week within budget**: the rest of 27b stage 2 (#336): "Fill the week" orders candidates of the same rank by their cost and stops at `PlanSettings.WeeklyBudget` ([plans/budget.md](../plans/budget.md) point 8) | |
| 30b | `reminders-push` | **Reminders that save food**: daily bundled push from stored data; needs a VAPID key pair as a Fly secret, ask Marvin before creating it | `reminders-design`, Marvin |
| 31b· | `vote-swap-share` | **Swap and share a vote**: 31b follow-up (#308): swap a candidate through a pick mode ("Zur Abstimmung" on the recipe page) and share the vote card link (Web Share, copy fallback) | |
| 40b | `cookbook-source` | **From a book**: draft and recipe page show the book, author and page as source | `cookbook-design` |
| 41b· | `step-photos-own` | **Own step photos**: 41b stage 2 (#358): "Foto zu diesem Schritt" in the cooking mode and on the edit page, stored like recipe photos (ADR 0012 limits), shown instead of the source's picture ([plans/step-media.md](../plans/step-media.md)) | |
| 42b | `shop-together-same-market` | **Together in one market**: live ticks for everyone, aisles split between people, open items per person | `shop-together-design` |
| 42c | `shop-together-markets` | **Together in different markets**: lines split by market using each line's market from 48b (usual market from 11c, suggestion 48c), each person shops their part, live ticks | `shop-together-design`, `line-market` |
| 43b | `our-version` | **Our version**: save changes as the household's version, original stays one tap away | `our-version-design` |
| 44b | `nutrient-gaps` | **Gap hints in elimination phases**: calm weekly hint with covering recipes that suit the person | `nutrient-gaps-design`, `nutrition-diary` |
| 45b | `large-text` | **Large text**: setting for larger text, every page checked at 200 % | `a11y-plus-design` |
| 45c | `read-aloud` | **Read steps aloud**: read-aloud exists in the cooking mode since #281; 45c only adds what the a11y design asks for (e.g. read each new step aloud automatically, idea from #273) | `a11y-plus-design`, `voice-design` |
| 45d | `plain-language` | **Plain language**: simpler texts for verdict, "why" and disclaimer as a setting | `a11y-plus-design` |
| 46b | `restaurant-memory` | **Where it went well**: remember restaurants, orders and tolerance per person | `restaurant-memory-design`, `allergy-card` |
| 47a | `restock-design` | **Restock the basics: design**: no code; staples per household, low or used up in the pantry adds a quiet "restock" line, reminder only opt-in ([big-directions.md](../plans/big-directions.md#47-restock-the-basics)) |  |
| 47b | `restock` | **Never out of oat cream**: staples go onto the list when they run low | `restock-design`, `pantry-store` |
| 48b | `line-market` | **Which market for each item**: per line a quiet "where" choice from the trip's markets; a new line takes the item's usual market from 11c's household memory (else the current trip market), and changing it can be kept as the new usual one; the list groups by market sections in their walking order, sharing, print and Bring! follow the sections | `multi-market-design` |
| 48c | `market-suggest` | **Suggested market per item**: per line a suggestion from the household's own data only, in this order: usual market and product (11c), lower last paid price (#159, receipts 11a), shop kind (lactose-free and free-from items to a drugstore or organic market when one is on the trip); the reason shows ("2.40 at Migros last time"), accept per line or all; pure ranking at runtime over stored data, never a stock claim | `line-market` |
| 48d | `multi-market-route` | **Route through the markets**: order the trip's markets (open now and closing soonest first, then distance), one "Route" link with all stops, the total per market and for the whole trip (#166) | `line-market` |
| 48e | `shop-kinds` | **Kind of shop**: markets carry a kind (supermarket, drugstore, organic) from the chain list in `markets.py`; chain chips group by kind, 48c uses it | `multi-market-design` |
| 48f | `own-market` | **Shops that are no chain**: add an Asian shop, farm shop or health-food store that the chain search does not find (tap on the map or by name and address) as a household market, so lines can go there too | `multi-market-design` |

## In progress (manual threads, do not duplicate)

- None right now.

## Core track (about 70 % of the feature work)

Marvin, 2026-12-08: the core of the app (precise detection per person, more intolerances,
better substitutes, how sure a verdict is, and the quality that protects it) gets about 70 %
of the feature runs, the breadth features already planned the rest; nothing planned is
dropped. Rows with U = 2 and quality guards live here (idea-finder.md section 3); developers
pick the due track as in developer.md 4a and label core PRs `auto:core`. Rows with an open
auto PR are reserved.

| Slug | Idea | N | U | A | R | Score | Depends on |
|---|---|---|---|---|---|---|---|
| `tolerated-amount-edit` | **Change the tolerated amount**: a small stepper in the chip sheet changes "tolerated up to X g" instead of removing and adding the chip again (idea from #267) | 2 | 2 | 1 | 0 | 6.0 |  |
| `guests-seat-planned` | **Guests at a hand-planned dish**: a dish added by hand on `/woche` after guests answered does not seat them at its table (only answers and the vote winner do); call `GuestHost.Seat` from the week plan's add too, so the verdict covers the guests (idea from #354) | 2 | 2 | 1 | 0 | 6.0 |  |
| `salicylate-certainty-note` | **Less certain, said once**: when a person ticks salicylates, one quiet line under the chip says the data is less certain than the histamine list and to test their own threshold; same slot later for nickel and FODMAP (idea from #198) | 1 | 2 | 1 | 0 | 5.0 |  |
| `menu-pesto-pine-nuts` | **Pine nuts in pesto on menus**: the menu rating's hidden-ingredient table adds pine nuts to pesto dishes, so the new pine-nut choice reaches restaurant menus (idea from #301) | 1 | 2 | 1 | 0 | 5.0 |  |
| `unknown-lines-fit` | **Say what we do not know: plan**: today the ingest reports knowledge-base gaps only for scanned products (`ReportUnknown`); a recipe line the knowledge base does not know counts as harmless without a word. Plan (and ADR, the data contract changes) for storing unknown lines per recipe at ingest, showing them in the "why" ("not in our lists, check yourself"), whether an unknown defining line may stay Green, and a coverage count that feeds the knowledge-base work (core source C4) | 4 | 2 | 1 | 1 | 4.0 |  |
| `accuracy-audit` | **Accuracy audit on real recipes**: first run of core source C1 by hand: about 100 recipes from the supported portals (robots.txt, rate limit, nothing third-party committed), count unmatched lines, unknown ingredients, wrong canonical names, doubtful flags and roles; fix the small ones in the knowledge base with sources, start `docs/knowledge-base/accuracy-audits.md` with method and numbers, larger findings as ideas for later | 4 | 2 | 2 | 0 | 4.0 | Marvin |
| `fructose-sorbitol-values` | **Sorbitol and fructose amounts**: sorbitol per 100 g for apple, pear and stone fruit and fructose for mango, watermelon, agave syrup and dried fruit from a citable table, so "small amounts are fine" takes effect for sorbitol at all (idea from #192) | 3 | 2 | 1 | 1 | 3.5 |  |
| `verdict-golden-recipes` | **Golden recipes for every trait**: about 40 self-written recipes (own texts, German lines) covering every trait, the histamine and lactose boundaries and Green, Yellow and Red per sample profile (several people, small amounts, freshness), run through the real ingest in CI with the expected verdict and reasons; today the end-to-end set has five sample recipes (core source C1) | 3 | 2 | 2 | 0 | 3.5 |  |
| `pollen-food-fit` | **Pollen allergy and raw fruit: plan**: birch, grass and mugwort pollen allergies often cross-react with apple, stone fruit, hazelnut, carrot and celery, mostly only raw; plan whether this is a trait with a "raw only" state that uses the stored cooking context, which foods with which source, and where it sits in the picker (ADR 0029) (core source C2) | 3 | 2 | 1 | 1 | 3.5 |  |
| `substitute-audit` | **Substitutes checked one by one**: every entry in `substitutions.json`: `fixes` covers what it replaces, the substitute carries no trait it should avoid, it suits the cooking context (whipping, baking, sauce, raw), ratio with a source; a test per finding, bigger gaps as ideas for later (core source C3) | 3 | 2 | 1 | 1 | 3.5 |  |
| `nightshade-swaps` | **Swaps without nightshades**: substitutes where cooking allows (pumpkin or beetroot base for a tomato-free sauce, celeriac for potato in a mash), marked as noticeable, so nightshade recipes can turn Yellow instead of Red (idea from #201) | 2 | 2 | 1 | 1 | 3.0 |  |
| `why-amount` | **Amount on the "Why?" line**: "Parmesan: about 8 g per serving" next to a flagged line, for everyone, once grams per line are stored (ideas from #192 and #236) | 2 | 2 | 2 | 0 | 3.0 | `thresholds-ingredient` |
| `more-substitute-ratios` | **More substitute ratios**: ratios in `substitutions.json` where a source gives one, so more adapted lines scale their amount (agar-agar for gelatine needs a unit change first) (idea from #238) | 2 | 2 | 1 | 1 | 3.0 |  |
| `nutrition-golden-set` | **Grams checked against real lines**: a golden set of real ingredient lines with expected grams for `nutrition-foods.json`, like the trait golden set, so amount parsing cannot drift (idea from #227) | 1 | 1 | 1 | 0 | 3.0 |  |
| `unknown-lines` | **Say what we do not know**: build the plan of `unknown-lines-fit` (ingest, flags, verdict panel, help, re-rating picks old rows up) | 4 | 2 | 2 | 1 | 2.7 | `unknown-lines-fit` |
| `nut-oils-note` | **Nut oils**: a short note on walnut and hazelnut oil that refined and cold-pressed oils differ for nut allergies, with a source; no change to the rating (idea from #200) | 1 | 2 | 1 | 1 | 2.5 |  |
| `scanner-label-photo` | **Photograph the label**: for an unknown barcode or a product without a German ingredient list, "Photograph the label" reuses the photo draft (ADR 0011) to read the list into a product draft the household checks (idea from #217) | 3 | 2 | 2 | 1 | 2.3 | `scanner-camera` |
| `scanner-traces` | **Avoid traces too**: per person and allergen, "also avoid traces" counts "may contain" statements of scanned products; recipes stay unaffected (idea from #217) | 3 | 2 | 2 | 1 | 2.3 | `scanner-ingest` |
| `product-basics-kb` | **Label basics known**: knowledge-base entries with sources for neutral label lines (water, salt, sugar, starch) and the additives the SIGHI list rates, so scanned products are not "unknown" for trivial lines; before the scanner answers in the shop (idea from #235, ADR 0032) | 3 | 2 | 2 | 1 | 2.3 |  |
| `base-recipes-fit` | **Our basics inside recipes**: plan and ADR: a recipe line such as "vegetable stock" or "pesto" can point to one of the household's own basic recipes, and the line then carries that recipe's stored flags (homemade stock without yeast extract keeps a soup Green); merged at re-rating, not at runtime; how shopping, portions and the cooking mode follow; phone mock-ups (comparison with Mela and Paprika linked recipes) | 3 | 2 | 2 | 1 | 2.3 |  |
| `substitute-pick-per-recipe` | **Another substitute for this recipe**: from the sheet's "other options", pick a different substitute that is kept for this recipe on the variant model of 15a (ideas from #321 and #339) | 3 | 2 | 2 | 1 | 2.3 |  |
| `glossary-check` | **Same word, checked**: a test reads `Locales/de.json` and fails on the glossary's "Don't say" words (allow-list for real exceptions); first fixes: "Profil" in seven texts of the tolerated-it and diary hints becomes the person's settings ("bei Robin unter „Verträgt nicht“"), tour title "Besuch zum Essen" becomes "Gäste" (principles and quality check) | 2 | 0 | 1 | 0 | 2.0 |  |
| `a11y-ci-remaining-pages` | **Accessibility check on every page**: the axe gate in `e2e/tests/a11y.spec.ts` skips the group page, edit recipe, the import draft, the menu draft, "At home" (`/einkauf/zuhause`), the guest form and invite pages, sign-in, offline and not-found pages; add them in light and dark (principles and quality check) | 2 | 0 | 1 | 0 | 2.0 |  |
| `e2e-first-run-more` | **First-run E2E for plan and list**: use the fresh household (`*.fresh.spec.ts`) for the empty week plan and the empty shopping list on the phone (idea from #215) | 1 | 0 | 1 | 0 | 1.0 |  |
| `unit-words-drift-test` | **Unit words in sync**: a test that compares the C# unit word list of the shopping list with `_UNIT_PATTERNS` in the ingest (idea from #329) | 1 | 0 | 1 | 0 | 1.0 |  |

## Ready (breadth track after Marvin's wishes, sorted by score)

Rows with an open auto PR are reserved.

| Slug | Idea | N | U | A | R | Score | Depends on |
|---|---|---|---|---|---|---|---|
| `consolidate-recipe-feedback` | **One "How was it?" card**: the recipe page shows "Wie war's?" (tolerated and stars) and below it a second card "Hat der Ersatz geklappt?", while the help already says the substitute question sits under "Wie war's?"; put one row per substitute inside the same card, the same on the cooking mode's last screen, so after cooking there is one place to answer (coherence check) | 3 | 1 | 1 | 0 | 5.0 |  |
| `pantry-substitute-match` | **Substitute at home counts**: for Yellow recipes "Cook with what I have" checks the pantry against the marked substitute instead of the original line, so lactose-free cream at home covers the cream line (idea from #297) | 2 | 1 | 1 | 0 | 4.0 |  |
| `substitute-sheet-cooking` | **Substitute sheet while cooking**: the step's substitute line in the cooking mode opens the same substitute sheet as the recipe page (component exists since #339) | 2 | 1 | 1 | 0 | 4.0 |  |
| `today-card-cooked` | **Cooked it from the card**: a "Cooked" tap on today's dish in the today card logs it in the food diary for the party, same entry as after the cooking mode (idea from #177) | 2 | 1 | 1 | 0 | 4.0 |  |
| `thaw-in-fridge` | **Thaw in the fridge tonight**: the today card says "frozen fish for tomorrow: move it to the fridge tonight" for fish and minced meat planned tomorrow; thawing at room temperature lets histamine build up (also frozen portions from the meal prep plan, idea from #288; idea from #177, trait from `fresh-fish-timing`) | 2 | 1 | 1 | 0 | 4.0 |  |
| `articles-links` | **Why articles everywhere**: link the knowledge articles also from "Check an ingredient", the trait picker in the person settings and the kitchen card, reusing `ArticleTopics` (ideas from #274 and #287) | 2 | 1 | 1 | 0 | 4.0 |  |
| `today-opened-past` | **Opened too long**: the today card names opened pantry items past their guide value from `storage-rules.json` (histamine builds up in opened packs) (idea from #331) | 2 | 1 | 1 | 0 | 4.0 |  |
| `freezer-storage-times` | **Too long in the freezer**: storage times for frozen dishes in `storage-rules.json` with a source, a quiet hint on frozen rows in "At home" (idea from #331) | 2 | 1 | 1 | 0 | 4.0 |  |
| `mild-list-marker` | **"Hot" in the list**: a quiet marker on recipe list rows with a hot line when "Today for" includes someone who likes it mild (idea from #335) | 2 | 1 | 1 | 0 | 4.0 |  |
| `our-version-after-cooking` | **Keep it as our version**: the cooking mode's last screen offers "save as our version" and takes the step notes over (idea from #355) | 2 | 1 | 1 | 0 | 4.0 | `our-version` |
| `restaurant-ask-next-morning` | **Tolerated it? next morning**: open restaurant orders ask "Vertragen?" on the Today card the next morning, like owed recipe answers (idea from #360) | 2 | 1 | 1 | 0 | 4.0 | `restaurant-memory` |
| `travel-words-more` | **More words in travel packs**: single tree nut kinds, pine nuts and FODMAP groups in the label word packs under the kitchen card (idea from #292) | 1 | 1 | 1 | 0 | 3.0 |  |
| `substitute-sheet-counts` | **How often it worked**: the substitute sheet shows "worked 2×, not 1×" for the household from `SubstituteExperienceStore` (idea from #341) | 1 | 1 | 1 | 0 | 3.0 |  |
| `consolidate-shopping` | **One plan for the Shopping tab**: the tab grows piece by piece (list, trip, markets and map, paid prices, receipts in #204/#220, my product, scanner, pantry "At home", now also cost per week and the freezer; the "List · At home" switch of #268 is given), and each design row picks its own place; one short plan (`docs/plans/shopping-tab.md`) with phone mock-ups decides the tab's parts (list, trip, at home) and moves markets, prices and receipts behind one "Markets and prices" page, which 11a, 11c, 13a and 20a then follow (coherence check) | 4 | 1 | 2 | 0 | 3.0 |  |
| `cook-day-in-share-print` | **Cooking day in shared list**: the "for Thursday: buy on the day or frozen" note also in the shared text and print view of the list (idea from #182) | 1 | 1 | 1 | 0 | 3.0 |  |
| `print-version-name` | **Print says which version**: the print view names the adapted version in its header ("Adapted for …") (idea from #261) | 1 | 1 | 1 | 0 | 3.0 |  |
| `mild-note-cooking-mode` | **Hot note at the step**: the "Hot for …" note also at the cooking mode step that adds the hot line (idea from #335) | 1 | 1 | 1 | 0 | 3.0 |  |
| `menu-questions-fullscreen` | **Questions full screen**: "Show full screen" for one dish's questions on the menu card, like the kitchen card (idea from #294) | 1 | 1 | 1 | 0 | 3.0 |  |
| `consolidate-week-day-actions` | **Calmer empty week**: since occasions (#351) every free day of `/woche` shows three equal links, "+ Rezept", "Anlass" and "Gäste einladen", eighteen links on an empty week; keep "+ Rezept" per day and move "Occasion" and "Invite guests" into the day's sheet (and onto a planned dish), so a day reads as one action (coherence check) | 3 | 0 | 1 | 0 | 3.0 |  |
| `list-pick-ingredients` | **Skip what you have**: "Add to shopping list" opens a short sheet with the lines (substitutes already applied) to untick what is at home; salt, pepper, oil and water start unticked; first step before the pantry (wish 20) can preselect (common in list apps) | 3 | 1 | 2 | 0 | 2.5 |  |
| `consolidate-recipe-actions` | **One action row on the recipe page**: today "Add to shopping list", "Add to week plan" and "Print" stack as three buttons above the ingredients, "Cook step by step" sits further down and share at the top; target: one row with cook, list and plan, print and share behind "More", and the Original/Adapted switch moves to the ingredients heading it changes (coherence check) | 3 | 1 | 2 | 0 | 2.5 |  |
| `roadmap-titles-backfill` | **Roadmap titles in German and Spanish**: `Locales/roadmap/*.json` has titles for about 35 entries; wishes 13a–48f and most Ready rows show English titles in the German UI; translate them and drop lines of entries in Done (idea from #214) | 2 | 0 | 1 | 0 | 2.0 |  |
| `consolidate-settings-order` | **People and groups together**: in Settings the account block ("Access") sits between People and Groups; put groups right under people and the account below them, next to App (coherence check) | 2 | 0 | 1 | 0 | 2.0 |  |
| `diary-tab-badge` | **Dot on the Diary tab**: a small dot on the tab in the evening when a meal planned for today is not logged yet (idea from #207) | 2 | 0 | 1 | 0 | 2.0 |  |
| `plan-notes` | **Notes in the week plan**: a free-text entry per day and meal ("eating out", "at grandma's"); "Fill the week" skips those slots, the shopping list ignores them (common in planner apps) | 2 | 0 | 1 | 0 | 2.0 |  |
| `plan-calendar-export` | **Week plan into the calendar**: download the planned week as an `.ics` file (dish, meal time, party), no subscription link (common in planner apps) | 2 | 0 | 1 | 0 | 2.0 |  |
| `cook-once-portions` | **Cook for leftovers on the recipe page**: opened from a cooking day marked "cook once", the portions start at the planned total (idea from #180) | 2 | 0 | 1 | 0 | 2.0 |  |
| `import-autosave` | **Drafts saved while typing**: the import check page stores its fields on blur, so leaving mid-edit loses nothing (idea from #181) | 2 | 0 | 1 | 0 | 2.0 |  |
| `plan-repeat-week` | **Repeat a week**: "Repeat" on a past or the current week copies its dishes and parties into the next free week, skipping slots that are taken (feature map gap, common in planner apps; today every dish is planned anew) | 2 | 0 | 1 | 0 | 2.0 |  |
| `fill-week-freezer` | **Freezer first**: "Fill the week" offers frozen portions before suggesting new cooking (idea from #275) | 2 | 0 | 1 | 0 | 2.0 |  |
| `plan-swap-dish` | **Swap two dishes**: when the target slot of "Move" is taken, the sheet offers "Swap" instead of refusing (idea from #311) | 2 | 0 | 1 | 0 | 2.0 |  |
| `pantry-scan-from-home` | **Scan from "At home"**: a scan button on the "At home" page opens the scan sheet with "put away" as the main action (idea from #286) | 2 | 0 | 1 | 0 | 2.0 |  |
| `recipe-cooked-history` | **When did we last cook it?**: a quiet line on the recipe page "cooked 3 times, last on 12 November" from diary meals and the cooking mode's end, plus a list sort "not cooked for a while" (comparison with Paprika and Plan to Eat; ideas from #309) | 2 | 0 | 1 | 0 | 2.0 |  |
| `diary-empty-hints` | **One empty state in the diary**: an empty diary shows the "Hints" card with zero counts, "Report for the doctor" and "Monthly review" above its own empty state; show them only once there is a first entry (coherence check) | 2 | 0 | 1 | 0 | 2.0 |  |
| `freezer-in-out` | **Freezer from cooking and diary**: the cooking mode's end sheet can put leftover portions into the freezer, and logging a frozen dish in the diary takes a portion out (ideas from #306) | 2 | 0 | 1 | 0 | 2.0 |  |
| `techniques-more` | **More how-tos**: short how-to texts for folding in, deglazing, blind-baking, blanching and whipping egg whites, tagged like #326 (idea from #326) | 2 | 0 | 1 | 0 | 2.0 |  |
| `surprise-one-evening` | **Surprise me for one evening**: "Überrasch mich" in a day's "Rezept wählen" sheet for a single slot (idea from #342) | 2 | 0 | 1 | 0 | 2.0 | `surprise-week` |
| `liked-by-everyone-line` | **Liked by everyone**: a quiet line in the recipe page header when everyone of the party rated it 4 or 5 stars (idea from #319) | 2 | 0 | 1 | 0 | 2.0 |  |
| `leftovers-from-pantry` | **Take from "At home"**: in "I still have", one tap fills the words from opened pantry items (idea from #303) | 2 | 0 | 1 | 0 | 2.0 |  |
| `receipt-share-target` | **Share a receipt PDF to the app**: the share target accepts a PDF from a chain's app and opens the receipt page with it (idea from #315) | 2 | 0 | 1 | 0 | 2.0 |  |
| `timeline-start-cooking` | **Cook from the timeline**: a dish's line in the occasion timeline opens its cooking mode (idea from #351) | 2 | 0 | 1 | 0 | 2.0 |  |
| `book-filter` | **Everything from this book**: a filter or search for recipes whose source is one book (`Book.Title`) (idea from #345) | 2 | 0 | 1 | 0 | 2.0 | `cookbook-source` |
| `menu-text` | **Pasted menu text**: text copied from a restaurant website as a second, AI-free input for the menu rating, same draft and answers as the photo (idea from #218) | 2 | 1 | 2 | 0 | 2.0 | `menu-photo` |
| `shopping-units-translated` | **Units in the UI language on the shopping list**: in English and Spanish the shopping list shows the German units of the parsed lines ("Garlic 1 Zehe", "Butter 0.5 EL") while the recipe page shows the translated line ("1 clove of garlic"); map the parsed units (EL, TL, Zehe, Prise, Bund, …) to locale keys at display time, amounts stay as stored (found while refreshing the README screenshots) | 2 | 1 | 2 | 0 | 2.0 |  |
| `pantry-offline` | **"At home" offline**: pantry changes (item sheet, used up, cooked sheet) go through the outbox with explicit states (ADR 0017), so "At home" works in the cellar (idea from #324) | 3 | 0 | 2 | 0 | 1.5 |  |
| `card-languages-more` | **More kitchen card languages**: reviewed Greek, Turkish and Thai cards, the gate for more travel cuisines (idea from #276) | 2 | 1 | 2 | 1 | 1.3 |  |
| `course-path-fodmap` | **Low-FODMAP starter path**: a second course path linked from the FODMAP phase in the diary (idea from #344) | 2 | 1 | 2 | 1 | 1.3 | `course-paths` |
| `remembered-aisles-settings` | **Remembered aisles in the settings**: list all remembered items with "forget" per row (idea from #183) | 1 | 0 | 1 | 0 | 1.0 |  |
| `cheapest-last-time` | **Cheapest last time**: mark the lowest of the shown market prices subtly when the difference is notable (idea from #184) | 1 | 0 | 1 | 0 | 1.0 |  |
| `fallback-price-market` | **Market on fallback prices**: in "Note prices", a small market name next to a placeholder price from another market (idea from #185) | 1 | 0 | 1 | 0 | 1.0 |  |
| `design-tokens-export` | **Same tokens in the app**: CI generates a MAUI resource dictionary and a JSON token file from `tokens.css`, so web and native app cannot drift; needed before 18c (idea from #242) | 1 | 0 | 1 | 0 | 1.0 |  |
| `plan-season-leaf` | **In season in the week plan**: the leaf next to a planned dish when it is in season that week (idea from #283) | 1 | 0 | 1 | 0 | 1.0 |  |
| `signed-in-apps` | **Signed-in apps**: native app device tokens listed with "Sign out" next to the extension token on the person page (idea from #264) | 1 | 0 | 1 | 0 | 1.0 |  |
| `receipt-unmatched-add` | **Price from a leftover receipt line**: tap a receipt line no item took to note its price under a typed item name (idea from #204) | 1 | 0 | 1 | 0 | 1.0 |  |
| `recipe-cost-child-portions` | **Recipe cost with child portions**: the recipe page's cost line uses `PortionsToBuy` like the list (idea from #333) | 1 | 0 | 1 | 0 | 1.0 |  |
| `last-price-pack` | **Price with its pack**: the last paid price on the list names the pack ("last 1.40 for 1 l") (idea from #318) | 1 | 0 | 1 | 0 | 1.0 |  |
| `market-ids-links` | **Market links survive a rename**: our product per market (11c) and paid prices (#159) point to the market's id instead of its name, so renaming a favourite keeps them; before 48b builds on them (idea from #365) | 2 | 0 | 1 | 1 | 1.0 |  |
| `household-name-settings` | **Which household am I in?**: Settings shows the household's name once there are several (idea from #325) | 1 | 0 | 1 | 0 | 1.0 |  |

## Parked breadth ideas

New breadth ideas wait here while the core track is not healthy (idea-finder.md section 4);
they move to "Ready" once it is. One line each: `slug`: title and source.

- None yet.

## Recent idea runs

| Date | Source | New entries |
|---|---|---|
| 2026-12-08 | Feature map gaps with a coherence check, 22:00 UTC (13 PRs since 12:50, occasions and course paths new; demo data, phone and desktop, recipes, week, shopping, diary, settings, help: occasions made the empty week's day row three equal links, `consolidate-week-day-actions` reworded and raised; diary double empty state and settings order still open; knowledge stays in help by ADR 0041); feature map: planned rows for wishes 42 to 48 added; README checked: vote on tonight's dish and the course path added, images not regenerated (no visual change in walked pages); ideas for later from #325–#367 (skipped: timeline print and line focus, too little benefit; calcium row and the avoid-for-good comparison, part of 44b; guest ticking link and live line claims, security change and no demand; map point for restaurants, [plans/restaurant-memory.md](../plans/restaurant-memory.md)); wishes 17f and 41b split into their next stages, 13 wish rows and one Ready row to Done. Architecture check due from 2026-12-10, duplication sweep not due; source 2 (UX walkthrough) next | 9 |
| 2026-12-08 | Principles and quality with a coherence check, 12:50 UTC (about 30 feature PRs since 10:45; demo data, phone and desktop, recipes, recipe page, week, shopping, at home, markets, diary, eating out, settings: two feedback cards after cooking (`consolidate-recipe-feedback`), seven "Invite guests" links on an empty week, diary report and monthly review shown before any entry; settings order and "How we rate" already rows; axe gate misses "At home" and the guest pages); README not changed (feature list still matches, no visual change in walked pages worth new images); ideas for later from #284–#348 (skipped: keeping the plate photo and remembering the report choice, rejected in [features/plate-photo.md](../features/plate-photo.md) and the care-share design; `?since` 304 for the app API, no native client yet; drinks for the guest menu and weekend lunch votes, too vague or too small; step thumbnails in print, too little benefit; a golden test over real stored recipes, real data stays out of CI; import jobs per household, part of 17c #325); 31 wish rows and one Ready row to Done. Architecture check due from 2026-12-10, duplication sweep not due; source 5 skipped until then, so source 1 (feature map gaps) next | 23 |
| 2026-12-08 | Comparison with recipe managers and allergy apps, 10:45 UTC (web search: Paprika, Mela, Crouton, Plan to Eat, Fig, Spokin; scanner, party check, kitchen card, restaurant memory and voice exist or sit in wishes; new: cooked history, own basic recipes inside recipes); coherence check again after 12 feature PRs since 10:00 (demo data, phone and desktop, list, week, shopping, at home, diary, settings, recipe page: no new overlap; the recipe page's growing feedback block is already one "How was it?" row in [features/rating.md](../features/rating.md); open rows `diary-empty-hints`, `consolidate-settings-order` and `about-text-all-traits` still apply); README checked: children's portions added to "Cooking for", images not regenerated (no visual change in the walked pages); ideas for later from #241–#321 (skipped: unmerged #306, #308, #313, #315, #321 until they land; translated pantry matching and synonyms, German-only household for now; per-person dish breakdown on menus, part of 14d; stars from the diary, after 35b); follow-up stages of 20d, 26b and 27b added; 12 wish rows and two Ready rows to Done. Architecture check due from 2026-12-10, duplication sweep not due; source 4 (principles and quality) next | 11 |
| 2026-12-08 | UX walkthrough together with the coherence check, 10:00 UTC (about 45 PRs merged since 07:45; demo data, phone and desktop, every tab and settings: "How we rate" text lags behind the traits, the Shopping tab keeps growing (`consolidate-shopping` raised to 2.5), diary double empty state still open as `diary-empty-hints`); README checked: "Per person" gained nickel and FODMAP groups, receipts named under the shopping list, images not regenerated (no visual change in the walked pages); issue #298 as urgent top row; ideas for later from #254–#304 (skipped: "stored" seasonal months as shelf life, they mean storage produce, not keeping time; German seasonal calendar, one Swiss household; scan-again product mark, other-market product switch, card logo, lunch box, menu cooking mode, too little benefit now); follow-up stages of wishes 11a, 15c, 17b, 18b, 20b, 23b, 27c, 31c added; 37 wish rows and one Ready row to Done. Architecture check not due (last 2026-12-07, due from 2026-12-10), duplication sweep not due; source 3 (comparison) next | 19 |
| 2026-12-08 | Feature map gaps, 07:45 UTC (map complete except households and native, both in wishes; rows added for nightshades, salicylates, grouped picker and scanner; one gap: repeat a week); coherence check again after about 20 feature PRs since 06:05 (demo data, phone and desktop, list, recipe page, settings, eating out, shopping, week, diary: recipe page action stack, kitchen card print button wraps); README checked: "Features" gained adapted recipe, Nutri-Score, salicylates, nightshades, legumes, small amounts and our product, images fresh from #253; issue #256 as urgent top row; ideas for later from #198–#253 (skipped: BLS converter, done by #249; Nutri-Score drinks and fats, too little benefit; shared prices across households, after 17e; `presentation-library`, part of 18c); wishes 9a, 10d, 12c, 12e, 13b, 14b, 15b, 17a, 18a to Done. Source 2 (UX walkthrough) next | 9 |
| 2026-12-08 | Principles and quality, 07:15 UTC (code check: images all have alt text, no colours outside `tokens.css`, error and not-found pages exist; axe gate misses six pages; glossary words "Profil" and "Besuch" still in UI texts); ideas for later from #192–#236 (skipped: help entries for 15b and 16b, part of their definition of done; kitchen card for a single guest, guests carry no settings; #229's ideas already in 11c and 48b); wishes 13a and 16a to Done. Architecture check and duplication sweep not due; source 1 (feature map gaps) next | 12 |
| 2026-12-08 | Coherence check, 2026-12-08 06:05 UTC (first one; demo data, phone and desktop, every tab and settings: shopping tab grows without one plan, account block splits people and groups, double empty state in the diary; person page already covered by ADR 0029); ideas for later from #186–#213 (skipped: Open Food Facts lookup, covered by 13b/13e; extension reload hint, too small); 7·, 11d, 12a, `household-gate-required` to Done, 11e dropped (#206); cleanup 06:45 UTC: wishes 7b, 10a–10c, 12b, 14a, 15a and four Ready rows to Done, 11c reworded to its receipt stage (hand-set part #229). Source 4 (principles and quality) stays next | 4 |
| 2026-12-08 | Comparison with planner and list apps (web search: Paprika, AnyList, Plan to Eat, Mealime, Samsung Food; most of their features exist or sit in wishes 13a–47b of #196; new: move a dish, notes and calendar in the plan, skip what you have); ideas for later from #175–#191 (skipped: extension "check again" from #188, too vague; mannitol from #191 belongs to `fodmap-groups`); 9 Ready rows and wish 7a to Done; architecture check and duplication sweep not due | 12 |
| 2026-12-08 | UX walkthrough (demo data, phone and desktop, interaction check all calm; market favourite flow skipped without network; roadmap shows English titles in German UI); ideas for later from #151–#174 (offline department picks skipped, reserved by #175; one ID function done in #166); all 13 Ready rows to Done | 14 |
| 2026-12-08 | Feature map gaps (map almost complete; two histamine gaps in planning and shopping: leftovers and fresh fish); ideas for later from #121–#150 (skipped: print a week range and the sheet check on desktop, too little benefit for the CI time; partial substitute amounts need per-person portions first; diary hints already count meals without complaints); 25 merged entries to Done, `more-portals` reworded (extension traffic light, reserved by #151), feature map status fixed | 12 |

## Manual only (protected paths, the automation must not)

- `sqlite-out-of-home`: remove the SqliteException from `Home.razor`, delete the exception in
  `LayerRulesTests.KnownSqliteLeaks` (architecture tests are protected).
- `roadmap-titles-in-idea-run`: `idea-finder.md` section 4 should say that the idea agent adds
  de and es titles to `Locales/roadmap/*.json` for new entries and drops lines of entries
  moved to Done (idea from #214; the playbook is protected).
- `drop-import-legacy-cap`: drop the `import_recipes.py` entry from `legacy_cap` in
  `scripts/guardrails.sh` now that the module is split (#137; guardrails are protected).
- `article-review-age`: `idea-finder.md` should have the idea agent list knowledge articles whose
  `reviewed` month is older than a year (ideas from #274 and #287; the playbook is protected).

## Needs Marvin

- 2026-12-09 · **Recipe portals for the accuracy audit**: `accuracy-audit` needs about 100 real recipes, but the cloud sessions' network policy blocks the recipe portals (CONNECT 403 for chefkoch.de, fooby.ch, bettybossi.ch). Either allow these hosts in the cloud environment's network settings (no cost, read-only, rate-limited by the ingest) or run the audit through the browser extension by hand; until then the row depends on Marvin.
- 2026-12-08 · **Ask the chains for product data**: once the app is public, ask Migros and Coop for access to their product data (the only way per `docs/product/shop-sites-research.md`); the request goes out under Marvin's name (idea from #206).
- 2026-12-08 · **Apple developer account**: needed only when the native app should run on Marvin's iPhone through TestFlight (wish 18g; 99 USD per year; Google Play 25 USD once for the store). Marvin decided 2026-12-08: later; 18a–18f run without it.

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
- Open drafts on the import page (#181), today card (#177), cook once eat twice (#180), cooking day on perishable lines (#182)
- Forget a remembered aisle (#183), compare market prices (#184), honest trip total (#185), price E2E retried (#186)
- Late recipe data in the extension (#188), hidden fructose (wish 7a, #191)
- Intolerance settings that scale, plan and ADR 0029 (wish 7·, #203), shop sites research (wish 11d, #206; wish 11e dropped, see rejected.md), diary tab (wish 12a, #207)
- Roadmap lists every live feature (#195), manual "Re-rate" dropped (#211), household gate required (#213)
- Small amounts are fine (wish 7b, #192), single tree nuts (wish 10a, #200), nightshades (wish 10b, #201), legumes (wish 10c, #202)
- Nutrition design (wish 12b, #208), eating out design (wish 14a, #218), adapted recipes design (wish 15a, #219), our product set by hand (wish 11c stage 1, #229)
- Extension on any site (#209), extension list badges (#212), E2E without favourites (#215), roadmap titles localized (#214)
- Product scanner design (wish 13a, #217), personal thresholds design (wish 16a, #236), drugstores and organic chains plus the multi-market plan (#216), README and help for the whole app (#222), tool identity guard (#230)
- Salicylates (wish 9a, #198), grouped allergy picker (wish 10d, #221), nutrition values at import (wish 12c, #227), Nutri-Score and plate (wish 12e, #234), products at import (wish 13b, #235), kitchen card (wish 14b, #231), adapted recipe (wish 15b, #238), households design (wish 17a, #239), native app decision (wish 18a, #242), BLS table at deploy (#249), data repo ref (#247), README photos (#253)
- Kitchen card salicylates fix (#257), nickel (wish 9b, #199), FODMAP groups, phases and per serving (wishes 8a–8c, #194, #210, #225)
- Receipt text (wish 11a stage 1, #204), receipt lines to items (wish 11b, #220), our product from receipts (wish 11c, #255)
- Nutrition per serving, in the diary, CSV export and Apple Health (wishes 12d, 12f–12h, #233, #237, #248, #251)
- Scanner camera, small amounts and scan to tick off (wishes 13c–13e, #240, #252, #254), share the kitchen card (wish 14b·, #271)
- Written variants stage 1 and adapted version everywhere (wishes 15c, 15d, #260, #261), threshold suggestion and per ingredient (wishes 16b, 16c, #262, #267)
- Stores per household part 1 (wish 17b, #263), native read API (wish 18b part 1, #264), agent key and demo household (ADR 0038, #265, #280), live check after every merge (#293)
- Seasonal design, calendar and planning (wishes 19a–19c, #266, #269, #283), pantry design and "At home" (wishes 20a, 20b part 1, #268, #282), voice design and commands (wishes 22a, 22b, #273, #281)
- Knowledge design and first articles (wishes 23a, 23b, #274, #287), design rows 24a–29a, 31a and 33a (#275–#279, #289, #291, #296)
- Quiet ticks and print on iPhone in the shopping list (#300), deploy waits 20 minutes for quiet (#304)
- Menu photo (wish 14c, #241), scan into the pantry and cook with what I have (wishes 20c, 20d, #286, #297), guests, reminders, monthly review, technique and rating designs (wishes 21a, 30a, 32a, 34a, 35a, #272, #290, #295, #307, #312), travel packs (wish 25b, #292), kids portions (wish 26b stage 1, #302), cost per week (wish 27b stage 1, #285), your month (wish 32b, #309), pine nuts (#301), move a planned dish (#311)
- Receipt photo or PDF, questions per dish, recipes and backup per household, isolation checks, app writes (wishes 11a stage 2, 14d, 17b parts 2–3, 17d, 18b part 2, #315, #294, #314, #317, #330, #320), used up after cooking and opened since when (wishes 20b, 20d part 2, #324, #331), guests invite and menu (wishes 21b, 21c, #284, #299), more why articles (wish 23b·, #332), meal prep and freezer (wishes 24b, 24c, #288, #306), child portions in the plan and likes it mild (wish 26b stages 2–3, #333, #335), week within budget and cost per serving (wishes 27b stage 2, 27c, #336, #318), I still have and recipe from leftovers (wishes 28b, 28c, #303, #313), report with consent (wish 29b, #305), vote on tonight's dish (wish 31b, #308), how-to at the step and stars (wishes 34b, 35b, #326, #319), substitutes design, sheet and learning (wishes 36a–36c, #321, #339, #341), design rows 37a, 38a, 39a, 41a (#342, #343, #344, #348), meal-kit help (wish 40c, #347), unit words on the shopping list (#329)
- "How we rate" names every trait (#352), invite another household and sign-up limits (wishes 17c, 17f stage 1, #325, #338), occasions, surprise me, plate photo, course paths, guests vote and step pictures (wishes 33b, 37b, 38b, 39b, 31c, 41b stage 1, #351, #349, #353, #350, #354, #358), design rows 40a, 42a, 43a, 44a, 45a, 46a, 48a (#345, #357, #355, #356, #367, #360, #365)
