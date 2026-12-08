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

As of 2026-12-08. Wishes 0a to 6b and 7a are done (see "Done"). Wishes 7a to 10d come from Marvin
asking for more intolerances (2026-12-08); shared scope, sources, accuracy and medical limits
for all of them are in [more-intolerances.md](../plans/more-intolerances.md) (read it before planning one).
Wishes 11a to 11e (prices and products from receipts and the chains' websites) are from 2026-12-08 too.
Fit, not bolt-on (Marvin, 2026-12-08): prices, products and receipts touch the list, the trip, markets and import. 11a therefore starts with a short plan (`docs/plans/receipts-prices.md`) and an ADR: where receipts, paid prices and products live in the information architecture and navigation (no new tab or button glued onto `/einkauf` without checking the whole shopping flow), how the receipt draft reuses the import drafts instead of a second draft system, and how `PaidPrice` grows (date, source, product) instead of a parallel store. Later stages follow that plan; when one no longer fits, update plan and ADR first.
Wishes 12a to 12h come from Marvin asking for nutrition values, a score and tracking
(2026-12-08); sources, scores and limits are in [nutrition.md](../plans/nutrition.md), 12a moves the diary,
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
| 7· | `intolerance-settings-fit` | **Intolerance settings that scale** (fit stage, docs and design only): plan plus ADR for how a person's intolerance settings grow from a dozen chips to about 40 traits with per-trait options, before any of them is built: one picker for allergens, sugars, FODMAP groups and plant families (groups, search, common choices on top) instead of new sections; per-trait options such as "small amounts are fine" and test results from FODMAP reintroduction live inside the trait, not as a separate switch list; "low FODMAP" is a preset that ticks six traits, not a new concept; FODMAP phases reuse the diary phases (ADR 0025) instead of a second kind of phase; how the recipe's "why?" panel stays short with more traits. Phone mock-ups light and dark of the person page and the picker | |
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
| 13a | `scanner-design` | **Product scanner: design**: no code; ADR "products as one-line-per-ingredient recipes" (Open Food Facts lookup as an ingest job, `products` table with `flags_json`, label order to amount class, never Green on missing data), scanning in the PWA (native `BarcodeDetector` or a WebAssembly reader), where "Scan" sits (trip, list, app-icon shortcut, no new tab), mockups light and dark ([big-directions.md](../plans/big-directions.md#13-product-scanner-in-the-shop)) |  |
| 13b | `scanner-ingest` | **Products at import**: Python job fetches a barcode from Open Food Facts (own User-Agent, rate-limited, ODbL attribution), parses the ingredient list, flags it with the knowledge base and stores it; contract change (`change-schema` skill) | `scanner-design` |
| 13c | `scanner-camera` | **Scan in the shop**: camera sheet with continuous scanning and torch, result card per person of "Today for" with the "why", data date and "check the label"; unknown barcode starts the job with a calm progress state | `scanner-ingest` |
| 13d | `scanner-small-amounts` | **Products with small amounts**: label order and amount class make Yellow possible where a person has "small amounts are fine" | `scanner-camera`, `trait-dose` |
| 13e | `scanner-my-product` | **Scan to tick off**: a scanned product ticks its shopping-list line and can be kept as the household's product for that ingredient (store shared with 11c) | `scanner-camera` |
| 14a | `eating-out-design` | **Eating out: design**: no code; ADR for the allergy card (fixed reviewed sentence templates per language as data, filled at runtime) and the menu photo (vision call at ingest, reviewed draft, dishes never better than "ask"), where it lives, mockups ([big-directions.md](../plans/big-directions.md#14-eating-out)) |  |
| 14b | `allergy-card` | **Allergy card**: per person or "Today for", full-screen card with what to avoid and questions for the staff in de, en, es, fr, it, pt; share as image; no AI | `eating-out-design` |
| 14c | `menu-photo` | **Menu photo**: one vision call per menu into a draft (dishes, described ingredients, language), the household checks it, each dish rated from its likely ingredients plus a curated table of hidden ingredients per dish type ("probably fine, ask about X" / "probably not") | `allergy-card` |
| 14d | `menu-questions` | **Questions per dish**: from a dish's open points, the card adds the exact questions in the menu's language | `menu-photo` |
| 15a | `rewrite-design` | **Adapted recipes: design**: no code; ADR for recipe variants (keyed by recipe and trait set, rated by the same pipeline, reviewed once), the "Original · Adapted" switch that cooking mode, print, share and list follow, mockups ([big-directions.md](../plans/big-directions.md#15-rewrite-whole-recipes)) |  |
| 15b | `rewrite-deterministic` | **Adapted amounts and step names**: substitute ratios scale amounts, steps name the substitute where they name the original (safe string matches only); no LLM | `rewrite-design` |
| 15c | `rewrite-llm` | **Adapted steps and cooking times**: one LLM call at ingest per recipe and party rewrites steps where a substitute cooks differently, stored as a variant, every change listed, reviewed once before it shows | `rewrite-deterministic` |
| 15d | `rewrite-everywhere` | **Adapted version everywhere**: cooking mode, print, share text and shopping list follow the chosen version | `rewrite-deterministic` |
| 16a | `thresholds-design` | **Personal thresholds: design**: no code; counting rule (N tolerated small-amount meals, none not tolerated, time window), suggestion in the diary hints, per-ingredient "small amounts are fine", texts without diagnosis ([big-directions.md](../plans/big-directions.md#16-learn-personal-thresholds)) |  |
| 16b | `thresholds-suggest` | **Suggest a threshold**: diary hint "You tolerated small amounts of X n times. Count small amounts as fine?", yes writes the setting, undo anytime; nothing changes without the person | `thresholds-design`, `trait-dose` |
| 16c | `thresholds-ingredient` | **Small amounts per ingredient**: widen the "small amounts are fine" switch from traits to single ingredients (parmesan, not all aged cheese) | `thresholds-suggest` |
| 17a | `households-design` | **Several households: design**: no code; ADR household as tenant (`households/<id>/` from ADR 0027, shared recipe DB, account in one household, invite by link plus passkey, isolation architecture test), migration of today's folder, closes the household-store risk of the architecture review ([big-directions.md](../plans/big-directions.md#17-several-households-and-sharing)) |  |
| 17b | `households-folders` | **Stores per household**: stores resolved per request's household instead of singletons, today's data becomes household one, backup and export per household | `households-design` |
| 17c | `households-invite` | **Invite another household**: admin creates a new household with an invite link; the invitee registers a passkey into it | `households-folders` |
| 17d | `households-isolation` | **Household isolation checks**: architecture and E2E tests that no page or API reads another household's data | `households-folders` |
| 17e | `households-share-recipes` | **Share vetted recipes**: send a recipe with own notes, photos and "tolerated" marks to another household's account; the receiver gets a copy; no public link | `households-invite` |
| 17f | `public-readiness` | **Ready for the public**: mandatory disclaimer, privacy text for third parties, sign-up limits and abuse handling, delete a household, cost check on the one Fly machine (never more machines without Marvin) | `households-isolation` |
| 18a | `native-design` | **Native app: decision basis**: no code; ADR for one .NET MAUI codebase for iPhone, iPad, Mac (Catalyst) and Android with native screens and the shared C# domain on the device, Blazor Hybrid only where it saves real work, no Electron; small native parts MAUI cannot do (SwiftUI Watch companion, WidgetKit widgets, Live Activities, Android widgets); alternatives (Capacitor, Flutter, Compose Multiplatform, React Native, Avalonia); CI on free macOS runners; passkeys native; release path next to Fly ([big-directions.md](../plans/big-directions.md#18-native-app)) |  |
| 18b | `native-api` | **API for the app**: the data the app needs behind authenticated endpoints, passkey sign-in for native clients | `native-design` |
| 18c | `native-app-core` | **App on every device**: MAUI app for iOS, iPadOS, Android and macOS with sign-in, recipe list and page, shopping trip and cooking mode, native screens; CI builds and tests in simulator and emulator, Android APK and Mac build as artifacts; no paid account needed | `native-api` |
| 18d | `native-scanner` | **Scanner in the app**: native camera barcode scanning with torch for the product scanner | `native-app-core`, `scanner-ingest` |
| 18e | `native-widgets-health` | **Widgets and health apps**: iOS widgets and Live Activity for cooking timers (Swift extensions), Android widget, diary nutrition written to Apple Health and Health Connect (replaces the shortcut of 12h) | `native-app-core` |
| 18f | `native-watch` | **Cooking mode on the Watch**: small SwiftUI companion with steps and timers, fed by the phone app | `native-app-core` |
| 18g | `native-distribution` | **On your phone**: TestFlight and Play internal testing for the household; needs Marvin's Apple developer account (99 USD per year) and Google Play (25 USD once) | `native-app-core`, Marvin |
| 19a | `seasonal-design` | **Seasonal and regional: design**: no code; seasonal calendar per ingredient and region (CH first) as knowledge base data with sources, month as runtime input, where the mark, sort and "Fill the week" preference sit, mockups ([big-directions.md](../plans/big-directions.md#19-seasonal-and-regional)) |  |
| 19b | `seasonal-data` | **Seasonal calendar**: knowledge base file per ingredient and region with sources; "in season" mark on ingredient lines and recipe cards | `seasonal-design` |
| 19c | `seasonal-planning` | **Seasonal in planning**: sort and filter "in season" in the list, "Fill the week" prefers seasonal recipes, never above the traffic light | `seasonal-data` |
| 20a | `pantry-design` | **Pantry: design**: no code; ADR pantry as an extension of the shopping list's model in the household folder (trip ticks and scans move items in, cooking takes amounts out), "At home" inside the Shopping tab after walking the whole shopping flow, storage-rule data shared with meal prep, mockups ([big-directions.md](../plans/big-directions.md#20-pantry)) |  |
| 20b | `pantry-store` | **At home**: pantry list per household, filled from ticked trip lines and by hand, amounts out after cooking | `pantry-design` |
| 20c | `pantry-scan` | **Scan into the pantry**: a scanned product goes into the pantry | `pantry-store`, `scanner-camera` |
| 20d | `pantry-recipes` | **Cook with what I have**: list filter ranking recipes by pantry coverage for the party; "opened" date with a quiet hint from source-backed storage rules (fish cans, cheese, sauces) | `pantry-store` |
| 21a | `guests-design` | **Cooking for guests: design**: no code; ADR for a signed, expiring invite link with a guest form (intolerances, dislikes, no recipe text, no account), guest person for that date in the host household, deletion after the dinner, privacy text, menu suggestion for the whole party, mockups ([big-directions.md](../plans/big-directions.md#21-cooking-for-guests)) |  |
| 21b | `guests-invite` | **Guests fill in themselves**: invite link and guest form; answers become a guest person for the dinner, deleted afterwards unless kept | `guests-design` |
| 21c | `guests-menu` | **Menu for everyone**: starter, main and dessert Green or Yellow for the whole party, onto the week plan and the shopping list | `guests-invite` |
| 22a | `voice-design` | **Voice in the cooking mode: design**: no code; on-device recognition only (off where the browser sends audio to a cloud), fixed command set per language, read-aloud, one switch in the toolbar ([big-directions.md](../plans/big-directions.md#22-voice-in-the-cooking-mode)) |  |
| 22b | `voice-commands` | **Next, back, repeat, timer by voice**: commands and read-aloud in the cooking mode, off by default | `voice-design` |
| 23a | `knowledge-design` | **Knowledge: design**: no code; article format (short, sources, date, translated like the news files), link from each `FlaggedIngredient` reason to its trait or rule article, list in help, review rules ([big-directions.md](../plans/big-directions.md#23-knowledge)) |  |
| 23b | `knowledge-articles` | **Why, explained**: first articles (histamine and aged foods, leftovers, DAO, small amounts, lactose), linked from the verdict's "why" and the help | `knowledge-design` |
| 24a | `meal-prep-design` | **Meal prep: design**: no code; batch cooking for several days with "from the freezer" plan entries and one shopping amount, source-backed storage rules shared with the pantry, absorbs `leftovers-cook-once` (#180 closed), mockups ([big-directions.md](../plans/big-directions.md#24-meal-prep)) |  |
| 24b | `meal-prep-plan` | **Cook once, eat several times**: choose recipe and portions, plan gets freezer entries, list counts the amounts once, storage hints for histamine-sensitive parties | `meal-prep-design` |
| 24c | `meal-prep-freezer` | **What is in the freezer**: frozen portions as pantry items with a frozen date | `meal-prep-plan`, `pantry-store` |
| 25a | `travel-design` | **Travel mode: design**: no code; destination packs (allergy card languages from 14, typical dishes with hidden ingredients per cuisine, shop shelf words), offline caching (ADR 0017), curated sourced data, mockups ([big-directions.md](../plans/big-directions.md#25-travel-mode)) |  |
| 25b | `travel-packs` | **Travel packs**: pick a destination, its card, dish table and shop words are cached for offline use | `travel-design`, `allergy-card` |
| 26a | `kids-design` | **Kids profiles: design**: no code; age group on a person, portion factor from a published reference, "mild" as a taste, "kids can help" step tag at ingest, mockups ([big-directions.md](../plans/big-directions.md#26-kids-profiles)) |  |
| 26b | `kids-profiles` | **Kids in the household**: age group per person scales portions, "mild" marks hot spices, steps kids can help with are marked | `kids-design` |
| 27a | `budget-design` | **Budget planning: design**: no code; cost per recipe and serving from paid prices ("unknown", never guessed), weekly budget in the plan, cheaper preference in "Fill the week", mockups ([big-directions.md](../plans/big-directions.md#27-budget-planning)) |  |
| 27b | `budget-week` | **Week within budget**: estimated cost per recipe, optional weekly budget, "Fill the week" can prefer cheaper recipes | `budget-design` |
| 28a | `leftover-recipes-design` | **Recipe from leftovers: design**: no code; search by given or pantry ingredients first, LLM-built recipe only as a reviewed own-recipe draft at ingest, mockups ([big-directions.md](../plans/big-directions.md#28-recipe-from-leftovers)) |  |
| 28b | `leftover-recipes-find` | **I still have X, Y, Z**: enter ingredients (or take opened pantry items), stored recipes ranked by coverage for the party | `leftover-recipes-design` |
| 28c | `leftover-recipes-build` | **Build a recipe from leftovers**: when nothing fits, an ingest job drafts a recipe from those ingredients and the party's restrictions, rated normally, marked "generated", saved after review | `leftover-recipes-find` |
| 29a | `care-share-design` | **Sharing with a doctor: design**: no code; ADR on consent (only the person, period, content, expiry, revoke, view log) and whether a read-only link is worth an extra unauthenticated page or the PDF stays; if dropped, rejected.md ([big-directions.md](../plans/big-directions.md#29-sharing-with-a-doctor-or-dietitian)) |  |
| 29b | `care-share` | **Share the report with consent**: per ADR, a revocable expiring access to the diary report, every view visible to the person | `care-share-design` |
| 30a | `reminders-design` | **Reminders: design**: no code; opt-in per person and kind, one bundled reminder a day, quiet hours, web push for the installed app, reminder sources (perishable lines, opened pantry items, freezer dates) ([big-directions.md](../plans/big-directions.md#30-reminders-without-spam)) |  |
| 30b | `reminders-push` | **Reminders that save food**: daily bundled push from stored data; needs a VAPID key pair as a Fly secret, ask Marvin before creating it | `reminders-design`, Marvin |
| 31a | `vote-design` | **Vote on tonight's dish: design**: no code; two or three Green/Yellow suggestions for the party, votes per account (and guests via invite), winner into the plan, place in "Today for", mockups ([big-directions.md](../plans/big-directions.md#31-vote-on-tonights-dish)) |  |
| 31b | `vote-dish` | **Vote together**: start a vote, everyone picks on their phone, the winner goes into the week plan | `vote-design` |
| 32a | `month-review-design` | **Monthly review: design**: no code; plain counts (cooked, tolerated, new favourites) per person and month, card in the diary, share as image, no inference ([big-directions.md](../plans/big-directions.md#32-monthly-review)) |  |
| 32b | `month-review` | **Your month**: month card in the diary with counts per person | `month-review-design` |
| 33a | `occasions-design` | **Occasions and holiday menus: design**: no code; a menu as plan entries for one date and party, prep timeline backwards from serving time from stored step times, what may be prepared ahead under histamine rules, mockups ([big-directions.md](../plans/big-directions.md#33-occasions-and-holiday-menus)) |  |
| 33b | `occasions-menu` | **Menu with timeline**: pick an occasion, date and party; menu suggestion and a prep timeline | `occasions-design`, `guests-menu` |
| 34a | `techniques-design` | **Technique how-tos: design**: no code; technique tags on steps at ingest (keywords, LLM only for borderline), how-to content files like knowledge articles, where they open in the cooking mode ([big-directions.md](../plans/big-directions.md#34-technique-how-tos-in-the-cooking-mode)) |  |
| 34b | `techniques` | **How-to at the step**: tagged steps open a short how-to in the cooking mode | `techniques-design`, `knowledge-design` |
| 35a | `rating-design` | **Rating per person: design**: no code; stars and "cook again?" per person and recipe in recipe extras, taste never touches the traffic light (ADR 0006), asked together with "Tolerated it?", mockups ([big-directions.md](../plans/big-directions.md#35-rating-per-person)) |  |
| 35b | `rating` | **Stars and cook again**: rating per person after cooking and on the recipe page, sort "liked by everyone" | `rating-design` |
| 36a | `substitutes-design` | **Substitutes look-up and learning: design**: no code; one substitute sheet (ratio, works for / not for, product hint) from "Check an ingredient" (#53) and recipe pages, "Did the substitute work?" after cooking, household ranking ([big-directions.md](../plans/big-directions.md#36-substitutes-look-up-and-learn)) |  |
| 36b | `substitute-sheet` | **All about a substitute**: sheet with ratio, where it works and the product hint, from the ingredient check and every substitute | `substitutes-design` |
| 36c | `substitute-learning` | **Substitutes that worked for us**: optional one-tap question after cooking, liked substitutes first for the household | `substitutes-design` |
| 37a | `surprise-design` | **Surprise me: design**: no code; mode of "Fill the week" from favourites everyone rated well and tolerates, stable order, variety rules ([big-directions.md](../plans/big-directions.md#37-surprise-me)) |  |
| 37b | `surprise-week` | **Surprise me**: fill the week from shared favourites | `surprise-design`, `rating` |
| 38a | `plate-photo-design` | **Plate photo into the diary: design**: no code; today's planned or cooked dish suggested first, photo matched only against own recipes (vision call at ingest, candidates to pick), photo deleted after, no nutrition from photos ([big-directions.md](../plans/big-directions.md#38-plate-photo-into-the-diary)) |  |
| 38b | `plate-photo` | **Log by photo**: photo of the plate, pick the matching recipe, logged in the diary | `plate-photo-design` |
| 39a | `course-paths-design` | **Cooking course paths: design**: no code; path = ordered recipes plus knowledge articles, progress per person, curated own content only, place in help ([big-directions.md](../plans/big-directions.md#39-cooking-course-paths)) |  |
| 39b | `course-paths` | **Low-histamine basics**: first path with progress | `course-paths-design`, `knowledge-articles` |
| 40a | `cookbook-design` | **Cookbook pages: design**: no code; multi-page photo import exists (ADR 0011), gap is a book source (title, author, page) instead of a URL, kept private to the household ([big-directions.md](../plans/big-directions.md#40-cookbook-pages)) |  |
| 40b | `cookbook-source` | **From a book**: draft and recipe page show the book, author and page as source | `cookbook-design` |
| 40c | `meal-kit-help` | **Meal-kit cards**: one line in the import help that recipe cards from meal-kit boxes work through the photo import (texts in all locales) |  |
| 41a | `step-media-design` | **Step photos and videos: design**: no code; step images and video links from schema.org `HowToStep` at ingest (same limits as recipe images), own step photos like recipe media, place under the step in the cooking mode, mockups ([big-directions.md](../plans/big-directions.md#41-step-photos-and-videos-in-the-cooking-mode)) |  |
| 41b | `step-media` | **Pictures per step**: stored step images and video links, own step photos, shown in the cooking mode | `step-media-design` |
| 42a | `shop-together-design` | **Shopping together: design**: no code; ADR live updates over Server-Sent Events on top of the offline sync (ADR 0017), split by department in the same market and by market across markets, "Shop together" in the trip, one machine stays, mockups ([big-directions.md](../plans/big-directions.md#42-shopping-together-live)) |  |
| 42b | `shop-together-same-market` | **Together in one market**: live ticks for everyone, aisles split between people, open items per person | `shop-together-design` |
| 42c | `shop-together-markets` | **Together in different markets**: lines split by market using each line's market from 48b (usual market from 11c, suggestion 48c), each person shops their part, live ticks | `shop-together-design`, `line-market` |
| 43a | `our-version-design` | **Our version: design**: no code; household variant next to the original on the variant model of 15a, how it stacks with the adapted version, re-rating ([big-directions.md](../plans/big-directions.md#43-our-version-of-a-recipe)) | `rewrite-design` |
| 43b | `our-version` | **Our version**: save changes as the household's version, original stays one tap away | `our-version-design` |
| 44a | `nutrient-gaps-design` | **Nutrient gaps: design**: no code; which gaps per removed group, reference intake source, hint wording without medical claim, recipe suggestions ([big-directions.md](../plans/big-directions.md#44-nutrient-gaps-during-elimination)) |  |
| 44b | `nutrient-gaps` | **Gap hints in elimination phases**: calm weekly hint with covering recipes that suit the person | `nutrient-gaps-design`, `nutrition-diary` |
| 45a | `a11y-plus-design` | **Accessibility for everyone: design**: no code; large text mode (200 %), read-aloud in the cooking mode, plain-language texts as a setting, gate extensions ([big-directions.md](../plans/big-directions.md#45-accessibility-for-everyone)) |  |
| 45b | `large-text` | **Large text**: setting for larger text, every page checked at 200 % | `a11y-plus-design` |
| 45c | `read-aloud` | **Read steps aloud**: speech synthesis in the cooking mode | `a11y-plus-design`, `voice-design` |
| 45d | `plain-language` | **Plain language**: simpler texts for verdict, "why" and disclaimer as a setting | `a11y-plus-design` |
| 46a | `restaurant-memory-design` | **Restaurant memory: design**: no code; restaurants per household with what each person ordered and tolerated, shown in "Eating out", private ([big-directions.md](../plans/big-directions.md#46-restaurant-memory)) |  |
| 46b | `restaurant-memory` | **Where it went well**: remember restaurants, orders and tolerance per person | `restaurant-memory-design`, `allergy-card` |
| 47a | `restock-design` | **Restock the basics: design**: no code; staples per household, low or used up in the pantry adds a quiet "restock" line, reminder only opt-in ([big-directions.md](../plans/big-directions.md#47-restock-the-basics)) |  |
| 47b | `restock` | **Never out of oat cream**: staples go onto the list when they run low | `restock-design`, `pantry-store` |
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
| `plan-move-dish` | **Move a planned dish**: "Move" on a week-plan entry picks another day or meal within the plan window; party, leftovers mark and shopping lines follow (common in planner apps; today only remove and re-add) | 3 | 0 | 1 | 0 | 3.0 |  |
| `today-card-cooked` | **Cooked it from the card**: a "Cooked" tap on today's dish in the today card logs it in the food diary for the party, same entry as after the cooking mode (idea from #177) | 2 | 1 | 1 | 0 | 3.0 |  |
| `thaw-in-fridge` | **Thaw in the fridge tonight**: the today card says "frozen fish for tomorrow: move it to the fridge tonight" for fish and minced meat planned tomorrow; thawing at room temperature lets histamine build up (idea from #177, trait from `fresh-fish-timing`) | 2 | 1 | 1 | 0 | 3.0 |  |
| `list-pick-ingredients` | **Skip what you have**: "Add to shopping list" opens a short sheet with the lines (substitutes already applied) to untick what is at home; salt, pepper, oil and water start unticked; first step before the pantry (wish 20) can preselect (common in list apps) | 3 | 1 | 2 | 0 | 2.0 |  |
| `plan-notes` | **Notes in the week plan**: a free-text entry per day and meal ("eating out", "at grandma's"); "Fill the week" skips those slots, the shopping list ignores them (common in planner apps) | 2 | 0 | 1 | 0 | 2.0 |  |
| `plan-calendar-export` | **Week plan into the calendar**: download the planned week as an `.ics` file (dish, meal time, party), no subscription link (common in planner apps) | 2 | 0 | 1 | 0 | 2.0 |  |
| `cook-once-portions` | **Cook for leftovers on the recipe page**: opened from a cooking day marked "cook once", the portions start at the planned total (idea from #180) | 2 | 0 | 1 | 0 | 2.0 |  |
| `import-autosave` | **Drafts saved while typing**: the import check page stores its fields on blur, so leaving mid-edit loses nothing (idea from #181) | 2 | 0 | 1 | 0 | 2.0 |  |
| `cook-day-in-share-print` | **Cooking day in shared list**: the "for Thursday: buy on the day or frozen" note also in the shared text and print view of the list (idea from #182) | 1 | 1 | 1 | 0 | 2.0 |  |
| `shopping-units-translated` | **Units in the UI language on the shopping list**: in English and Spanish the shopping list shows the German units of the parsed lines ("Garlic 1 Zehe", "Butter 0.5 EL") while the recipe page shows the translated line ("1 clove of garlic"); map the parsed units (EL, TL, Zehe, Prise, Bund, …) to locale keys at display time, amounts stay as stored (found while refreshing the README screenshots) | 2 | 1 | 2 | 0 | 1.5 | |
| `remembered-aisles-settings` | **Remembered aisles in the settings**: list all remembered items with "forget" per row (idea from #183) | 1 | 0 | 1 | 0 | 1.0 |  |
| `cheapest-last-time` | **Cheapest last time**: mark the lowest of the shown market prices subtly when the difference is notable (idea from #184) | 1 | 0 | 1 | 0 | 1.0 |  |
| `fallback-price-market` | **Market on fallback prices**: in "Note prices", a small market name next to a placeholder price from another market (idea from #185) | 1 | 0 | 1 | 0 | 1.0 |  |
| `extension-any-site` | **Traffic light on any site**: optional host permission per site from the extension's options page, so people add their own portals (check ToS stays with the person; idea from #151) | 2 | 1 | 2 | 1 | 1.0 | |
| `extension-list-badges` | **Badges on portal list pages**: batch lookup by `web-` ID for recipe cards whose links are known (idea from #151) | 2 | 1 | 3 | 1 | 0.8 | |
| `household-gate-required` | **Household lock only**: all stores now take the `HouseholdFolder` gate (ADR 0027 stage 3, #163–#174); make the gate parameter required and drop the `gate ?? new()` fallbacks in the remaining stores (profiles, groups, diary, accounts, markets, notes, walking orders, share, extras) | 1 | 0 | 1 | 1 | 0.5 | |
| `roadmap-titles-localized` | **Roadmap in the UI language**: `/entwicklung` shows the English backlog titles to German users; add optional per-slug title keys in `Locales/*.json` with the English title as fallback (UX walkthrough) | 1 | 0 | 2 | 0 | 0.5 | |
| `e2e-empty-favourites` | **E2E without favourites**: a second seeded household folder (or test-only reset) so specs cover the empty-favourites state without racing `walk-order.spec.ts` (idea from #158) | 1 | 0 | 2 | 0 | 0.5 | |

## Recent idea runs

| Date | Source | New entries |
|---|---|---|
| 2026-12-08 | Comparison with planner and list apps (web search: Paprika, AnyList, Plan to Eat, Mealime, Samsung Food; most of their features exist or sit in wishes 13a–47b of #196; new: move a dish, notes and calendar in the plan, skip what you have); ideas for later from #175–#191 (skipped: extension "check again" from #188, too vague; mannitol from #191 belongs to `fodmap-groups`); 9 Ready rows and wish 7a to Done; architecture check and duplication sweep not due | 12 |
| 2026-12-08 | UX walkthrough (demo data, phone and desktop, interaction check all calm; market favourite flow skipped without network; roadmap shows English titles in German UI); ideas for later from #151–#174 (offline department picks skipped, reserved by #175; one ID function done in #166); all 13 Ready rows to Done | 14 |
| 2026-12-08 | Feature map gaps (map almost complete; two histamine gaps in planning and shopping: leftovers and fresh fish); ideas for later from #121–#150 (skipped: print a week range and the sheet check on desktop, too little benefit for the CI time; partial substitute amounts need per-person portions first; diary hints already count meals without complaints); 25 merged entries to Done, `more-portals` reworded (extension traffic light, reserved by #151), feature map status fixed | 12 |
| 2026-12-07 | Duplication sweep (149 clones incl. tests, 2.3 %; 3 groups entered; dark tokens in `tokens.css` left alone on purpose, the two blocks must stay identical for auto and explicit dark; `app.css` repeats too small and scattered for one row); ideas for later from #93–#120 (`csp-enforce` held back: nothing reports CSP violations yet, so "ran clean" cannot be checked); 27 merged entries and wish 6b to Done | 8 |
| 2026-12-07 | Feature map gaps (own walking order per market still open); ideas for later from #34–#88; 33 merged entries and all wishes but 6b to Done, feature map status fixed | 15 |
| 2026-12-07 | Architecture check (manual review: SQLite concurrency, list performance, JSON stores, security headers) | 4 |
| 2026-12-07 | UX walkthrough (demo data, phone and desktop, all flows calm; group flow of the check skipped); ideas for later from #13, #18, #24, #25, #26; tastes, tolerated-it, offline mode to Done, manual threads #10, #19, #22, #24, #26 listed as in progress | 9 |
| 2026-12-07 | Feature map gaps (new public repo: wishes stage 3/4 to Done, `shopping-live` in progress #1; disclaimer only on the profile page, PDF export, a11y 🟡) | 3 |
| 2026-12-07 | Principles and quality (backup, PWA, a11y, error pages checked: a11y and error pages fine); ideas for later from #74, #75, #76; #74, #77 to Done | 7 |
| 2026-12-07 | Comparison with recipe, planner and histamine apps (web search); issue #70, review note #65; #52, #65, #69 to Done | 7 |

## Manual only (protected paths, the automation must not)

- `sqlite-out-of-home`: remove the SqliteException from `Home.razor`, delete the exception in
  `LayerRulesTests.KnownSqliteLeaks` (architecture tests are protected).
- `drop-import-legacy-cap`: drop the `import_recipes.py` entry from `legacy_cap` in
  `scripts/guardrails.sh` now that the module is split (#137; guardrails are protected).

## Needs Marvin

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
