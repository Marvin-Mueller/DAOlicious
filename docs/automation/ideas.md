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
the roadmap page in the app (`/roadmap`, ADR 0022) shows only that title. Entries
under "Needs the maintainer" read `- YYYY-MM-DD · **Title**: …` and go once they are settled.

## Maintainer wishes (first in the breadth track, in this order)

**Wishes first** (decided 2026-12-21): until the wishes below are done, about 70 % of the
feature runs go to them and 30 % to the core track, then 70 % core again (developer.md 4a).

As of 2026-12-08. Wishes 0a to 6b, 7a, 7·, 8a to 8c, 9a, 9b, 10d, 11a, 11b, 11c, 11d, 12a to 12h, 13a to 13e, 14a to 14d, 15a to 15d (15c stage 1), 16a to 16c, 17a, 17b, 17d, 18a, 18b, 19a to 19c, 20a to 20d, 21a to 21c, 22a, 22b, 23a, 23b, 24b, 24c, 25b, 26b (stages 1 to 3), 27b (stages 1 and 2 without the budget-aware fill), 27c, 28b, 28c, 29b, 30a, 30b, 31b, 32a, 32b, 34a, 34b, 35a, 35b, 36a to 36c, 37a, 38a, 39a, 40c, 41a, 17c, 17f (stage 1), 31c, 33b, 37b, 38b, 39b, 41b (stage 1), 18c (stage 1, shared runtime library), 42c, 43b (stages 2 and 3), 44b (stages 2 and 3), 47b (part 3), 48b (with offline moves), 48c, 48d, 48f, 49b, 49d, 49f (stage 1), 49l (stage 1), 51a, 53b (first actions) and the design rows 24a to 29a, 31a, 33a, 40a, 42a to 46a and 48a are done, 11e is dropped (see "Done"). Wishes 7a to 10d come from the maintainer
asking for more intolerances (2026-12-08); shared scope, sources, accuracy and medical limits
for all of them are in [more-intolerances.md](../knowledge-base/more-intolerances.md) (read it before planning one).
Wishes 11a to 11e (prices and products from receipts and the chains' websites) are from 2026-12-08 too.
Wishes 12a to 12h come from the maintainer asking for nutrition values, a score and tracking
(2026-12-08); sources, scores and limits are in [nutrition.md](../knowledge-base/nutrition.md), 12a moves the diary,
the home of tracking, into the main navigation, and 12b (design and architecture) comes before
any nutrition code.
Wishes 13a to 47b are direction-setting features the maintainer approved on 2026-12-08 (product
scanner, eating out, rewritten recipes, personal thresholds, several households, native app,
seasonal, pantry, cooking for guests, voice, knowledge, meal prep, travel, kids, budget,
leftover recipes, sharing with a doctor, reminders, voting, monthly review, occasions,
techniques, rating, substitutes, surprise me, plate photo, course paths, cookbook pages,
step media, shopping together, our version, nutrient gaps, accessibility, restaurant memory,
restocking); shared rules, architecture
and order are in [big-directions.md](../plans/big-directions.md). Every feature starts with
its `a` row (design and architecture, docs only); all `a` rows are independent and can run
in parallel.
Wishes 48a to 48f (one shopping trip across several markets, decided 2026-12-08) extend the
market trip (#74), prices per market (#159) and the own walking order per market (#102)
instead of adding a second shopping flow: one list, each line may carry a market, the trip
becomes a sequence of markets. The usual market and product per item are 11c's household
memory (one store, set by hand, learned later); 48 only reads it as the default. Shopping together in different markets (42c) reuses
48b's per-line market instead of its own split, and adds only who shops which part. No
guessed stock or shelf data: suggestions come only from the household's own prices, products
and receipts (#159, 11a to 11c) and from the kind of shop (drugstore, organic).
Wishes 49a to 49l (look and feel, decided 2026-12-10) come from a commercial recipe app whose
design he likes a lot, in particular its motion and its glass and transparency effects. It is
inspiration only: nothing of its brand, colours, assets or layouts is copied, and no pattern is taken one to one; each row aims for the coolest and most practical solution for our own use cases (principle 2); every row has to
fit our own design system (Fraunces and Hanken Grotesk, warm surfaces, one accent, the traffic
light as the only loud colour). 49a comes first: it revises the "Motion" and "Character" rules in
`docs/design/README.md` (today they forbid parallax and animated page changes; the maintainer now wants
purposeful page motion and glass), adds glass and motion tokens with fallbacks for
`prefers-reduced-motion`, `prefers-reduced-transparency` and browsers without `backdrop-filter`,
and proves on the installed iPhone PWA that page transitions with enhanced navigation do not
flicker. Glass never sits behind verdict text without a contrast check (AA in light and dark).
Wish 51a (small drawn ingredient icons, decided 2026-12-11) starts with its design row; the build rows follow from it.
Wish 52 (share a screenshot from Photos to DAOlicious on the iPhone, decided 2026-12-12) starts with its design row 52a; 52b follows it.
Wish 53 (the app feels instant everywhere, decided 2026-12-20: all three levers, instant taps, pages from the device with prefetch, and local data in the native app) is designed in [plans/instant.md](../plans/instant.md) and [ADR 0089](../adr/0089-instant-by-default.md); 53b, 53d, 53g and 53h have no dependency and can run in parallel, and its rows come first in this table.
Priority (decided 2026-12-10): wishes 49b to 49l come before all other open wishes in this
table.
The maintainer's three wishes of the evening of 2026-12-10 (declutter the UI, switch areas on and off,
a shopping list that learns the walk through the shop and works offline) run as manual threads
(see "In progress"); breadth rows that touch the same pages wait for them there.
The CI workflow for the native app exists (`.github/workflows/app.yml`), so 18c stages 2 to
5 can be picked like other rows; 18d to 18f follow 18c, 18g needs the maintainer's accounts.
Rows without a dependency can be built in parallel. Wish 7· comes first for the rows that
add per-person options (decided 2026-12-08: features are not bolted on, the app adapts).

| # | Slug | Wish | Depends on |
|---|---|---|---|
| 53b· | `instant-taps-rest` | **The last taps answer at once**: the rest of 53b (#736) on `js/instant.js`: the diary's "Ohne Beschwerden" (its toast comes from the redirect today) and the portions count ([plans/instant.md](../plans/instant.md#53b-instant-taps)) | |
| 53c | `instant-outbox` | **One outbox for offline taps**: every instant action waits on the device and is replayed in order with device ids; the shopping sync of ADR 0017 moves onto it | |
| 53d | `instant-stamp` | **Data stamp per household**: every store write raises it, every response and one live stream for all pages carry it, other people's changes refresh any open page in place | |
| 53e | `instant-pages` | **Stored pages open at once**: the service worker answers pages with the current stamp from its cache and revalidates in the background; more pages stored | `instant-stamp` |
| 53f | `instant-prefetch` | **Pages loaded ahead**: tab pages and visible recipes warmed when idle, fetch starts on press; capped, off with Save-Data | `instant-pages` |
| 53g | `instant-scripts` | **One script bundle**: page scripts bundled like the styles, heavy page-only scripts on demand; perf budget files down to at most 10 | |
| 53h | `instant-patch` | **Cheap page patches**: long pages (list, week, diary) patch in under 50 ms on a throttled phone (`content-visibility`, lighter rows) | |
| 53i | `instant-budget` | **Instant budget in CI**: tap under 100 ms and stored page under 150 ms with a slow network, in the perf budget and the scorecard | `instant-pages` |
| 18c-2b2 | `app-core-cache` | **Recipes on the device**: local SQLite cache and the outbox replaying ticks, plan and diary changes in order, in `DAOlicious.App.Core`; stamp and outbox format from 53c and 53d; stage 18c-2b2 of [plans/native-app.md](../plans/native-app.md), no paid account needed | `instant-outbox`, `instant-stamp` |
| 18c-3c | `app-native-frame` | **Native frame of the app**: `Shell` with the four tabs and a navigation stack each, one `BlazorWebView` per page, route table with Linux unit tests, native navigation (ADR 0088); stage 18c-3c of [plans/native-app.md](../plans/native-app.md), no paid account needed | |
| 18c-3d | `app-page-chrome` | **Native bars and menus**: chrome record in `DAOlicious.UI` (title, toolbar actions, menus), unchanged look on the web, native bars in the app; stage 18c-3d of [plans/native-app.md](../plans/native-app.md), no paid account needed | `app-native-frame` |
| 18c-3e | `app-sheets` | **Native sheets in the app**: sheet routes (why, substitutes, today for, filters) as native sheets; the web keeps `<dialog>`; stage 18c-3e of [plans/native-app.md](../plans/native-app.md), no paid account needed | `app-native-frame` |
| 18c-3f | `app-native-feel` | **Native feel of the app**: share sheet, haptics, native alerts, pull to refresh, keyboard toolbar, simulator screenshot set in `app.yml`; stage 18c-3f of [plans/native-app.md](../plans/native-app.md), no paid account needed | `app-native-frame` |
| 18c-4 | `app-trip-cooking` | **Shopping and cooking in the app**: recipe page, shopping trip (offline ticks) and cooking mode moved into `DAOlicious.UI` and shown in the app; stage 18c-4 of [plans/native-app.md](../plans/native-app.md), no paid account needed | `app-core-cache`, `app-page-chrome`, `app-sheets`, `app-native-feel` |
| 18c-5 | `app-sign-in` | **Passkey sign-in in the app**: AuthenticationServices and Credential Manager against `/api/app/v1/sign-in`, token in Keychain or Keystore; stage 18c-5 of [plans/native-app.md](../plans/native-app.md), no paid account needed | `app-native-frame` |
| 18d | `native-scanner` | **Scanner in the app**: native camera barcode scanning with torch for the product scanner | `app-trip-cooking`, `scanner-ingest` |
| 18e | `native-widgets-health` | **Widgets and health apps**: iOS widgets and Live Activity for cooking timers (Swift extensions), Android widget, diary nutrition written to Apple Health and Health Connect (replaces the shortcut of 12h) | `app-trip-cooking` |
| 18f | `native-watch` | **Cooking mode on the Watch**: small SwiftUI companion with steps and timers, fed by the phone app | `app-trip-cooking` |
| 18g | `native-distribution` | **On your phone**: TestFlight and Play internal testing for the household; needs the maintainer's Apple developer account (99 USD per year) and Google Play (25 USD once) | `app-trip-cooking`, `app-sign-in`, the maintainer |
| 18h | `native-store-map` | **Sketch map of the store** (big wish, 2026-12-10, only when the maintainer says go): in the native app, motion sensors (steps, heading) during a trip draw the path, straightened to a grid and anchored on entrance, checkout and the ticks; averaged over trips into a schematic map per store, drawn like a metro map with the open lines as stops. Builds on the learnt walking order (ADR 0079); positions stay on the device and in the household's files. See [plans/native-app.md](../plans/native-app.md#18h-native-store-map-big-wish) | `app-trip-cooking`, the maintainer |

## In progress (manual threads, do not duplicate)

Every backlog slug named here in backticks is not free (`auto-triage.py` skips it) until the
thread's last PR is merged; the idea agent then drops what the thread already did and takes
the slug out of this list for the rest.

- None with reserved slugs.

## Core track (about 70 % of the feature work, 30 % while "Wishes first" applies)

Decided 2026-12-08: the core of the app (precise detection per person, more intolerances,
better substitutes, how sure a verdict is, and the quality that protects it) gets about 70 %
of the feature runs, the breadth features already planned the rest; nothing planned is
dropped. Rows with U = 2 and quality guards live here (idea-finder.md section 3); developers
pick the due track as in developer.md 4a and label core PRs `auto:core`. Rows with an open
auto PR are reserved.
Order: rows with N ≥ 3 first by score, then the rest by score (idea-finder.md section 3).

| Slug | Idea | N | U | A | R | Score | Depends on |
|---|---|---|---|---|---|---|---|
| `smoked-fish-hist-swap` | **Fresh fish for smoked salmon and tuna**: `räucherlachs`, `rauchlachs`, `geräucherter lachs`, `räucherforelle`, `geräucherter fisch` and `thunfisch` (all "avoid" on the histamine list) get a swap to frozen salmon trout or pollock cooked straight from frozen ("tiefgekühlter Fisch", "Lachsforelle", "Seelachs" are well tolerated there, freshness-dependent), for cooked lines (pasta sauce, quiche, fish cakes); `notWhenDefining` keeps it off a smoked-salmon platter or a bagel, which have no fair swap | 3 | 2 | 1 | 1 | 3.5 |  |
| `homemade-swap-group` | **Homemade in the substitute sheet**: stage c2 of [plans/base-recipes-fit.md](../plans/base-recipes-fit.md), the part #739 left out: the "Selbst gemacht" group in the substitute sheet ("Bei uns immer selbst gemacht"), how many of the household's recipes use the ingredient, yield from the recipe text, rebuild after saving a linked recipe, own versions rated with the household's links, tour spot | 3 | 2 | 2 | 0 | 3.5 |  |
| `cured-meat-hist-swap` | **Cooked ham for bacon and raw ham**: `speck`, `räucherspeck`, `rohschinken`, `parmaschinken`, `serranoschinken`, `prosciutto` and `salami` ("avoid", cured or smoked) get a swap to `kochschinken` (well tolerated on the histamine list, freshness-dependent) or fresh chicken for cooked lines (Speckwürfel in a sauce, pizza topping); fixes only Histamine, the meat and pork traits stay; `notWhenDefining` for a ham platter or saltimbocca | 3 | 2 | 1 | 1 | 3.5 |  |
| `wine-vinegar-names-swap` | **Red and white wine vinegar get the spirit vinegar swap**: `rotweinessig`, `weissweinessig`, `aceto balsamico bianco` and `balsamicoessig weiss` are "avoid" on the histamine list but are no key in `substitutions.json` (the lookup is an exact folded key), so the most common salad vinegars have no swap while `weinessig` has; same Branntweinessig row as `weinessig` | 2 | 2 | 1 | 0 | 6.0 |  |
| `aged-cheese-hist-swap` | **Young Gouda for cheddar and aged Gouda**: `cheddar`, `alter gouda`, `gereifter gouda`, `fontina`, `halbhartkäse` and `raclettekäse` ("avoid") get the Junger Gouda and Butterkäse rows the hard cheeses have (both well tolerated on the histamine list) for baking and raw topping (gratin, burger, toast); `notWhenDefining` keeps raclette and fondue without a swap | 2 | 2 | 1 | 0 | 6.0 |  |
| `rocket-hist-swap` | **Lamb's lettuce for rocket**: `rucola`, `rauke` and `rucolasalat` ("avoid" on the histamine list) get `feldsalat` (well tolerated) as a raw-leaf swap for salads and pizza topping, quality "Noticeable" (less peppery) | 1 | 2 | 1 | 0 | 5.0 |  |
| `mutation-diary-rules` | **Tests that catch diary rule bugs**: the same treatment as #719 for `Diary.cs`, `ReintroductionResult.cs`, `DiaryDays.cs` and `TraitHeatRule.cs`, which now hold most of the surviving Stryker mutants in the domain (idea from #719) | 2 | 2 | 2 | 0 | 3.0 |  |
| `gold-raw-lines` | **Gold set through the parser**: feed the gold recipes as written lines through the Python parser too, so parsing errors count as accuracy loss (idea from #681) | 2 | 2 | 2 | 0 | 3.0 | `gold-set-accuracy` |
| `vitals-thresholds` | **Alarm on slow pages from the browser**: the ops check raises an alarm when the live LCP or INP p75 of an area stays above the Web Vitals "good" limit (2.5 s, 200 ms) with a minimum sample as in `ops-alert-min-sample`, and the scorecard gets a row with the live p75 values (idea from #704) | 2 | 2 | 1 | 1 | 3.0 |  |
| `slash-compounds` | **Suspended compounds**: "Gemüse-/Hühnerbrühe" and "Weiß-/Rotwein" expand to "gemüsebrühe oder hühnerbrühe" and "weisswein oder rotwein", rated like the "A oder B" lines of #556 (idea from #556) | 1 | 2 | 1 | 1 | 2.5 |  |
| `gf-bakery-swaps` | **Gluten-free croissant and Zopf**: swap rows for the Swiss bakery names of #551 (Gipfeli, Croissant, Zopf) to the gluten-free ones sold in Swiss shops, like `gf-biscuit-swap`, each carrying milk and egg as the products do (idea from #551) | 1 | 2 | 1 | 1 | 2.5 |  |
| `scan-wheat-buckwheat` | **Wheat and buckwheat on scanned labels**: the product scanner reads wheat and buckwheat from the ingredient list and "may contain" text of a product (labels name wheat explicitly; buckwheat only when the label names it, never assumed) (ideas from #554 and #555) | 1 | 2 | 1 | 1 | 2.5 |  |
| `maltitol-syrup-swap` | **Swap for maltitol syrup**: sugar syrup or glucose syrup for maltitol syrup with a sweetness ratio from a source, next to the polyol swaps of #565 (idea from #565) | 1 | 2 | 1 | 1 | 2.5 |  |
| `live-gaps-mixes` | **Pudding powder and cake glaze**: the live app's top gaps `vanillepuddingpulver`, `tortenguss` (histamine and unknown), `saucenbinder` (histamine), `holunderblütendolde` and `nacho` (unknown) get entries with a source each (maize starch mixes, elderflower, maize chips); generic "Fett" stays a gap on purpose (core source C4) | 1 | 2 | 1 | 1 | 2.5 |  |
| `vinegar-drink-names` | **Sherry vinegar is no sherry**: `sherryessig`, `champagneressig` and `proseccoessig` get entries like `weinessig` ("may contain sulphites" only); today the word part gives the vinegar the alcohol trait of the drink (idea from #607) | 1 | 2 | 1 | 1 | 2.5 |  |
| `tahini-hist-swap` | **Pumpkin seed butter for tahini**: the pumpkin seed butter swap also fixes histamine for tahini (sesame is "uncertain" on the histamine list), and ground pumpkin seeds as a baking swap for ground walnuts (idea from #615) | 1 | 2 | 1 | 1 | 2.5 |  |
| `citrus-hist-swap` | **Apple for mandarins**: mandarin and clementine ("avoid" on the histamine list) share the apple swap of #612 in fruit salads, and `kiwis` goes into the parser's singular table (idea from #612) | 1 | 2 | 1 | 1 | 2.5 |  |
| `swiss-biscuit-names` | **Plätzchen and Leckerli**: a generic `plaetzchen` entry (unknown today) and Basler Leckerli (honey, spices, almonds, hazelnuts, candied peel) as a checked Swiss entry (idea from #618) | 1 | 2 | 1 | 1 | 2.5 |  |
| `onion-powder-fructan` | **Fructans in a pinch of garlic powder**: a citable fructan value for garlic and onion powder, so their pinches use the same upper bound as #616 (idea from #616) | 1 | 2 | 1 | 1 | 2.5 |  |
| `cervelat-wiener-species` | **Poultry cervelat and Wiener**: "Poulet-Cervelat" and "Geflügelcervelas" keep only "may be" mammal meat (or get poultry entries), "cervelas" as a spelling, and a `wiener` sausage entry for "Geflügelwiener" and "Rindswiener" that does not hit "Wiener Schnitzel" (idea from #634) | 1 | 2 | 1 | 1 | 2.5 |  |
| `pickled-veg-swap` | **Swap for mixed pickles**: `eingelegtes gemüse` ("avoid" on the histamine list) gets quickly marinated fresh vegetables in spirit vinegar, like the pickle swap of #635, and "Zwiebeln, eingelegt" rates as pickled onions instead of fresh ones (ideas from #635 and #744) | 1 | 2 | 1 | 1 | 2.5 |  |
| `sesame-oil-swap` | **Pumpkin seed oil for sesame oil**: pumpkin seed oil (well tolerated) as a raw-topping swap for a sesame-oil drizzle, and toasted salted pumpkin seeds for `gomasio` (idea from #637) | 1 | 2 | 1 | 1 | 2.5 |  |
| `concentrate-dislike` | **Tomato concentrate in "Verträgt nicht"**: check whether `konzentrat` lines ("Tomatenkonzentrat") count as a pure paste for "Verträgt nicht", as `Tomatenmark` does since #638 (idea from #638) | 1 | 2 | 1 | 1 | 2.5 |  |
| `live-gaps-fat-soba-chili` | **Fat, soba and chili oil**: the live app's histamine gaps `fett` (2 lines, "Fett für die Form"), `sobanudeln` and `chiliöl` get histamine readings with a source (generic fat like butter and oil, buckwheat on the histamine list, chili oil from oil and chili); their trait entries already exist (live `knowledgeCoverage`, 2026-12-20) | 1 | 2 | 1 | 1 | 2.5 |  |
| `joined-line-fat-crumbs` | **"Fett und Paniermehl" split**: the joined line "Fett und Paniermehl" (for the tin) reaches the rating as one unknown name; split it like the joined lines of #501 so both foods are rated (live `knowledgeCoverage`, 2026-12-20) | 1 | 2 | 1 | 1 | 2.5 |  |
| `mit-line-head-swaps` | **"X mit Y" swaps the head food first**: on a line like "Blätterteig mit Butter" the swaps of the head food come before those of the "mit" part (idea from #728) | 1 | 2 | 1 | 1 | 2.5 |  |
| `latex-fruit` | **Latex-fruit allergy**: banana, avocado, kiwi and chestnut as a further heat-labile trait using the heat state of `pollen-cooked-ok` (idea from #400) | 2 | 2 | 2 | 1 | 2.0 |  |
| `legumes-split` | **Pea, lentil, chickpea and bean one by one**: today one `Legumes` trait marks every pulse, but co-sensitisation between legumes is frequent and often not clinically relevant (Frontiers in Allergy 2023, doi 10.3389/falgy.2023.1115022), and pea protein in meat substitutes makes pea allergy more common (BSACI on pea protein labelling); per-pulse picks under "Hülsenfrüchte" like the single tree nuts (ADR for the new trait bits, `TraitFamilies` keeps "all legumes" as the group) (core source C2, 2026-12-20) | 2 | 2 | 2 | 1 | 2.0 |  |
| `baked-milk-egg-fit` | **Baked milk and egg: plan**: many children (and some adults) with milk or egg allergy tolerate them well baked, following a ladder only under their allergist (iMAP milk ladder, BSACI); plan whether "Baked is fine" becomes a strictness of `Milk` and `Egg` on the heat state of ADR 0071, how the text keeps it doctor-led, and which lines count as baked (core source C2) | 2 | 2 | 1 | 2 | 2.0 |  |
| `ltp-allergy` | **LTP allergy (peach type)**: a trait for lipid transfer protein allergy, the stone-fruit allergy common in southern and also Central Europe: peach, apple and other Rosaceae fruit, nuts, peanut, tomato; unlike birch pollen foods the protein survives cooking, so "Cooked is fine" never applies, and the "why" says the peel carries most of it; only foods every source names; sources Pru p 3 as marker in Central Europe (Allergo J Int 2017, PMC5573991) and "Differential diagnosis of LTP-sensitised patients in Central Europe" (PMC4412421) (core source C2) | 2 | 2 | 2 | 1 | 2.0 |  |
| `rerate-products` | **Re-rate scanned products**: stored products (ADR 0032) are re-rated from their `lines_json` when the rules or the knowledge base change, as recipes are since ADR 0019; today a product keeps the answer of the day it was scanned (idea from #641) | 2 | 2 | 2 | 1 | 2.0 |  |
| `piece-weights` | **Pieces that are no 100 g**: counted pieces without a unit weigh 100 g each, so "12 Lasagneplatten" counts 1.2 kg and outweighs the sauce in the structural role; sheets, slices and leaves get their own piece weights with a source (idea from #720) | 2 | 2 | 2 | 1 | 2.0 |  |
| `egg-yolk-swap` | **Swap for egg yolk**: a starch-thickened plant cream for egg yolk in custards and sauces (crème pâtissière), with a source and a role exception like aquafaba (idea from #478) | 1 | 2 | 2 | 1 | 1.7 |  |
| `joined-line-swaps` | **Swap one food of a joined line**: per-food substitutes on a split line ("swap the tomatoes, keep the cucumbers") (idea from #501) | 1 | 2 | 2 | 1 | 1.7 |  |
| `heated-products-kb` | **Heated products in the knowledge base**: move `heated_products.json` from the ingest into the knowledge base, so a substitute that is heated when made (apple sauce, compote) counts as cooked on any line (idea from #578) | 1 | 2 | 2 | 1 | 1.7 |  |
| `raw-leaf-swaps-first` | **Raw swaps for raw lines**: use the ingest heat state to rank raw-leaf swaps (lamb's lettuce) first on lines that stay raw, not only for pollen traits (idea from #614) | 1 | 2 | 2 | 1 | 1.7 |  |
| `biskuit-egg-free` | **Egg-free sponge**: an aquafaba sponge swap for `biskuit` and `biskuitboden`, with a source and the structural role exception of aquafaba (idea from #639) | 1 | 2 | 2 | 1 | 1.7 |  |
| `steps-from-jsonld-list` | **Steps as the portal lists them**: split steps on the JSON-LD instruction list itself (one entry, one step) instead of re-splitting the joined text on ".", which also stops "1.5 dl" from breaking a step and keeps step positions for the role rules right (idea from #642) | 1 | 2 | 2 | 1 | 1.7 |  |
| `combined-swap-lookup` | **Swaps of two foods rated whole**: a substitute can name more than one food to look up (a drink plus an acid, as in the buttermilk swap), so the swap is rated as a whole and not by its first food only (idea from #643) | 1 | 2 | 2 | 1 | 1.7 |  |
| `purine-fit` | **Low-purine for gout: plan**: gout is common among adults in Germany and Switzerland, and the low-purine diet is something a household cooks around every day; plan whether purine becomes a dose trait computed at ingest (uric acid per 100 g: BLS 3.02 had it, check BLS 4.0 first, otherwise a free source), how "wenig Purin" works per person (per-portion limit like the dose rules, never a medical target) and its limits text (for diagnosed gout, talk to your doctor); plan only (core source C2, 2026-12-20) | 2 | 2 | 3 | 1 | 1.5 |  |
| `a11y-sheets-very-large` | **Sheets at the largest text**: the large-text gate also checks the sheets of `sheets.spec.ts` at "Sehr gross" (idea from #378) | 1 | 0 | 1 | 0 | 1.0 |  |
| `trait-alternative-names` | **Alternatives named in every language**: en and es names for the plant cooking creams and the other `traits.json` alternatives, with a test like `EverySubstitution_HasEnglishAndSpanish` covering them (idea from #409) | 1 | 0 | 1 | 0 | 1.0 |  |
| `e2e-first-run-diary-pantry` | **First-run E2E for diary and "At home"**: the fresh household checks the empty diary and the empty "Zuhause" page on the phone (idea from #509) | 1 | 0 | 1 | 0 | 1.0 |  |
| `size-cap-headroom` | **Room under the size limit**: `TraitMatcher.cs`, `ingest/daolicious_ingest/write_variant.py` and the new `DesignSystem.razor` sit exactly at the 450-line limit (`ShoppingListPage.razor` is down to 421): split each along its own seams now, so the next feature does not split under pressure (architecture checks 2026-12-10 and 2026-12-20) | 1 | 0 | 1 | 0 | 1.0 |  |
| `radius-token-check` | **Corners only from tokens**: a test that fails on raw `border-radius` values in CSS outside `tokens.css`, so the corner system of 49g stays one system (idea from #528) | 1 | 0 | 1 | 0 | 1.0 |  |
| `dedupe-web-test-forms` | **One form helper for Web tests**: 29 files in `tests/DAOlicious.Web.Tests` each write their own antiforgery-token regex and form post, and most their own temp data folder (`MarketNoteTests`, `MarketTests`, `MealPlanTests`, `ShoppingTests` the biggest clones); extract a shared `TestDataDir` (IDisposable) and `FormClient.PostAsync(page, fields)` and use them where the clones are (duplication sweep 2026-12-20) | 1 | 0 | 1 | 0 | 1.0 |  |
| `dedupe-e2e-console-errors` | **No second console check in E2E**: `e2e/tests/fixtures.ts` already fails every test on console errors, yet 30 specs (`cook-keep-ours`, `eating-out`, `freezer.fresh`, `restock.fresh` and others) still collect them with their own `page.on('console')` block; drop those blocks, keep only checks that test something else (duplication sweep 2026-12-20) | 1 | 0 | 1 | 0 | 1.0 |  |
| `dedupe-e2e-shopping-steps` | **One set of shopping steps in E2E**: `walk-order.spec.ts`, `shopping-receipt.spec.ts`, `pantry.spec.ts` and `offline.spec.ts` each write out adding an own line, putting a recipe on the list, ticking a line and choosing the market; extract `addOwnLine`, `addRecipeToList`, `tickLine` and `startTrip` next to `afterPost` in `fixtures.ts` (duplication sweep 2026-12-21) | 1 | 0 | 1 | 0 | 1.0 |  |
| `dedupe-extension-background-tests` | **Error cases of the extension as a table**: `background.test.ts` repeats the same failed-fetch test for every status and message kind (the biggest clone group outside the C# tests); one `it.each` table per message kind (duplication sweep 2026-12-21) | 1 | 0 | 1 | 0 | 1.0 |  |
| `ds-token-contrast-test` | **Token contrast in CI**: a Web test computes WCAG contrast for every text, line and verdict token on every surface in light, dark and `prefers-contrast: more` (tokens.css parsed, `light-dark()` resolved) and fails below 4.5:1 for text and 3:1 for control edges and verdict dots (design-system re-grade, 2026-12-20) | 3 | 2 | 1 | 0 | 7.0 |  |
| `ds-forced-colors` | **Windows high contrast**: `forced-colors: active` keeps the traffic light, chips, switches, glass bars and focus rings readable (system colours, `forced-color-adjust` only where a verdict needs its colour), checked with Playwright `forcedColors` (design-system re-grade, 2026-12-20) | 2 | 1 | 1 | 0 | 4.0 |  |
| `ds-font-fallback` | **No jump when fonts load**: metric-matched fallback faces (`size-adjust`, `ascent-override`, `descent-override`) for Fraunces (Georgia) and Hanken (system sans), so `font-display: swap` causes no layout shift; CLS 0 on a cold load of / and a recipe (design-system re-grade, 2026-12-20) | 2 | 0 | 1 | 0 | 2.0 |  |
| `ds-lint-more` | **Lint spacing, shadows and keyframes**: extend `.stylelintrc.json` to margin/padding/gap (`--space-*`), `box-shadow` (shadow tokens) and `animation`/`animation-duration` (duration tokens); move the 13 raw spacing values and 4 raw keyframe durations to tokens (design-system re-grade, 2026-12-20) | 2 | 0 | 1 | 0 | 2.0 |  |
| `ds-type-roles-all` | **Every text on a type role**: move the remaining ~257 `var(--text-*)` uses to the `--type-*` roles screen by screen (screenshots light and dark), then drop the `--text-*` sizes and let Stylelint refuse them; the redesign stages R5/R6 go first where they touch the same files (design-system re-grade, 2026-12-20) | 3 | 1 | 3 | 1 | 1.3 |  |
| `ds-ios-dynamic-type` | **iPhone text size**: follow the iOS text size in the home-screen app (`font: -apple-system-body` as root size on WebKit, the own 100/125/150 % setting stays as override), titles grow less than text as today; needs a check on Marvin's iPhone (design-system re-grade, 2026-12-20) | 3 | 0 | 2 | 1 | 1.0 |  |
| `ds-brand-colors-guard` | **Brand colours outside CSS**: a guardrail compares `theme-color`, the native app's icon and splash colours and the browser extension's palette with `tokens.css`; move the extension from its own blue (`#1a56db`) and greys to the brand tokens (design-system re-grade, 2026-12-20) | 2 | 0 | 2 | 0 | 1.0 |  |
| `ds-catalogue-coverage` | **Catalogue complete**: a test fails when a token in `tokens.css` or a component in `Components/UI` is missing on `/design`; `/design?both` shows light and dark side by side for screenshots (design-system re-grade, 2026-12-20) | 2 | 0 | 2 | 0 | 1.0 |  |

## Ready (breadth track after the maintainer wishes, sorted by score)

Rows with an open auto PR are reserved.

| Slug | Idea | N | U | A | R | Score | Depends on |
|---|---|---|---|---|---|---|---|
| `allergy-card-traces` | **Allergy card says traces**: the allergy card for eating out says "avoids traces too" (#452) | 2 | 1 | 1 | 0 | 4.0 |  |
| `pick-order-list-sort` | **Recipe list sorts like every pick**: the list's default sort by verdict uses the shared `PickOrder` of #628, so "Ungeprüft" sits after "Mit Anpassung" there too (idea from #628) | 2 | 1 | 1 | 0 | 4.0 |  |
| `reintro-food-suggest` | **Suggestions while typing a test food**: the histamine test's food field suggests names live from the ingredient check's index instead of the "Verträgt nicht" list only (idea from #633) | 2 | 1 | 1 | 0 | 4.0 |  |
| `scan-our-product` | **Scan names our product**: when a scanned product does not suit the party, the scan answer names the household's own product for that item from 11c if it suits (comparison with Yuka's better alternatives) | 2 | 1 | 1 | 0 | 4.0 |  |
| `scan-history` | **Recently checked products**: "Zuletzt geprüft" in the scan sheet: the household's recently scanned products with their current answer for "Today for", to re-check at home or for a guest without scanning again (hands-on comparison with a scanner app) | 2 | 1 | 1 | 0 | 4.0 |  |
| `split-portion-cook` | **Split portion while cooking**: stage 3 of [plans/split-portion.md](../plans/split-portion.md): step note at the split in the cooking mode, both lines in "Dafür brauchst du" and on the prepare screen; the same note for dislikes and "likes it mild" | 2 | 1 | 1 | 0 | 4.0 | `split-portion-pick` |
| `term-alle-clash` | **One meaning of "Alle"**: the recipe list shows "Passende · Alle" (recipes) right above the "Heute für" chip "Alle" (people); name the chip "Alle zusammen" as the docs call it, in every language and in the tour texts (coherence check) | 2 | 1 | 1 | 0 | 4.0 |  |
| `left-out-own-word` | **Left-out lines in the recipe's own word**: the left-out name on the recipe page and in the cooking mode reads "Knoblauchzehe" as the recipe says, not the list's "Knoblauch frisch" (idea from #733) | 1 | 1 | 1 | 0 | 3.0 |  |
| `guest-traces-on-spot` | **Traces for a guest added on the spot**: the "Heute für" guest sheet offers the same "traces too?" switch as the guest form of #735 (idea from #735) | 1 | 1 | 1 | 0 | 3.0 |  |
| `cleanup-plan-diary-cofactors` | **Diary cofactors plan to features**: `docs/plans/diary-cofactors.md` is fully built (last stage #727); move what lasts to `docs/features/` and update the 23 references (`docs/plans/README.md`) | 1 | 1 | 1 | 0 | 3.0 |  |
| `plain-substitute-notes` | **Plain substitute notes**: plain-language versions of the knowledge-base substitute notes, with a field in `substitutions.json` (idea from #583) | 1 | 1 | 1 | 0 | 3.0 |  |
| `travel-words-more` | **More words in travel packs**: single tree nut kinds, pine nuts and FODMAP groups in the label word packs under the kitchen card (idea from #292) | 1 | 1 | 1 | 0 | 3.0 |  |
| `substitute-sheet-counts` | **How often it worked**: the substitute sheet shows "worked 2×, not 1×" for the household from `SubstituteExperienceStore` (idea from #341) | 1 | 1 | 1 | 0 | 3.0 |  |
| `consolidate-shopping` | **One plan for the Shopping tab**: the tab grows piece by piece (list, trip, markets and map, paid prices, receipts in #204/#220, my product, scanner, pantry "At home", now also cost per week and the freezer; the "List · At home" switch of #268 is given), and each design row picks its own place; one short plan (`docs/plans/shopping-tab.md`) with phone mock-ups decides the tab's parts (list, trip, at home) and moves markets, prices and receipts behind one "Markets and prices" page, which 11a, 11c, 13a and 20a then follow (coherence check) | 4 | 1 | 2 | 0 | 3.0 |  |
| `cook-day-in-share-print` | **Cooking day in shared list**: the "for Thursday: buy on the day or frozen" note also in the shared text and print view of the list (idea from #182) | 1 | 1 | 1 | 0 | 3.0 |  |
| `print-version-name` | **Print says which version**: the print view names the adapted version in its header ("Adapted for …") (idea from #261) | 1 | 1 | 1 | 0 | 3.0 |  |
| `mild-note-cooking-mode` | **Hot note at the step**: the "Hot for …" note also at the cooking mode step that adds the hot line (idea from #335) | 1 | 1 | 1 | 0 | 3.0 |  |
| `menu-questions-fullscreen` | **Questions full screen**: "Show full screen" for one dish's questions on the menu card, like the kitchen card (idea from #294) | 1 | 1 | 1 | 0 | 3.0 |  |
| `friendly-amounts` | **Amounts a cook would write**: scaled down, "0.25 kg Kartoffeln" reads "250 g" and below 1 l in ml (idea from #420), odd results round to a kitchen step ("38 ml" → "40 ml"), and the substitute step note says "ein Drittel" instead of "× 0,33" (idea from #416); recipe page, cooking mode and shopping list alike (follow-up of #372, seen in the UX walkthrough) | 3 | 0 | 1 | 0 | 3.0 |  |
| `why-amount-print-cook` | **Amount in print and cooking mode**: the per-serving amount of the "Why?" line (#415) also in the print view and the cooking mode's ingredient hints (idea from #415) | 1 | 1 | 1 | 0 | 3.0 |  |
| `written-version-marks` | **Marks on written versions**: mark the taken written version's lines like the derived view and let the list follow helper ingredients (#316) | 1 | 1 | 1 | 0 | 3.0 |  |
| `pollen-season-hint` | **Pollen season hint**: a quiet "your threshold may be lower now" hint in pollen season, no verdict change (#400) | 1 | 1 | 1 | 0 | 3.0 |  |
| `e-number-in-why` | **E number in Why?**: show the printed number next to the name in the "Why?" text ("Citronensäure (E 330)") (idea from #480) | 1 | 1 | 1 | 0 | 3.0 |  |
| `not-hot-chip` | **"Not hot" filter**: a filter chip "Nicht scharf" when someone in the party likes it mild (idea from #510) | 1 | 1 | 1 | 0 | 3.0 |  |
| `reintroduce-in-report` | **Tests in the doctor report**: finished reintroduction tests in the report for the doctor (idea from #505) | 1 | 1 | 1 | 0 | 3.0 | `reintroduce-result` |
| `split-in-guest-menu` | **Split portions for guests**: the split-portion offer also in the guest menu (idea from #503) | 1 | 1 | 1 | 0 | 3.0 | `split-portion-offer` |
| `split-same-swap-text` | **Shorter split line**: when the portion's substitute is the same as the one for everyone, the split offer's second line only says that the others keep the original (idea from #572) | 1 | 1 | 1 | 0 | 3.0 |  |
| `left-out-in-shared-text` | **Left out in the shared text**: a shared recipe under "Angepasst" marks left-out lines the way the page does since #609 (idea from #609) | 1 | 1 | 1 | 0 | 3.0 |  |
| `leftover-standard-person` | **No stray "Standard" person**: a household that adds people under Settings instead of the first-run card keeps the built-in "Standard" person (both intolerances) under "Weitere Leute"; turn it into the first added person or drop it once it is unused, and seed the demo household without it; the diary even preselects it as its first person chip (coherence checks) | 3 | 0 | 1 | 0 | 3.0 |  |
| `trait-icons-more` | **More trait icons**: chip icons for sesame, celery, mustard and crustaceans on the person page once there are clear line motifs, from the same sprite as 51b (idea from #627) | 1 | 1 | 1 | 0 | 3.0 |  |
| `week-sunday-next` | **Plan next week on Sunday**: on the week's last day the plan shows "Diese Woche ist noch frei", six collapsed past days and "Woche füllen" for one evening; from Sunday (or once only today is left) the page offers next week first, "Woche füllen" fills next week (UX walkthrough) | 3 | 0 | 1 | 0 | 3.0 |  |
| `homemade-link-count` | **How many turn green**: when a homemade recipe is linked, the sheet says how many of the household's recipes turn "Passt" with it, counted from a dry overlay rebuild (idea from #714) | 1 | 1 | 1 | 0 | 3.0 |  |
| `homemade-hard-to-find` | **Our own instead of hard to find**: the hard-to-find sheet of a line offers the household's homemade recipe that can stand in for it, next to the shop tips (idea from #739) | 1 | 1 | 1 | 0 | 3.0 |  |
| `article-insects` | **Why insects count as crustaceans**: a short knowledge article "Insekten und Kreuzallergien" (crustaceans, house dust mites) with the EU labelling source, linked from the "Why?" of #743 (idea from #743) | 1 | 1 | 1 | 0 | 3.0 |  |
| `food-overview-fit` | **What can I eat? Plan**: someone newly diagnosed first wants an overview, while "Check an ingredient" answers only for a name they already think of; plan a list per person grouped by food kind (fine, small amounts, better not), own exceptions included, read from the ingredient check's index, and where it lives (likely the person page); must settle first what may be shown, because the histamine list is not in the public domain (ADR 0016) (comparison with food-list apps for intolerances) | 4 | 1 | 1 | 1 | 3.0 |  |
| `list-pick-ingredients` | **Skip what you have**: "Add to shopping list" opens a short sheet with the lines (substitutes already applied) to untick what is at home; salt, pepper, oil and water start unticked; first step before the pantry (wish 20) can preselect (common in list apps) | 3 | 1 | 2 | 0 | 2.5 |  |
| `scan-why-cooked` | **Cooked lines in the scan answer**: the scan answer lists the lines that "Cooked is fine" lifts under "Gekocht", as the recipe's "Why?" does, instead of dropping them silently (idea from #641) | 1 | 1 | 1 | 0 | 3.0 |  |
| `homemade-shop-cook` | **Homemade in shopping and cooking**: stage d of [plans/base-recipes-fit.md](../plans/base-recipes-fit.md): the shopping list and the cooking mode follow the link, per-recipe exception "Hier gekaufte nehmen" | 3 | 1 | 2 | 0 | 2.5 | `homemade-swap-group` |
| `roadmap-titles-backfill` | **Roadmap titles in German and Spanish**: `Locales/roadmap/*.json` has titles for about 35 entries; wishes 13a–48f and most Ready rows show English titles in the German UI; translate them and drop lines of entries in Done (idea from #214) | 2 | 0 | 1 | 0 | 2.0 |  |
| `sheet-focus-trap` | **Focus stays in an open sheet**: keyboard focus can leave a non-modal sheet into the page behind it; set `inert` on the page while a sheet is open (native, no library) and add the check to the sheets E2E (idea from #702) | 2 | 0 | 1 | 0 | 2.0 |  |
| `emergency-kit-fit` | **Emergency kit reminder: fit**: short plan whether a person with a severe allergy can note the expiry date of their emergency medication (auto-injector, antihistamine) on the person page, with a reminder kind of 30b a month before; a reminder only, no medical advice (comparison with allergy apps such as Spokin) | 2 | 0 | 1 | 0 | 2.0 |  |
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
| `restaurant-diary-copy` | **Restaurant meal into the diary**: "Auch ins Tagebuch" on a restaurant visit, a free-text meal for the own diary (#381) | 2 | 0 | 1 | 0 | 2.0 |  |
| `want-to-cook` | **Want to cook**: a "Noch kochen" mark next to the heart, its own filter, and "Fill the week" and "Surprise me" try those first (comparison with Chefkoch's and KptnCook's "want to cook" lists) | 2 | 0 | 1 | 0 | 2.0 |  |
| `list-add-by-voice` | **Add by Siri**: an iPhone Shortcut "Add to DAOlicious" for Siri that puts spoken items on the shopping list with the extension-style token, set up from the share guide (comparison with Bring!'s Siri support) | 2 | 0 | 1 | 0 | 2.0 |  |
| `diary-stool-form` | **Stool form in the diary**: an optional stool form (seven drawn shapes after the Bristol scale, neutral words) in the complaint sheet when "Bauchweh, Durchfall" is picked, counted in the doctor report (hands-on comparison with a gut-health diary app) | 2 | 0 | 1 | 0 | 2.0 |  |
| `timer-pill-everywhere` | **Timer pill on every page**: a running cooking timer stays visible as the small pill of 49f on every page of the app, not only in the cooking mode, and opens the large timer (hands-on comparison with a recipe app) | 2 | 0 | 1 | 0 | 2.0 | `timer-ring-drag` |
| `diary-reminder-kind` | **Daily "no complaints?" push**: reminder kind "diary": the daily push asks "Heute ohne Beschwerden?" and opens the diary at today's day row (idea from #513) | 2 | 0 | 1 | 0 | 2.0 | `diary-symptom-free-days` |
| `own-texts-our-version` | **Our version for own texts**: the "keep as our version" offer also for the household's own recipes, with the text's earlier state one tap away, and an accepted written version taken over as our version (ideas from #517) | 2 | 1 | 2 | 0 | 2.0 |  |
| `thumb-photo-tone` | **Photo colour while loading**: list thumbnails and the 49h shelves show the stored photo tone (`recipe_image_tones`) while they load, as the hero does since #530; the native API exposes `image_tone` for the app's placeholders (ideas from #530, #535, #537) | 2 | 0 | 1 | 0 | 2.0 |  |
| `reintroduce-test-again` | **Test this group again**: "Nochmal testen" on a finished test row opens the start sheet with that group chosen (idea from #606) | 2 | 0 | 1 | 0 | 2.0 |  |
| `permission-ask-button` | **Allow right there**: an "Erlauben" button next to "Noch nicht gefragt" in the permissions sheet that asks for notifications or the camera on the spot (idea from #624) | 2 | 0 | 1 | 0 | 2.0 |  |
| `homemade-nutrition` | **Nutrition of homemade lines**: stage e of [plans/base-recipes-fit.md](../plans/base-recipes-fit.md): a linked line takes the homemade recipe's stored values, scaled like the flags | 2 | 0 | 1 | 0 | 2.0 | `homemade-links` |
| `aisle-market-one` | **Aisle field for the right market**: on a multi-market trip the item sheet prefills the aisle from the line's own market but labels and saves it for the trip's market (`ShoppingListPage.AisleOf` vs `ShopItemAisle`); use one market for both (#577, from #571) | 2 | 0 | 1 | 0 | 2.0 | |
| `home-recipes-in-view` | **First recipes in view**: on a phone the empty "Heute" card and the tour card still fill the first screen, the first recipe photo starts at its bottom edge; an empty "Heute" shrinks to one line with "Gemeinsam wählen", so the first row of recipes shows (UX walkthrough after #705) | 2 | 0 | 1 | 0 | 2.0 |  |
| `copy-after-dock` | **Texts name the dock buttons**: the empty shopping list, the shopping tour step and the old-rating warning say „Auf die Liste“, the dock button now reads "Liste" (#708); the texts name what the button shows, in every language (UX walkthrough) | 2 | 0 | 1 | 0 | 2.0 |  |
| `import-copy-rating` | **Texts without "gets rated"**: import, own recipe, draft and edit still name the rating as a step ("holen und bewerten lassen", "dann wird es bewertet", "Rezept gespeichert und bewertet", "Nach dem Speichern bewerten wir es neu"); it happens on its own, so the texts (`Import.Subtitle`, `Draft.Own.Hint`, `Draft.Own.Subtitle`, `Draft.Ready`, `Edit.Subtitle`) drop it in every language (coherence check 2026-12-21) | 2 | 0 | 1 | 0 | 2.0 |  |
| `wide-top-and-dock` | **Tidy edges on wide screens**: from 768 px the page titles sit 4 to 7 px below the window edge although there is no status bar there, and the recipe dock starts at a fixed 128 px while the content starts at 192 px on a 1440 px window; give the title row the page's top spacing and align the dock with the content column (measured in the coherence check 2026-12-21) | 2 | 0 | 1 | 0 | 2.0 |  |
| `step-head-word-links` | **"Tomaten" in a step means the cherry tomatoes**: a step's plain word marks the compound line it stands for ("Tomaten" for "Kirschtomaten") when only one line fits, with an allow-list for the first part, and compounds that are another food ("Salzstangen" for salt) are never marked (idea and review note from #742) | 2 | 1 | 1 | 1 | 2.0 |  |
| `readme-shots-scenario` | **README screenshots run again**: `scripts/screenshots.sh` stops at the person page, because `scenario.cjs` clicks the histamine switch that now sits in a sheet; go through the new sheets, check the later steps too, then regenerate the images, which still show the app before the redesign's recipe page (README check 2026-12-21; the last redesign stage R10 needs it too) | 2 | 0 | 1 | 0 | 2.0 |  |
| `diary-complaint-two-taps` | **"What didn't agree" in two taps**: complaint chips on the diary day log a complaint with one tap (strength and note editable afterwards), then the core-jobs spec lowers its ceiling for that job to 2 (idea from #712) | 3 | 1 | 2 | 1 | 1.7 |  |
| `pantry-offline` | **"At home" offline**: pantry changes (item sheet, used up, cooked sheet) go through the outbox with explicit states (ADR 0017), so "At home" works in the cellar (idea from #324) | 3 | 0 | 2 | 0 | 1.5 |  |
| `card-languages-more` | **More kitchen card languages**: reviewed Greek, Turkish and Thai cards, the gate for more travel cuisines (idea from #276) | 2 | 1 | 2 | 1 | 1.3 |  |
| `course-path-fodmap` | **Low-FODMAP starter path**: a second course path linked from the FODMAP phase in the diary (idea from #344) | 2 | 1 | 2 | 1 | 1.3 | `course-paths` |
| `check-amount` | **Up to how much**: "Check an ingredient" says up to which amount per serving it is fine for the person, like the serving-size lights of the Monash FODMAP app (comparison) | 2 | 1 | 2 | 1 | 1.3 |  |
| `remembered-aisles-settings` | **Remembered aisles in the settings**: list all remembered items with "forget" per row (idea from #183) | 1 | 0 | 1 | 0 | 1.0 |  |
| `cheapest-last-time` | **Cheapest last time**: mark the lowest of the shown market prices subtly when the difference is notable (idea from #184) | 1 | 0 | 1 | 0 | 1.0 |  |
| `fallback-price-market` | **Market on fallback prices**: in "Note prices", a small market name next to a placeholder price from another market (idea from #185) | 1 | 0 | 1 | 0 | 1.0 |  |
| `plan-season-leaf` | **In season in the week plan**: the leaf next to a planned dish when it is in season that week (idea from #283) | 1 | 0 | 1 | 0 | 1.0 |  |
| `signed-in-apps` | **Signed-in apps**: native app device tokens listed with "Sign out" next to the extension token on the person page (idea from #264) | 1 | 0 | 1 | 0 | 1.0 |  |
| `receipt-unmatched-add` | **Price from a leftover receipt line**: tap a receipt line no item took to note its price under a typed item name (idea from #204) | 1 | 0 | 1 | 0 | 1.0 |  |
| `recipe-cost-child-portions` | **Recipe cost with child portions**: the recipe page's cost line uses `PortionsToBuy` like the list (idea from #333) | 1 | 0 | 1 | 0 | 1.0 |  |
| `last-price-pack` | **Price with its pack**: the last paid price on the list names the pack ("last 1.40 for 1 l") (idea from #318) | 1 | 0 | 1 | 0 | 1.0 |  |
| `market-ids-links` | **Market links survive a rename**: our product per market (11c) and paid prices (#159) point to the market's id instead of its name, so renaming a favourite keeps them; before 48b builds on them (idea from #365) | 2 | 0 | 1 | 1 | 1.0 |  |
| `household-name-settings` | **Which household am I in?**: Settings shows the household's name once there are several (idea from #325) | 1 | 0 | 1 | 0 | 1.0 |  |
| `runtime-namespace` | **Runtime types in their own namespace**: rename the namespace of the types moved into `DAOlicious.Runtime` (#403) from `DAOlicious.Data` to `DAOlicious.Runtime`, mechanical, when few PRs are open (idea from #403) | 1 | 0 | 1 | 0 | 1.0 |  |
| `restaurant-dish-suggestions` | **Dishes from the menu**: the visit sheet offers the linked menu's dish names (#381) | 1 | 0 | 1 | 0 | 1.0 |  |
| `budget-fill-anyway` | **Fill anyway on a budget**: "Fill the rest anyway" in the budget notice, prefer dishes that share packs (#374) | 1 | 0 | 1 | 0 | 1.0 |  |
| `read-timer-end` | **Timer end read aloud**: read the timer's end aloud when read-aloud is on (#379) | 1 | 0 | 1 | 0 | 1.0 |  |
| `help-display-entry` | **Help for display**: a help entry "Darstellung" for theme, accent, text size and texts (#378) | 1 | 0 | 1 | 0 | 1.0 |  |
| `guests-hint-week` | **Guests on the week card**: a small "with guests" hint on a dish card in `/week` (#392) | 1 | 0 | 1 | 0 | 1.0 |  |
| `shop-together-done-by` | **Who ticked it**: "Tom hat es": who ticked a line, shown on others' ticked lines (#406) | 1 | 0 | 1 | 0 | 1.0 |  |
| `shop-together-who-are-you` | **Which person is this device**: a device without an account says once which person it is, so "Du" and the own part work there (#406) | 1 | 0 | 1 | 0 | 1.0 |  |
| `own-market-edit` | **Edit an own shop**: edit an own shop's name, address and place, optional opening hours (#419) | 1 | 0 | 1 | 0 | 1.0 |  |
| `calcium-recipe-row` | **Calcium on the recipe page**: calcium on the recipe page as a person setting (#413) | 1 | 0 | 1 | 0 | 1.0 |  |
| `market-kind-tag` | **Shop kind tag**: a small "Drogerie" or "Bioladen" tag on market rows once 48c suggests markets (#386) | 1 | 0 | 1 | 0 | 1.0 |  |
| `market-suggest-in-sheet` | **Why this market, in the sheet**: the suggested market's reason also in the item sheet next to "Wo kaufen?" (#445) | 1 | 0 | 1 | 0 | 1.0 |  |
| `line-section-offline` | **Moved line, offline**: a line moved to another market changes section on the device right away while offline (#439) | 1 | 0 | 1 | 0 | 1.0 |  |
| `pantry-homemade` | **Homemade in "At home"**: homemade basics in "At home" ("noch 2 Gläser Pesto") (#453) | 1 | 0 | 1 | 0 | 1.0 |  |
| `month-review-marks` | **Marked days in the review**: the month review shows marked days next to complaint days in one strip (idea from #508) | 1 | 0 | 1 | 0 | 1.0 | `diary-cofactors` |
| `diary-past-days-ok` | **Good days for a whole week**: "Ohne Beschwerden" for several past days at once (a week view of unknown days) (idea from #513) | 1 | 0 | 1 | 0 | 1.0 | `diary-symptom-free-days` |
| `edge-swipe-back` | **Swipe back from the edge**: a swipe right from the left edge goes back on detail pages, since the installed iOS app has no system back swipe in some states; with the 49d slide-out, off with reduced motion (idea from #512) | 3 | 0 | 2 | 1 | 1.0 |  |
| `measured-unit-field` | **Unit field for measured values**: a `unit` field in the EFSA histamine JSON instead of the hard-coded drink groups in `MeasuredText.IsDrink` (review note on #504, #516) | 1 | 0 | 1 | 0 | 1.0 |  |
| `card-more-sheet` | **⋯ on recipe cards**: one shared ⋯ sheet for recipe cards on the list and the shelves, filled on tap, reusing the 49i sheet; "Share the ingredient list" as its own row there (ideas from #536) | 2 | 0 | 2 | 0 | 1.0 |  |
| `native-day-marks` | **Day marks in the app API**: the diary day marks of #564 in `/api/app/v1` and its outbox, so the native app can read and set them (idea from #564) | 1 | 0 | 1 | 0 | 1.0 |  |
| `reminder-opens-today` | **Reminder opens today**: the daily reminder opens the diary at today's day row (`#heute`), as the diary-cofactors plan suggests (idea from #564) | 1 | 0 | 1 | 0 | 1.0 |  |
| `department-cube-words` | **Stock cubes in the right aisle**: department words also match inside compounds, so "Bouillonwürfel" and "Brühwürfel" land with the stock instead of "Sonstiges" (idea from #645) | 1 | 0 | 1 | 0 | 1.0 |  |
| `feedback-filed-retention` | **Filed feedback kept no longer than needed**: cap `feedback-filed.jsonl` (for example 12 months) or drop the text once the issue exists, as the privacy pack of #718 records (idea from #718) | 1 | 0 | 1 | 0 | 1.0 |  |
| `csp-violation-reports` | **CSP violations in the ops check**: a `report-to` endpoint counts violations of the enforced CSP per directive and shows them in `/ops/status` (idea from #682) | 1 | 0 | 1 | 0 | 1.0 | |
| `step-ingredients-split-point` | **Step ingredients from the adding step**: the cooking mode's "Dafür brauchst du" uses the adding-step matching of the split point (#561) instead of its own name search (ADR 0076 consequences) | 2 | 0 | 2 | 1 | 0.7 |  |
| `privacy-consent-step` | **Consent for health data in the app**: a required consent switch when the first person is set up and in invitations, like the guest form, the legal basis #718 names for going public (idea from #718) | 2 | 0 | 2 | 1 | 0.7 |  |
| `account-delete-in-app` | **Delete one's own account in the settings**: instead of via feedback, with the household data that only this account holds (idea from #718) | 2 | 0 | 2 | 1 | 0.7 |  |
| `label-photo-nutrition` | **Nutrition from the label photo**: the label photo also reads per-100 g nutrition values (#465) | 1 | 0 | 1 | 1 | 0.5 |  |
| `sheet-row-live-value` | **Row value follows its sheet**: a settings row shows its new value as soon as its sheet closes, before "Speichern" (idea from #627) | 1 | 0 | 1 | 0 | 1.0 |  |
| `help-group-names` | **Guides are no tours**: under "Rundgänge" the help also lists news, the share and timer guides, the roadmap and privacy; give those their own heading so the tours stand alone (coherence check 2026-12-21) | 1 | 0 | 1 | 0 | 1.0 |  |

## Parked breadth ideas

New breadth ideas wait here while the core track is not healthy (idea-finder.md section 4);
they move to "Ready" once it is. One line each: `slug`: title and source.

- None right now (all moved to "Ready" on 2026-12-10, when the core track became healthy).

## Recent idea runs

| Date | Source | New entries |
|---|---|---|
| 2026-12-21 | Comparison with recipe, shopping and allergy apps (source 3) with the coherence check (first of the day) and the duplication sweep, 21:50 UTC: store pages of two family meal planners with diet profiles, a big recipe platform, a shopping list app and a food-list app for intolerances: new is only a browsable overview per person (`food-overview-fit`); loyalty cards rejected (`rejected.md`), the rest exists or is a row; coherence check on master with demo data (first start; phone: recipes, recipe page, cooking mode, week, shopping, at home, markets, diary, eating out, settings, help, import; desktop: six of them): no new overlap, but texts that name the rating as a step, titles and dock off the grid on wide screens and guides listed as tours (`import-copy-rating`, `wide-top-and-dock`, `help-group-names`); README checked: homemade ingredients and the separate portion added, images not regenerated because the script is broken (`readme-shots-scenario`); duplication sweep: 391 clones, 1.89 % of the lines, two new groups (`dedupe-e2e-shopping-steps`, `dedupe-extension-background-tests`), `RecipeScorerTests` left alone (each rating case reads better written out); stage c2 of homemade ingredients had no row (`homemade-swap-group`); ideas for later from #730–#746 (skipped: flags in the app API's recipe list, noted in the native plan; coverage report of icon names, 51d checks coverage); rows shipped since are moved to Done by #752. Architecture check due 2026-12-23, scorecard 2026-12-27; next core source C4, next general source 4 |
| 2026-12-20 | Core source C3 (substitute quality), 21:50 UTC: walked `substitutions.json` (138 entries, 84 fixing histamine) and the `traits.json` alternatives against the 678 "avoid" rows of the full histamine list: since 12-11 vinegars, pickles, spinach, fruit and hard cheese got swaps, but the common wine vinegar names have no key (`wine-vinegar-names-swap`), and aged cheeses, smoked fish and tuna, cured meat and rocket have none although the list rates a fitting swap well tolerated (`aged-cheese-hist-swap`, `smoked-fish-hist-swap`, `cured-meat-hist-swap`, `rocket-hist-swap`); skipped: soy sauce (no sourced swap, coconut aminos are fermented too), stock (homemade stock of ADR 0073 covers it), citrus zest (no well tolerated swap on the list), chocolate (carob is "avoid" too); household learning not checked (demo data has none); ideas for later from #717–#735 (skipped: `js-bundle` of #717, already wish 53g `instant-scripts`; a dot on the day strip for a test day, too small; a seed-mix rule, needs a source; a line-name coverage report, 51d checks coverage); 11 rows to Done. Coherence check due in the first run of 2026-12-21, architecture check 2026-12-20, scorecard updated today, duplication sweep due Monday; next general source 3 (comparison) | 15 |
| 2026-12-20 | UX walkthrough (source 2), 18:50 UTC, on the live app (demo household, phone: recipes, recipe page, cooking mode, week, shopping, settings, eating out, diary, help): the left-out garlic stays unmarked in a compound ("Knoblauchzehe", `compound-swap-matching` rescored to N 3), the cooking mode still lists the line the page leaves out (`cook-left-out-same`), Sunday shows a past week (`week-sunday-next`), the first screen still has no recipe after #705 (`home-recipes-in-view`), texts still name „Auf die Liste“ after the dock (`copy-after-dock`); `leftover-standard-person` still applies; ideas for later from #714 and #715 (`homemade-link-count`); 3 core rows to Done. Coherence check still due in the first run of 2026-12-21, architecture check 2026-12-20, scorecard updated today, duplication sweep due Monday; next core source C3 (substitute quality) | 5 |
| 2026-12-20 | Core source C2 (missing intolerances), 15:50 UTC: web search for what households in CH/DE/AT avoid that a person cannot pick yet: insects in Swiss shops cross-react with crustacean and mite allergy and must say so on the label (`insects-crustacean`), single pulses instead of one legume trait, since co-sensitisation is frequent but often not relevant and pea protein allergy grows (`legumes-split`), and a low-purine plan for gout (`purine-fit`, uric acid in BLS to check); skipped: oxalate for kidney stones (no free per-food source found yet), tyramine for MAO inhibitors (few households, mostly covered by the histamine list), glutamate (no evidence for an intolerance); ideas for later from #702–#713 (skipped: rolling seven-day week of #705, changes the Monday week model for little gain; the empty-list shopping route of #712, already timed from the recipe tab); 8 core rows to Done. Coherence check deferred to the first run of 2026-12-21: the feature PRs since 09:50 are mostly redesign stages of one manual thread that is still changing the recipe page; architecture check 2026-12-20, scorecard updated today, duplication sweep due Monday; next general source 2 (UX walkthrough) | 6 |
| 2026-12-20 | Feature map gaps (source 1), 12:50 UTC: two 🟡/⬜ maintainer rows had a plan but no build rows: homemade ingredients (stages b to e of `base-recipes-fit`, ADR 0073) and split portion stage 2b (`split-portion-pick`, which `split-portion-cook` needs); the other 🟡/⬜ rows already have rows; issue #577 taken over (the stale news spot is gone with the folded changelog, the aisle market mismatch is still in the code: `aisle-market-one`); ideas for later from #672–#699 (skipped: stage 2 grouping and two GuideArt drawings of #680, only if the iPhone check needs them; shared iCloud Shortcut, needs the maintainer's account; private histamine gold set, a manual data-repo task; icon coverage report, 51d checks coverage; weekly fold, part of the cleanup run); 5 rows to Done. Coherence check done today at 09:50, architecture check 2026-12-20, duplication sweep not due (Monday); next core source C2 (missing intolerances) | 9 |
| 2026-12-20 | Core source C1 (accuracy audit) as the live coverage (the portal sample audit is the manual thread's `chefkoch-audit`, so not run twice) with the coherence check (first of the day, 22 PRs since 12-12 incl. the redesign R1 to R3), the architecture check and the duplication sweep, 09:50 UTC: live `knowledgeCoverage` (15 recipes, 154 lines): new gaps `fett`, `sobanudeln`, `chiliöl` and the unsplit "Fett und Paniermehl" (`live-gaps-fat-soba-chili`, `joined-line-fat-crumbs`), the rest is `live-gaps-mixes`; coherence check on the live app (demo household, phone: recipes, recipe page, week, shopping, diary, eating out, settings, help): no new overlap after the redesign; the week still opens on a past Monday and the list starts below the Today and tour cards (both `home-first-answer`), the stray "Standard" person (settings and diary chips) and the diary's hints card above its empty state still apply; README not checked (the redesign threads are still changing the look, images after their last PR); architecture check (last 2026-12-10): ADRs 0083 to 0086 keep the split (hard-to-find stored at ingest, the left-out limit is a runtime comparison of flags), no new store, `Program.cs` 355 lines, the new `DAOlicious.UI` library has no layer rule yet (manual row `ui-layer-rule`), three files at the 450-line cap (`size-cap-headroom` updated); duplication sweep: 364 clones (1.9 %), two rows for the biggest groups (`dedupe-web-test-forms`, `dedupe-e2e-console-errors`), skipped: clones inside single test files (`background.test.ts`, `RecipeScorerTests`, `shopping-receipt.spec.ts`, arranged cases of one test) and `app.css` against the extension's `styles.css` (two products); ideas for later from #640–#671 (skipped: za'atar, already an entry; rye rolls, no entry yet); 6 core rows to Done. Next general source 1 (feature map gaps) | 11 |
| 2026-12-12 | Principles and quality (source 4) with the coherence check (16 feature PRs since 12:50, two new sheets), 15:50 UTC, on the live app (demo household, phone: recipes, recipe page, settings, person page, group page, diary): the new person page sheets, permissions row and ingredient icons fit the settings and recipe page without overlap; the stray "Standard" person is now also the diary's first, preselected person chip (`leftover-standard-person` rescored to N 3); the empty diary still shows the hints card above its own empty state (`diary-empty-hints`); the left-out lines in the steps now read "weglassen"; README not checked again (done at 09:50); English recipes from before #621 get a backfill row (`english-import-backfill`); reintroduction stage 4 added (`reintroduce-day-check`); ideas for later from #622–#639 (skipped: icons in the native app, part of 18c; a shared iCloud Shortcut link, needs the maintainer's iCloud account and is optional; combined page fetch from #617, too small); 12 wish and core rows to Done. Architecture check due from 2026-12-13, duplication sweep not due (Monday); next core source C1 (accuracy audit) | 11 |
| 2026-12-12 | Core source C4 (uncertainty and transparency) with the coherence check (17 feature PRs since 09:50), 12:50 UTC: live `knowledgeCoverage` (15 recipes, 155 lines, 12 unknown and 9 histamine gap lines, no Green recipe with a gap): "Salsa" is a histamine gap instead of tomato (`salsa-histamine`), starch mixes and a few names have no entry (`live-gaps-mixes`), the English lines ("tbsp soy sauce", "cloves of garlic") come from an English import that #621 will translate at import (once it is merged, a backfill row for older English recipes follows); dose rules keep unknown amounts unknown, the per-person verdict and the recipe list say "Ungeprüft" honestly, but guest menu, vote suggestions and "Surprise me" rank Ungeprüft like "Mit Anpassung" (`unchecked-after-adapted`); coherence check on the live app (demo household, phone: recipes, recipe page, week, shopping, diary, eating out, settings after #603 and #620): settings now one household section, no new overlap, `leftover-standard-person` still applies; README not checked again (done at 09:50); ideas for later from #602–#620 (skipped: theme-auto hint #603, combined page fetch #617); plan stages added as rows (49l·, 49l··, 51b–51d, `reintroduce-histamine`); 15 rows to Done. Architecture check due from 2026-12-13, duplication sweep not due (Monday); next general source 4 (principles and quality) | 16 |
| 2026-12-12 | Comparison with recipe and allergy apps with the coherence check (first of the day), 09:50 UTC: web search and store pages of a cooking-companion app (import, step mode with tappable amounts, hands-free mode, timers, scales), a recipe manager (cooking mode, household sharing, shopping list without what you have) and two allergy apps (product scanner with profiles for everyone at once, a community app with filtered recipes and an auto-injector expiry reminder): all exists or is a row except the emergency kit reminder (`emergency-kit-fit`); blog feeds skipped (portals stay household-imported, scraping on a schedule is not wanted); coherence check on the live app (demo household, phone: recipes, recipe page, week, shopping, diary, eating out, profile): after the maintainer's recipe page series #590–#597 left-out lines leave the adapted list but the steps still name them (`left-out-in-steps`); `diary-empty-hints` and `leftover-standard-person` still apply; no new overlap; README checked: texts still match (own photos, adapted view), images regenerated; ideas for later from #581–#598 (skipped: per-problem swap notes, only if more label hints come up); 5 core and Ready rows to Done (`per-person-follows-party` by #590). Architecture check due from 2026-12-13, duplication sweep not due (Monday); next core source C4 (uncertainty and transparency) | 7 |
| 2026-12-11 | Core source C3 (substitute quality), 09:00 UTC: walked `substitutions.json` (88 entries) and the 291 alternatives in `traits.json` against the full histamine list: the histamine side still has swaps only for wine, sour cream, cream, tomato and aubergine, while vinegars, strawberries and other fruit, spinach and pickles are "avoid" and have well tolerated swaps on the same list; the pumpkin seed nut swaps do not name histamine although the seeds are well tolerated, and the ground sunflower seed baking swap is itself "avoid" for histamine; `sesam` and `senf` have no swap (mustard skipped: no sourced swap that keeps its role); fixes and carried traits otherwise look right; household learning not checked (demo data has none); ideas for later from #567–#582 (skipped: step tags in the app API, part of 18c's later stages); 7 core rows, 2 Ready rows and 18c stage 2a to Done, `ui-declutter` and `learned-walk-order` out of "In progress". Coherence check done today at 00:50 (no new page since), architecture check 2026-12-10, duplication sweep not due (Monday); next general source 3 (comparison) | 10 |

## Manual only (protected paths, the automation must not)

- `quality-scorecard`, `lighthouse-budget`, `coverage-floor`, `stryker-domain`, `zap-baseline`, `glossary-lint`, `asset-count-guard`, `deploy-warmup`, `ops-hourly` (data repo), `chefkoch-audit`, `voiceover-round`: the protected half of the maintainer's 10-target (2026-12-19), built by the manual thread "App auf Spitzenniveau bringen" (finished).
- `sqlite-out-of-home`: remove the SqliteException from `Home.razor`, delete the exception in
  `LayerRulesTests.KnownSqliteLeaks` (architecture tests are protected).
- `roadmap-titles-in-idea-run`: `idea-finder.md` section 4 should say that the idea agent adds
  de and es titles to `Locales/roadmap/*.json` for new entries and drops lines of entries
  moved to Done (idea from #214; the playbook is protected).
- `drop-import-legacy-cap`: drop the `import_recipes.py` entry from `legacy_cap` in
  `scripts/guardrails.sh` now that the module is split (#137; guardrails are protected).
- `article-review-age`: `idea-finder.md` should have the idea agent list knowledge articles whose
  `reviewed` month is older than a year (ideas from #274 and #287; the playbook is protected).
- `coverage-in-c4`: `idea-finder.md` C4 (and C1 while it is blocked) should name `knowledgeCoverage.top_gaps` of `/ops/status` as the work list for knowledge-base rows (idea from #467; the playbook is protected).
- `triage-wish-done-any-time`: `scripts/auto-triage.py` should treat a wish row as done when any merged PR ever had its branch, not only within 7 days and the last 100 closed PRs (it listed wishes merged days ago, e.g. 17e, 26b···, 40b, 42b; idea from #506; the triage is protected).

- `ui-layer-rule`: `LayerRulesTests` should keep the shared Razor library `DAOlicious.UI` (ADR 0084) free of `Knowledge`, `Data`, `Web` and the ingest, as it does for `Runtime` (architecture check 2026-12-20; architecture tests are protected).

## Needs the maintainer

- 2026-12-08 · **Ask the chains for product data**: once the app is public, ask Migros and Coop for access to their product data (the only way per `docs/product/shop-sites-research.md`); the request goes out under the maintainer's name (idea from #206).
- 2026-12-08 · **Apple developer account**: needed only when the native app should run on the maintainer's iPhone through TestFlight (wish 18g; 99 USD per year; Google Play 25 USD once for the store). The maintainer decided 2026-12-08: later; 18a–18f run without it.
- 2026-12-20 · **No false slow-page alarms** (`ops-alert-min-sample`): built in the data repo as Marvin-Mueller/DAOlicious-data#10, which is outside the automatic review and needs the maintainer's merge; afterwards `docs/automation/operations.md` (protected) should name the new rule.

## Done

- Taps answer at once: heart, stars, tolerated and substitute worked (53b, #736)
- Homemade ingredients: link sheet, line link and "Why?" place (#739)
- "Lachs, geräuchert" rates as smoked salmon (#744)
- Compounds such as "Knoblauchzehe" marked in the steps for swaps and left-out lines (#742)
- Insects count as crustaceans for crustacean allergy (#743)
- `english-import-backfill` dropped without a build: the live app has no English lines left (checked 2026-12-20)
- Accuracy audit 1: 100 Fooby and Betty Bossi recipes, false beer and Maggi flags, egli fish, everyday names on the histamine list, Swiss units (#471)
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
- Written version on request (wish 15c stage 2, #316), our version stage 1 data and ingest (wish 43b, #366), delete and watch households (wish 17f stages 2–3, #369, #370)
- Fill the week within budget, swap and share a vote, own step photos (wishes 27b, 31b, 41b stage 2, #374, #375, #376), fibre gap in the phase card (wish 44b stage 1, #377)
- Large text, read new steps aloud, plain language (wishes 45b–45d, #378–#380), restaurant memory (wish 46b, #381), restock design and part 1 (wishes 47a, 47b, #363, #384), kind of shop (wish 48e, #386)
- Change the tolerated amount, guests at a hand-planned dish, salicylate note, pine nuts in menu pesto (#389, #392–#394)
- Unknown lines plan (ADR 0070, #395), sorbitol and fructose amounts (#396), 39 golden recipes (#397), pollen plan (ADR 0071, #400), substitutes checked (#401), nightshade swaps (#402)
- Native app stage 1: shared runtime library (wish 18c, ADR 0072, #403), market per line, together in different markets, own shops (wishes 48b, 42c, 48f, #385, #406, #419), our version on the page (wish 43b stage 2, #407), calcium gap (wish 44b stage 2, #413)
- Bare meat cuts, whipping cream substitute, fruit piece weights, amount in the diary offer, FODMAP note, more hidden menu parts, amount on the "Why?" line, dry-weight ratios, nutrition golden set, kg and l scale with portions (#408–#412, #414–#417, #420), edit test fix (#405)
- Pack weights, more menu sauces, FODMAP note on "Why?", fruit halves weighed, own amounts under the stepper, edits keep roles, lactose-free butter and light grape juice (#424, #426–#429, #431, #432), one "How was it?" card, substitute at home counts, substitute sheet while cooking (#421–#423), restock from every sheet (wish 47b part 2, #418)
- Say what we do not know (#435), alpha-gal (#434), egg, plant dairy, aged cheese, nut, sesame and soy swaps (#443, #444, #447, #449), pumpkin sauce for histamine (#433), fish or plant word cancels meat (#448), nut oils note (#451), our version in the list (wish 43b stage 3, #442), low FODMAP start reminder (wish 44b stage 3, #440), restock offline (wish 47b part 3, #438), move a line offline and suggested market per item (wishes 48b, 48c, #439, #445)
- Substitute gap test, coverage count, word variants, swaps for several problems, unit-aware substitutes, pollen traits, label photo and its serving size, traces, label basics, another substitute per recipe, homemade-ingredients plan (ADR 0073), axe on every page (#441, #450, #452–#454, #456–#459, #464–#467)
- Cooked from the today card, thaw in the fridge, written versions on our version (wish 43b···), trip order across markets (wish 48d) (#460–#463)
- Reminders that save food: one opt-in push a day with the today card's thaw and buy-fresh lines, VAPID key created by the deploy as a Fly secret, wake-up workflow every 30 minutes (wish 30b, approved 2026-12-09)
- Unknown lines shown as "Ungeprüft" instead of Green (decided 2026-12-09, ADR 0074)
- Accuracy audit 1 follow-ups: "A oder B" lines, sauces with histamine, staple and top unknown names on the histamine list, split "Salz und Pfeffer", E numbers, full and German 2024 SIGHI lists, measured histamine under Why? (#477, #480, #481, #487, #499–#501, #504)
- Swaps: plant raw dairy toppings, seed toppings, aquafaba, nickel and salicylate swaps, swap families checked for FODMAP (#474, #475, #478, #479, #502); meat kind from the title (#483); "Cooked is fine" for pollen (#482)
- Plans: one pot, two portions (ADR 0076, #503), test one group at a time (#505), other triggers in the diary (#508), motion and glass (wish 49a, ADR 0077, #506)
- Similar, and it fits (wish 50, #496); same word checked (#476); first-run E2E for plan and list (#509); opened too long, too long in the freezer, why articles everywhere, "hot" in the list (#468–#470, #510)
- Amounts with their units (#519); Find the line in steps and title (#520); False egg and mollusc flags (#521); Unknown names of the second audit (#522); Cooked instead of raw (#523); Good days count too (#513); Unit words in sync (#514); Keep it as our version (#517); Glass bars (#511); Pages that move with you (#512); 49f stage 1, amounts column (#507); measured histamine from EFSA under Why? (#516)
- Look and feel 49c, 49e, 49f·, 49g, 49h, 49i, 49j (#530, #531, #534, #528, #535, #536, #537); whole words in steps (#532); gluten-free biscuits (#533); Kistchen as a unit (#542); sulphites and polyols by name (#524); more ready-made sauces (#525); bracketed alternatives (#526); cooked products are cooked (#527); plant swap for Schmand (#543); tolerated it? next morning (#539)
- Filters that show what they find (wish 49k, #538); shop brands out of the name (#547); acid without citrus (#546); Schälchen as a unit (#550); garam masala and nori swaps (#553); Swiss bakery names (#551)
- Wheat allergy (#554); buckwheat allergy (#555); "A/B" and "bzw." choices (#556); split point per line (#561); diary day marks (#564); sugar for polyols, unsulphured dried fruit (#565); Today for as one pill (#549); allergy card starts with you (#563); back button in the top bar (#544); step swipe on iPhone (#545); App workflow for the native app (#566)
- Split offer in Why (#572); test one group day by day (#562); complaints on marked days (#573); polyol doses (#575); swaps keep the heat state (#578); seed butters (#579); rice flour on the histamine list (#580); recipe page verdict in one sentence (#567); calmer week, diary, eating out, lists and settings (#574); learned walk through each store (#571); appetite per person (#568); native app core stage 2a (#576)
- Meat kind from the portal's categories (#581); substitutes in plain words (#583); pepper and ginger high in salicylates (#585); gluten-free bread FODMAP note (#586); only the people at the table in the per-person line (#590)
- Test result into settings (#606); veal sausages keep pork (#611); spirit vinegar, fruit, pak choi and nut swaps for histamine (#607, #612, #614, #615); what a pinch weighs (#616); portal categories for older recipes (#617); gingerbread salicylates (#618); pink pepper checked (#619); skewers are not food (#588); left out in the steps, tolerated in Why?, swap feedback in one card (#609, #584, #610); settings as one pattern and ingredient icons design (wishes 49l stage 1 and 51a, #603, #608); people, groups and households as one section (#620)
- Settings: permissions row and person page as sheets (wish 49l stages 2 and 3, #624, #627); small ingredient icons stage 1 (51b, #625); share a screenshot design (52a, #622); unchecked after adapted in every pick (#628); histamine tests (#633); salsa is tomato (#629); sausages that may have pork (#634); pickle, sesame topping and butter biscuit swaps (#635, #637, #639); tomato paste in "Verträgt nicht" (#638)
- Scanned cooked products (#641); fair step positions (#642); buttermilk and sumac swaps (#643, #644); Pack unit, nori and bouillon (#645); rye bread is not wheat (#646); native app shell with shared components (18c stages 3a and 3b, #658, #660)
- Share a screenshot from Photos (52b, #680); gold set for accuracy (#681); changelog folded (#687); enforced CSP and HSTS (#682); more ingredient icons (51c, #679)
- READMEs for ingest, e2e and the app (#694); configuration reference (#695); Program.cs split by area (#696); WCAG 2.2 in axe (#702); Swiss German complete (#703); Web Vitals in /ops/status (#704); week opens at today, one-line tour offer (#705); core jobs timed in E2E (#712)
- Take a portion out (split portion stage 2b, #711); usage counters in /ops/status (#707); homemade ingredients in the rating (stage b, #714)
- Cooking mode leaves out like the page (#733); guests can say traces (#735); the rest of the ingredient icons (51d, #730); lactose of butter doughs (#728); test days in the day check (#727); Chefkoch gaps, shown names and optional lines (#725, #721, #720); verdict mutants killed (#719); privacy pack (#718); one stylesheet (#717)
