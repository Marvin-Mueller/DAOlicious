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

As of 2026-12-08. Wishes 0a to 6b, 7a, 7·, 8a to 8c, 9a, 9b, 10d, 11a, 11b, 11c, 11d, 12a to 12h, 13a to 13e, 14a to 14d, 15a to 15d (15c stage 1), 16a to 16c, 17a, 17b, 17d, 18a, 18b, 19a to 19c, 20a to 20d, 21a to 21c, 22a, 22b, 23a, 23b, 24b, 24c, 25b, 26b (stages 1 to 3), 27b (stages 1 and 2 without the budget-aware fill), 27c, 28b, 28c, 29b, 30a, 30b, 31b, 32a, 32b, 34a, 34b, 35a, 35b, 36a to 36c, 37a, 38a, 39a, 40c, 41a, 17c, 17f (stage 1), 31c, 33b, 37b, 38b, 39b, 41b (stage 1), 18c (stage 1, shared runtime library), 42c, 43b (stages 2 and 3), 44b (stages 2 and 3), 47b (part 3), 48b (with offline moves), 48c, 48d, 48f and the design rows 24a to 29a, 31a, 33a, 40a, 42a to 46a and 48a are done, 11e is dropped (see "Done"). Wishes 7a to 10d come from Marvin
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
Wishes 49a to 49l (look and feel, Marvin 2026-12-10) come from a commercial recipe app whose
design he likes a lot, in particular its motion and its glass and transparency effects. It is
inspiration only: nothing of its brand, colours, assets or layouts is copied, and no pattern is taken one to one; each row aims for the coolest and most practical solution for our own use cases (principle 2); every row has to
fit our own design system (Fraunces and Hanken Grotesk, warm surfaces, one accent, the traffic
light as the only loud colour). 49a comes first: it revises the "Motion" and "Character" rules in
`docs/design/README.md` (today they forbid parallax and animated page changes; Marvin now wants
purposeful page motion and glass), adds glass and motion tokens with fallbacks for
`prefers-reduced-motion`, `prefers-reduced-transparency` and browsers without `backdrop-filter`,
and proves on the installed iPhone PWA that page transitions with enhanced navigation do not
flicker. Glass never sits behind verdict text without a contrast check (AA in light and dark).
Priority (Marvin, 2026-12-10): wishes 49b to 49l come before all other open wishes in this
table; they take the breadth share first, the core track keeps its share of about 70 %.
Rows without a dependency can be built in parallel. Wish 7· comes first for the rows that
add per-person options (Marvin, 2026-12-08: features are not bolted on, the app adapts).

| # | Slug | Wish | Depends on |
|---|---|---|---|
| 49b | `glass-bars` | **Glass bars**: top bar and bottom tab bar become translucent with a blurred, warm-tinted backdrop and a hairline, content scrolls visibly underneath; round icon buttons that sit on photos (back, save, more) get the same glass; on every detail page back becomes one round glass button top left (instead of the text link "‹ Rezepte"), the main tabs stay hidden there (49e); the active tab gets a soft pill behind icon and label; solid fallback | `look-feel-fit` |
| 49c | `recipe-photo-hero` | **Photo first on the recipe page**: the photo runs full width under the glass top bar and fades into the page colour, the Fraunces title sits on the fade, the verdict panel follows right below; on scroll the photo eases slightly (CSS scroll-driven animation only, no JS, off with reduced motion); without a photo a calm drawn placeholder instead of the letter tile; ingest stores a dominant colour per photo so the place is tinted before the image fades in (no layout jump) | `look-feel-fit`, `glass-bars` |
| 49d | `page-motion` | **Pages that move with you**: view transitions for in-app navigation: forward slides in from the right, back slides out, the list thumbnail grows into the recipe photo, cooking mode and sheets rise from below with a grabber and close by swiping down; only transform and opacity, durations from tokens, none with reduced motion | `look-feel-fit` |
| 49e | `recipe-section-dock` | **Jump bar on the recipe page**: two kinds of bottom bar that tell where you are: on the main places (tabs) the tab bar stays a full-width, square-edged bar flush with the bottom; on a detail page (recipe, and later other detail pages 49a names) the tab bar slides away and a floating, fully rounded glass pill appears, inset from the sides and lifted off the bottom (safe area respected), with the page's own actions: on the recipe page the verdict (dot and label), Zutaten, Schritte and Kochen; it jumps to the section and shows where you are; back stays top left; the page gets enough bottom padding that the pill never covers the last lines or chips | `look-feel-fit`, `glass-bars` |
| 49f | `calm-recipe-details` | **Tidy amounts and progress**: ingredient amounts in their own right-aligned column with tabular figures (recipe page, cooking mode, sheets), a thin progress line with "Schritt 3 von 7" in the cooking mode, swipe between steps, set a timer by dragging around its ring (a time named in the step opens it already set, with the end time "endet um 12:28"); a running timer stays visible as a small pill at the screen edge on every step and opens the large timer | |
| 49g | `soft-shapes` | **Softer, consistent shapes**: one corner system instead of today's 6/10/16: primary buttons, search field, chips and floating controls fully round (pill), photo cards and groups larger and equal, sheets with larger top corners, nested corners concentric (inner radius = outer minus padding), photos clipped by their card; one elevation scale (grouped content such as ingredients and the verdict as cards on a slightly deeper page tone, one soft shadow) and stronger weight contrast for section headings; `corner-shape: squircle` where supported, plain radius elsewhere; tokens and `/design` updated, applied across all pages in one pass; 49a fixes the values | `look-feel-fit` |
| 49h | `photo-shelves` | **Shelves with photos**: the top of the recipe tab gets a few horizontal shelves of large photo cards (fits everyone today, quick, in season, cooked lately) with a heading and chevron to the full filtered list; time and verdict sit on the photo as a glass chip with text; filter categories as photo tiles; while photos load the cards show a calm shimmer in the dominant colour from 49c, never an empty box; the plain list stays below | `look-feel-fit`, `recipe-photo-hero` |
| 49i | `recipe-more-sheet` | **Less on the page, more behind ⋯**: the round "⋯" top right on the recipe page opens a bottom sheet with a small header (photo, title, time, verdict) and one icon row per rarer action: add to cookbook, private note, print, share, share the ingredient list, edit, our version, rate; only cook, shopping list and plan stay on the page (49e); the same sheet opens from a "⋯" on recipe cards in lists; done together with `consolidate-recipe-actions` | `look-feel-fit`, `glass-bars` |
| 49j | `calm-loading` | **Loading without jumps**: where content loads, a placeholder in the shape of the final content (photo, title lines, chips) with a slow shimmer (static with reduced motion) instead of spinners or empty boxes; photos fade in once and stay cached, so going back never fades or shimmers them again; changing a filter never blanks the list or the sheet, old results stay until new ones are there; toasts can carry one action (for example "Rückgängig") and stay while a finger is on them | `look-feel-fit` |
| 49k | `filter-sheet-counts` | **Filters that show what they find**: the filter sheet shows on each chip how many recipes it leaves (with the current party's verdicts), the button says "12 Rezepte anzeigen" live, groups fold and mark when something in them is set, "Zurücksetzen" clears all; above the results a row of the active filters, each removable with ×, plus a sort choice (for example in season, quickest); on the list the filter row slides away while scrolling down and comes back on the first scroll up | `look-feel-fit` |
| 49l | `settings-as-sheets` | **Profile and settings, one pattern**: the profile page becomes a grouped list with clear section headings and an icon per row; every setting opens the same way, as a bottom sheet with centred title, × and grabber (language with a check mark, diets and traits as chips with small icons such as a crossed-out milk carton); app permissions (notifications, camera) show their state ("erlaubt", "nicht erlaubt") with the way to change it; cookbooks and collections show as cover tiles with a count and a dashed "+" tile to create one | `look-feel-fit`, `soft-shapes` |
| 18c | `native-app-core` | **App on every device**: stage 1 (shared runtime library `DAOlicious.Runtime`, ADR 0072) done in #403, stages 2 to 5 in [plans/native-app.md](../plans/native-app.md); MAUI app for iOS, iPadOS, Android and macOS with sign-in, recipe list and page, shopping trip and cooking mode, native screens; CI builds and tests in simulator and emulator, Android APK and Mac build as artifacts; no paid account needed | `native-api` |
| 18d | `native-scanner` | **Scanner in the app**: native camera barcode scanning with torch for the product scanner | `native-app-core`, `scanner-ingest` |
| 18e | `native-widgets-health` | **Widgets and health apps**: iOS widgets and Live Activity for cooking timers (Swift extensions), Android widget, diary nutrition written to Apple Health and Health Connect (replaces the shortcut of 12h) | `native-app-core` |
| 18f | `native-watch` | **Cooking mode on the Watch**: small SwiftUI companion with steps and timers, fed by the phone app | `native-app-core` |
| 18g | `native-distribution` | **On your phone**: TestFlight and Play internal testing for the household; needs Marvin's Apple developer account (99 USD per year) and Google Play (25 USD once) | `native-app-core`, Marvin |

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
| `role-amount-units` | **Amounts with their units**: the structural role divides raw numbers without units, so "7 dl Bouillon" counts 7 against "300 g Reis"; convert g, kg, ml, cl, dl, l (and spoons as small) before the relative amount, recalibrate the thresholds on golden roles from the audit lines (names, amounts and roles only), rules stamp and re-rating; accuracy audit 2026-12-10: 103 garnish lines of 100 g or 1 dl and more, 61 of them flagged, in 45 of 105 recipes | 5 | 2 | 1 | 1 | 4.5 |  |
| `role-name-matching` | **Find the line in steps and title**: step mentions and the title match the head word and compound parts, not only the full canonical name ("Bouillon" for `gemüsebouillon`, "Crevettensuppe" for `riesencrevetten`, "Lachsbrötchen" for `geräucherter lachs`, "Plätzli" for `schweinsplätzli`), reusing the matching of `heat_state._mentions`; golden roles (accuracy audit 2026-12-10) | 4 | 2 | 1 | 1 | 4.0 |  |
| `audit2-false-flags` | **False egg and mollusc flags**: "Eierschwämme" (chanterelles) lose egg and "Conchiglie" (shell pasta) molluscs through guard words, "Lebkuchengewürz" is checked for gluten against a source, "Butterguetzli" gains gluten; golden trait lines (accuracy audit 2026-12-10) | 3 | 2 | 1 | 1 | 3.5 |  |
| `kb-audit2-unknowns` | **Unknown names of the second audit**: entries with a source for the unknown and histamine-gap names of the audit: salsiz and smoked ribs (cured or smoked meat), miso, mayonnaise, mango chutney, paneer, soft cheese, raw egg white, fleur de sel, lemongrass, saffron, capers, cress, passion fruit, buckwheat flour, gingerbread spice, garam masala, coriander and fennel seed, cardamom, clove, peanut oil, pear and carrot juice, candied peel, kumquat, nori, wasabi (accuracy audit 2026-12-10) | 3 | 2 | 1 | 1 | 3.5 |  |
| `pollen-cooked-swaps` | **Cooked instead of raw**: stage 3 of [plans/pollen-food-fit.md](../plans/pollen-food-fit.md): for raw apple, carrot, celery and stone fruit the substitute is the cooked or baked form (compote, cooked carrot), closing the open substitute gaps of the pollen traits (idea from #458) | 2 | 2 | 1 | 1 | 3.0 |  |
| `diary-cofactor-hints` | **Complaints on marked days**: stage 2 of [plans/diary-cofactors.md](../plans/diary-cofactors.md): one counting hint per mark ("Beschwerden an Tagen mit Stress: 4 von 5"), the marks in the reintroduction day check, the month review line | 2 | 2 | 1 | 1 | 3.0 | `diary-cofactors` |
| `sulphite-polyol-names` | **Sulphites and polyols by name**: trait entries for sulphites by name and number (`schwefeldioxid`, `natriummetabisulfit`, E 220–228; EU allergen) and polyols for the sorbitol and FODMAP settings (`isomalt`, `maltit`, `xylit`, `lactit`, E 953, 965–967), each with a source and golden lines (idea from #480) | 2 | 2 | 1 | 1 | 3.0 |  |
| `ready-sauces-more` | **More ready-made sauces**: ajvar (paprika), harissa (chili), tzatziki (yoghurt, garlic) and similar sauces take the flags of their defining ingredients through `hidden-ingredients.json`, like pesto in #500, each with a source (idea from #500) | 2 | 2 | 1 | 1 | 3.0 |  |
| `bracket-alternatives` | **"(oder B)" in brackets**: a bracketed alternative such as "200 g Rahm (oder Milch)" is rated like "A oder B" lines since #499, so neither hides a flag (idea from #499) | 2 | 2 | 1 | 1 | 3.0 |  |
| `heated-products` | **Cooked products are cooked**: apple sauce, compote, jam, passata and tomato paste carry the heat state "heated" with a source row, so "Cooked is fine" (ADR 0071) applies to them for pollen people (idea from #482) | 2 | 2 | 1 | 1 | 3.0 |  |
| `schmand-plant-swap` | **Plant swap for Schmand**: plant cooking cream for Schmand and crème fraîche in sauces and bakes, as for sour cream, fixing `Milk` and `Lactose`, with a source (idea from #474) | 2 | 2 | 1 | 1 | 3.0 |  |
| `lemon-juice-swap` | **Acid without citrus**: a histamine-friendly swap for lemon juice in dressings and marinades now that it is flagged, only with a source (SIGHI rates the acid, not the citrus) (idea from #481) | 2 | 2 | 1 | 1 | 3.0 |  |
| `brand-words-out` | **Shop brands out of the name**: the parser drops shop and product brands from the canonical name ("Fine Food", "Betty Bossi", "Karma", "Pro Montagna", "Knorr", "Bols", "Naturaplan", "M-Classic"; brand in brackets already goes), so "Betty Bossi Pesto alla Genovese" finds pesto in the hidden-ingredient table; golden lines (accuracy audit 2026-12-10) | 2 | 2 | 1 | 1 | 3.0 |  |
| `bakery-words` | **Swiss bakery names**: Brötli, Parisette, Weggen, Guetzli, Cantuccini, Sablé, Zimtsterne and ready doughs as known lines: gluten, with milk, egg or nuts only where every usual recipe has them (else "may contain"), each with a source (accuracy audit 2026-12-10) | 2 | 2 | 1 | 1 | 3.0 |  |
| `split-portion-offer` | **One pot, two portions**: stage 2 of [plans/split-portion.md](../plans/split-portion.md) (ADR 0076): `SplitRule`, the offer in the "Why?" row and the substitute sheet, the pick in `SubstitutePickStore`, adapted view and shopping list buy both, help text, news with tour; never for allergies with traces | 4 | 2 | 2 | 1 | 2.7 | `split-portion-ingest` |
| `swap-heat-state` | **Swaps keep the heat state**: a substitute's own load takes the heat state of its line (apple sauce, cooked purées), so "Cooked is fine" applies to swaps too (idea from #502) | 1 | 2 | 1 | 1 | 2.5 |  |
| `seed-butters` | **Seed butter for nut butter**: seed butters for almond and cashew butter (`mandelbutter`, `cashewbutter`), and "Sonnenblumenkerne" in "Verträgt nicht" reaches "Sonnenblumenkernmus" through a small alias list (ideas from #475) | 1 | 2 | 1 | 1 | 2.5 |  |
| `fat-flour-aliases` | **Clarified butter and rice flour**: `Butterschmalz` → butter and `Reismehl` → rice on the histamine list once checked against the list's wording (idea from #477) | 1 | 2 | 1 | 1 | 2.5 |  |
| `species-from-tags` | **Meat kind from the portal**: the portal's category or tags ("Geflügel") as a second source for a generic cut's species, and sausages from a title that names their kind (ideas from #483) | 1 | 2 | 1 | 1 | 2.5 |  |
| `pepper-ginger-salicylate` | **Pepper and ginger, checked**: check pepper and ginger against the salicylate sources (Swain 1985, RPAH) and the histamine list's spice entries, fix what differs (idea from #481) | 1 | 2 | 1 | 1 | 2.5 |  |
| `gf-bread-fodmap-hint` | **Gluten-free bread, FODMAP note**: the gluten-free bread swap says "check the label for inulin or legume flour" for FODMAP people without blocking it as the only bread swap (idea from #502) | 1 | 2 | 1 | 1 | 2.5 |  |
| `non-food-lines` | **Skewers are not food**: non-food lines (Holzspiesschen, Zahnstocher, Backpapier, Küchenschnur) are recognised and never count as unknown, so they no longer make a recipe "Ungeprüft" (accuracy audit 2026-12-10) | 1 | 2 | 1 | 1 | 2.5 |  |
| `split-portion-ingest` | **Where a line goes in**: stage 1 of [plans/split-portion.md](../plans/split-portion.md): `split_point.py` finds the step that adds a line and whether it can be held back (`serve` or `dish`), `split` on the line, golden lines, rules stamp, contract doc; no UI | 3 | 2 | 2 | 1 | 2.3 |  |
| `reintroduce-days` | **Test one group, day by day**: stage 1 of [plans/reintroduction.md](../plans/reintroduction.md): test entry in the diary store, the pure `Reintroduction` rule, the running test in the phase card (start sheet, day strip, "Gegessen", day check, pause); reuses the "no complaints" day mark of `diary-symptom-free-days` | 3 | 2 | 2 | 1 | 2.3 | `diary-symptom-free-days` |
| `reintroduce-result` | **Test result into settings**: stage 2 of [plans/reintroduction.md](../plans/reintroduction.md): result block at the end of a test, written into the existing per-person settings only when the person confirms, finished tests list replacing the FODMAP group buttons, help text and news | 3 | 2 | 2 | 1 | 2.3 | `reintroduce-days` |
| `diary-cofactors` | **Other triggers in the diary**: stage 1 of [plans/diary-cofactors.md](../plans/diary-cofactors.md): day marks (alcohol, painkillers, exercise, period, stress, infection) in one day row, the pure rule that leaves marked days out of the hints and threshold offers, chips in the complaint sheet, "not counted" line, report, export, help, news | 3 | 2 | 2 | 1 | 2.3 | `diary-symptom-free-days` |
| `diary-symptom-free-days` | **Good days count too**: a one-tap "Heute ohne Beschwerden" per person and day in the diary (and as the question in the daily reminder of 30b when it is on), so the counting hints and the threshold offers (16b, 16c) credit a meal as "without complaints" only on a confirmed day or when a complaint entry exists that day, instead of reading a missing entry as a good day; days without any entry stay unknown; counting only, no diagnosis wording (hands-on comparison with a gut-health diary app, 2026-12-10) | 2 | 2 | 2 | 1 | 2.0 |  |
| `latex-fruit` | **Latex-fruit allergy**: banana, avocado, kiwi and chestnut as a further heat-labile trait using the heat state of `pollen-cooked-ok` (idea from #400) | 2 | 2 | 2 | 1 | 2.0 |  |
| `baked-milk-egg-fit` | **Baked milk and egg: plan**: many children (and some adults) with milk or egg allergy tolerate them well baked, following a ladder only under their allergist (iMAP milk ladder, BSACI); plan whether "Baked is fine" becomes a strictness of `Milk` and `Egg` on the heat state of ADR 0071, how the text keeps it doctor-led, and which lines count as baked (core source C2) | 2 | 2 | 1 | 2 | 2.0 |  |
| `egg-yolk-swap` | **Swap for egg yolk**: a starch-thickened plant cream for egg yolk in custards and sauces (crème pâtissière), with a source and a role exception like aquafaba (idea from #478) | 1 | 2 | 2 | 1 | 1.7 |  |
| `joined-line-swaps` | **Swap one food of a joined line**: per-food substitutes on a split line ("swap the tomatoes, keep the cucumbers") (idea from #501) | 1 | 2 | 2 | 1 | 1.7 |  |
| `unit-words-drift-test` | **Unit words in sync**: a test that compares the C# unit word list of the shopping list with `_UNIT_PATTERNS` in the ingest (idea from #329) | 1 | 0 | 1 | 0 | 1.0 |  |
| `a11y-sheets-very-large` | **Sheets at the largest text**: the large-text gate also checks the sheets of `sheets.spec.ts` at "Sehr gross" (idea from #378) | 1 | 0 | 1 | 0 | 1.0 |  |
| `trait-alternative-names` | **Alternatives named in every language**: en and es names for the plant cooking creams and the other `traits.json` alternatives, with a test like `EverySubstitution_HasEnglishAndSpanish` covering them (idea from #409) | 1 | 0 | 1 | 0 | 1.0 |  |
| `e2e-first-run-diary-pantry` | **First-run E2E for diary and "At home"**: the fresh household checks the empty diary and the empty "Zuhause" page on the phone (idea from #509) | 1 | 0 | 1 | 0 | 1.0 |  |
| `size-cap-headroom` | **Room under the size limit**: `ShoppingListPage.razor` and `ingest/daolicious_ingest/write_variant.py` sit exactly at the 450-line limit and `TraitMatcher.cs` at 445: split each along its own seams now, so the next feature does not split under pressure (architecture check 2026-12-10) | 1 | 0 | 1 | 0 | 1.0 |  |

## Ready (breadth track after Marvin's wishes, sorted by score)

Rows with an open auto PR are reserved.

| Slug | Idea | N | U | A | R | Score | Depends on |
|---|---|---|---|---|---|---|---|
| `our-version-after-cooking` | **Keep it as our version**: the cooking mode's last screen offers "save as our version" and takes the step notes over (idea from #355) | 2 | 1 | 1 | 0 | 4.0 |  |
| `restaurant-ask-next-morning` | **Tolerated it? next morning**: open restaurant orders ask "Vertragen?" on the Today card the next morning, like owed recipe answers (idea from #360) | 2 | 1 | 1 | 0 | 4.0 | `restaurant-memory` |
| `plain-substitute-texts` | **Substitutes in plain words**: plain-language versions of the substitute sheet and the cooking mode's substitute hints (#380) | 2 | 1 | 1 | 0 | 4.0 |  |
| `unknown-line-tolerated` | **Tolerated right in Why?**: "Vertrage ich" right in the unknown-line row of "Why?" (#435) | 2 | 1 | 1 | 0 | 4.0 |  |
| `substitute-feedback-in-card` | **Swap feedback in one card**: "Hat der Ersatz geklappt?" per person inside the one "Wie war's?" card instead of a second card below it (coherence check) | 2 | 1 | 1 | 0 | 4.0 |  |
| `guest-form-traces` | **Guests can say traces**: the guest form asks "traces too?" for severe allergies (#452) | 2 | 1 | 1 | 0 | 4.0 |  |
| `allergy-card-traces` | **Allergy card says traces**: the allergy card for eating out says "avoids traces too" (#452) | 2 | 1 | 1 | 0 | 4.0 |  |
| `scan-our-product` | **Scan names our product**: when a scanned product does not suit the party, the scan answer names the household's own product for that item from 11c if it suits (comparison with Yuka's better alternatives) | 2 | 1 | 1 | 0 | 4.0 |  |
| `scan-history` | **Recently checked products**: "Zuletzt geprüft" in the scan sheet: the household's recently scanned products with their current answer for "Today for", to re-check at home or for a guest without scanning again (hands-on comparison with a scanner app) | 2 | 1 | 1 | 0 | 4.0 |  |
| `split-portion-cook` | **Split portion while cooking**: stage 3 of [plans/split-portion.md](../plans/split-portion.md): step note at the split in the cooking mode, both lines in "Dafür brauchst du" and on the prepare screen; the same note for dislikes and "likes it mild" | 2 | 1 | 1 | 0 | 4.0 | `split-portion-offer` |
| `travel-words-more` | **More words in travel packs**: single tree nut kinds, pine nuts and FODMAP groups in the label word packs under the kitchen card (idea from #292) | 1 | 1 | 1 | 0 | 3.0 |  |
| `substitute-sheet-counts` | **How often it worked**: the substitute sheet shows "worked 2×, not 1×" for the household from `SubstituteExperienceStore` (idea from #341) | 1 | 1 | 1 | 0 | 3.0 |  |
| `consolidate-shopping` | **One plan for the Shopping tab**: the tab grows piece by piece (list, trip, markets and map, paid prices, receipts in #204/#220, my product, scanner, pantry "At home", now also cost per week and the freezer; the "List · At home" switch of #268 is given), and each design row picks its own place; one short plan (`docs/plans/shopping-tab.md`) with phone mock-ups decides the tab's parts (list, trip, at home) and moves markets, prices and receipts behind one "Markets and prices" page, which 11a, 11c, 13a and 20a then follow (coherence check) | 4 | 1 | 2 | 0 | 3.0 |  |
| `cook-day-in-share-print` | **Cooking day in shared list**: the "for Thursday: buy on the day or frozen" note also in the shared text and print view of the list (idea from #182) | 1 | 1 | 1 | 0 | 3.0 |  |
| `print-version-name` | **Print says which version**: the print view names the adapted version in its header ("Adapted for …") (idea from #261) | 1 | 1 | 1 | 0 | 3.0 |  |
| `mild-note-cooking-mode` | **Hot note at the step**: the "Hot for …" note also at the cooking mode step that adds the hot line (idea from #335) | 1 | 1 | 1 | 0 | 3.0 |  |
| `menu-questions-fullscreen` | **Questions full screen**: "Show full screen" for one dish's questions on the menu card, like the kitchen card (idea from #294) | 1 | 1 | 1 | 0 | 3.0 |  |
| `consolidate-week-day-actions` | **Calmer empty week**: since occasions (#351) every free day of `/woche` shows three equal links, "+ Rezept", "Anlass" and "Gäste einladen", eighteen links on an empty week; keep "+ Rezept" per day and move "Occasion" and "Invite guests" into the day's sheet (and onto a planned dish), so a day reads as one action (coherence check) | 3 | 0 | 1 | 0 | 3.0 |  |
| `friendly-amounts` | **Amounts a cook would write**: scaled down, "0.25 kg Kartoffeln" reads "250 g" and below 1 l in ml (idea from #420), odd results round to a kitchen step ("38 ml" → "40 ml"), and the substitute step note says "ein Drittel" instead of "× 0,33" (idea from #416); recipe page, cooking mode and shopping list alike (follow-up of #372, seen in the UX walkthrough) | 3 | 0 | 1 | 0 | 3.0 |  |
| `why-amount-print-cook` | **Amount in print and cooking mode**: the per-serving amount of the "Why?" line (#415) also in the print view and the cooking mode's ingredient hints (idea from #415) | 1 | 1 | 1 | 0 | 3.0 |  |
| `written-version-marks` | **Marks on written versions**: mark the taken written version's lines like the derived view and let the list follow helper ingredients (#316) | 1 | 1 | 1 | 0 | 3.0 |  |
| `pollen-season-hint` | **Pollen season hint**: a quiet "your threshold may be lower now" hint in pollen season, no verdict change (#400) | 1 | 1 | 1 | 0 | 3.0 |  |
| `e-number-in-why` | **E number in Why?**: show the printed number next to the name in the "Why?" text ("Citronensäure (E 330)") (idea from #480) | 1 | 1 | 1 | 0 | 3.0 |  |
| `not-hot-chip` | **"Not hot" filter**: a filter chip "Nicht scharf" when someone in the party likes it mild (idea from #510) | 1 | 1 | 1 | 0 | 3.0 |  |
| `reintroduce-in-report` | **Tests in the doctor report**: finished reintroduction tests in the report for the doctor (idea from #505) | 1 | 1 | 1 | 0 | 3.0 | `reintroduce-result` |
| `split-in-guest-menu` | **Split portions for guests**: the split-portion offer also in the guest menu (idea from #503) | 1 | 1 | 1 | 0 | 3.0 | `split-portion-offer` |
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
| `restaurant-diary-copy` | **Restaurant meal into the diary**: "Auch ins Tagebuch" on a restaurant visit, a free-text meal for the own diary (#381) | 2 | 0 | 1 | 0 | 2.0 |  |
| `want-to-cook` | **Want to cook**: a "Noch kochen" mark next to the heart, its own filter, and "Fill the week" and "Surprise me" try those first (comparison with Chefkoch's and KptnCook's "want to cook" lists) | 2 | 0 | 1 | 0 | 2.0 |  |
| `list-add-by-voice` | **Add by Siri**: an iPhone Shortcut "Add to DAOlicious" for Siri that puts spoken items on the shopping list with the extension-style token, set up from the share guide (comparison with Bring!'s Siri support) | 2 | 0 | 1 | 0 | 2.0 |  |
| `diary-stool-form` | **Stool form in the diary**: an optional stool form (seven drawn shapes after the Bristol scale, neutral words) in the complaint sheet when "Bauchweh, Durchfall" is picked, counted in the doctor report (hands-on comparison with a gut-health diary app) | 2 | 0 | 1 | 0 | 2.0 |  |
| `timer-pill-everywhere` | **Timer pill on every page**: a running cooking timer stays visible as the small pill of 49f on every page of the app, not only in the cooking mode, and opens the large timer (hands-on comparison with a recipe app) | 2 | 0 | 1 | 0 | 2.0 | `calm-recipe-details` |
| `diary-reminder-kind` | **Daily "no complaints?" push**: reminder kind "diary": the daily push asks "Heute ohne Beschwerden?" and opens the diary at today's day row (idea from #513) | 2 | 0 | 1 | 0 | 2.0 | `diary-symptom-free-days` |
| `pantry-offline` | **"At home" offline**: pantry changes (item sheet, used up, cooked sheet) go through the outbox with explicit states (ADR 0017), so "At home" works in the cellar (idea from #324) | 3 | 0 | 2 | 0 | 1.5 |  |
| `card-languages-more` | **More kitchen card languages**: reviewed Greek, Turkish and Thai cards, the gate for more travel cuisines (idea from #276) | 2 | 1 | 2 | 1 | 1.3 |  |
| `course-path-fodmap` | **Low-FODMAP starter path**: a second course path linked from the FODMAP phase in the diary (idea from #344) | 2 | 1 | 2 | 1 | 1.3 | `course-paths` |
| `check-amount` | **Up to how much**: "Check an ingredient" says up to which amount per serving it is fine for the person, like the serving-size lights of the Monash FODMAP app (comparison) | 2 | 1 | 2 | 1 | 1.3 |  |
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
| `runtime-namespace` | **Runtime types in their own namespace**: rename the namespace of the types moved into `DAOlicious.Runtime` (#403) from `DAOlicious.Data` to `DAOlicious.Runtime`, mechanical, when few PRs are open (idea from #403) | 1 | 0 | 1 | 0 | 1.0 |  |
| `restaurant-dish-suggestions` | **Dishes from the menu**: the visit sheet offers the linked menu's dish names (#381) | 1 | 0 | 1 | 0 | 1.0 |  |
| `budget-fill-anyway` | **Fill anyway on a budget**: "Fill the rest anyway" in the budget notice, prefer dishes that share packs (#374) | 1 | 0 | 1 | 0 | 1.0 |  |
| `step-photo-from-page` | **Step photo from the page**: "Foto zu diesem Schritt" also on the recipe page's step list (#376) | 1 | 0 | 1 | 0 | 1.0 |  |
| `read-timer-end` | **Timer end read aloud**: read the timer's end aloud when read-aloud is on (#379) | 1 | 0 | 1 | 0 | 1.0 |  |
| `help-display-entry` | **Help for display**: a help entry "Darstellung" for theme, accent, text size and texts (#378) | 1 | 0 | 1 | 0 | 1.0 |  |
| `guests-hint-week` | **Guests on the week card**: a small "with guests" hint on a dish card in `/woche` (#392) | 1 | 0 | 1 | 0 | 1.0 |  |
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
| `label-photo-nutrition` | **Nutrition from the label photo**: the label photo also reads per-100 g nutrition values (#465) | 1 | 0 | 1 | 1 | 0.5 |  |

## Parked breadth ideas

New breadth ideas wait here while the core track is not healthy (idea-finder.md section 4);
they move to "Ready" once it is. One line each: `slug`: title and source.

- None right now (all moved to "Ready" on 2026-12-10, when the core track became healthy).

## Recent idea runs

| Date | Source | New entries |
|---|---|---|
| 2026-12-10 | Core source C1 (accuracy audit) with the architecture check, 15:50 UTC: 105 new recipes from Fooby and Betty Bossi (Swissmilk blocked, Chefkoch 403), notes in [accuracy-audits.md](../knowledge-base/accuracy-audits.md): coverage much better (115 gap lines of 1193), but the first role count shows 103 garnish lines of 100 g or 1 dl and more (61 flagged, 45 recipes rated too mildly: the relative amount ignores units, steps and title match only the full name), two false flags (egg in chanterelles, molluscs in shell pasta), brands in names; architecture check (last 2026-12-07): stores all in `DataFiles` (a test guards it), nothing expensive on the runtime path (measured histamine comes from the flags), no new anonymous endpoint, the known Sqlite exception still open (manual row), three files at or near the 450-line cap (`size-cap-headroom`); ideas for later from #474–#516 (skipped: printed vague-amount words drift, the runtime does not mirror them; a `unit` field for measured drinks, #516 still open; «…» for de-CH, too small; health data read back, native only; combined and reminded reintroduction tests, after stage 2); 28 wish, core and Ready rows to Done, build stages of split portion, reintroduction and diary cofactors added; core track healthy again (34 free rows, audit today), so all 30 parked breadth ideas and 8 new breadth ideas went to Ready. Coherence check not done today (first run of the day was this one, it ran the audit instead; next run does it); duplication sweep not due; next source 1 (feature map gaps) | 38 |
| 2026-12-10 | Hands-on test of three apps on Marvin's iPhone (manual thread, asked by Marvin): a recipe app fully (recipe, steps with step ingredients and inline timers, timer sheet and pill, intolerance filters, week plan start, recipe chat), a product scanner and a gut-health diary app only up to their gates (account; diagnosis and access code), the rest from their store pages; almost everything exists or is a wish (49f, `scan-our-product`, `reintroduce-fit`, `diary-cofactors-fit`); new: confirmed good days in the diary (core), stool form, scan history and the timer pill on every page (parked, core track not healthy); a recipe chat at runtime rejected | 4 |
| 2026-12-10 | Comparison with recipe, planner, shopping and intolerance apps (manual thread, asked by Marvin; web search: Chefkoch, KptnCook, Samsung Food, Mealime, Bring!, Yuka, Cara Care, Forks in Common, Larder, Safe Plate, RecallSwiss; Migusto in its own thread): almost every common feature exists or is a wish; new: split portions in a shared meal and diary cofactors (core), want-to-cook, scan answer with our product and Siri via Shortcut (parked, core track not healthy); recall alerts rejected (no machine-readable source) | 5 |
| 2026-12-09 | Core source C4 (uncertainty and transparency) with a light coherence check, 15:50 UTC: read `knowledgeCoverage` on the live app for the first time (13 recipes, 134 lines: 24 unknown, 44 histamine gaps, no Green recipe with a gap): most histamine gaps are staples the SIGHI cache files under another name (`knoblauchzehe`, `mehl`, `bandnudeln`, `milch`, meat cuts, oils), the rest are missing from the 240-entry leaflet itself (onion, carrot, herbs, spices; under "Needs Marvin"); "Salz und Pfeffer" lines are one unknown name; `unknown-lines-verdict` now also depends on the two knowledge rows, its gate does not hold yet; coherence check after 16 feature PRs since 12:50, on the live app (demo household, phone: recipes, today card, week, shopping, at home, diary, settings): no new overlap, `consolidate-week-day-actions` still applies; README not checked (no new page); ideas for later from #441–#467 (skipped: `alternativesOf` audit, pick from the cooking mode, restore count, meal time from the slot, closing time per stop, maps mode, thaw tap on the card, too small; SIGHI additives, wait for the full list; Open Food Facts upload, account); C1 still blocked (issue #398), 4 breadth ideas parked; 13 core rows, 2 Ready rows and wish 43b··· to Done. Architecture check due from 2026-12-10, duplication sweep not due; next source 1 (feature map gaps) | 7 |
| 2026-12-09 | Comparison with FODMAP and histamine apps with a coherence check, 12:50 UTC (web search: Monash FODMAP, Histamine Tracker, Food Intolerances, Low Histamine Diet, Lunchly: lists, scanner, diary and combined intolerances exist; new: a guided reintroduction per group (`reintroduce-fit`, core) and serving-size answers in "Check an ingredient" (parked); coherence check after 13 feature PRs since 09:50 (demo data, phone and desktop, recipe list, recipe page, shopping, week, diary: the substitute question still sits as a second card under "Wie war's?" (parked as a breadth idea), `consolidate-recipe-actions`, `consolidate-week-day-actions` and `diary-empty-hints` still apply); README checked: "Every verdict explains itself" now names unknown lines (#435), images not regenerated (no visual change worth new images); ideas for later from #433–#451 (skipped: histamine phase reminder, no source yet; lactose-free mozzarella, needs product entries first; jackfruit and pea protein, no trait entries yet; refined nut oils switch, no household asked; sending label lists to Open Food Facts, account and write API, not now); C1 still blocked (issue #398), so the core track stays not healthy, 5 breadth ideas parked; stage `unknown-lines-coverage` added (it was missing), 9 core rows and wishes 43b··, 44b··, 47b··, 48b·, 48c to Done, stage 43b··· added. Architecture check due from 2026-12-10, duplication sweep not due; next core source C4 (uncertainty and transparency) | 11 |
| 2026-12-09 | Core source C3 (substitute quality), 09:50 UTC: walked `substitutions.json` (41 entries) and the 182 alternatives in `traits.json`: fixes and carried traits look right (oat drink and cooking creams bring gluten, Knollensellerie celery, soy sauce soy through the lookup), ratios only where sourced; gaps: no substitute at all for egg, nuts, sesame, soy sauce, yoghurt, quark, cream cheese or cheese for a milk allergy, and the histamine side has swaps only for wine, sour cream and tomato; household learning not checked (demo data has none); coherence check skipped although 10 feature PRs merged since 06:50: none adds a page, tab, sheet or settings section and six only touch the knowledge base, so the next run does it; README not checked; ideas for later from #418–#432 already rows or skipped (none new); C1 still blocked (issue #398), so the core track stays not healthy and no breadth idea entered; 7 core rows, 3 Ready rows and wish 47b· to Done, wish stage 47b·· (`restock-offline`) added. Architecture check due from 2026-12-10, duplication sweep not due; source 3 (comparison) next | 6 |
| 2026-12-09 | UX walkthrough with a coherence check, 06:50 UTC (16 feature PRs since 03:50; demo data, phone and desktop, recipe page, week, shopping, markets, at home, diary, eating out, settings: scaled-down amounts read "0.25 kg" and "38 ml" (`friendly-amounts`), 14 German texts use «…» instead of „…“ (added to `glossary-check`), own shops sit calmly under the market search; no new overlap, open rows `consolidate-recipe-feedback` (#421), `consolidate-week-day-actions`, `diary-empty-hints` and `consolidate-recipe-actions` still apply; README not changed, its feature list already names our version, own shops and the market per line); ideas for later from #403–#421 (skipped: restock line in the digest, part of 30b; "only my part" and owner on headings, part of 42b; keep as our version after cooking, already a row); core track still not healthy (C1 blocked, issue #398), 4 breadth ideas parked; 9 core rows, one Ready row and wishes 18c stage 1, 42c, 43b·, 44b·, 48b, 48f to Done, stages 43b··, 44b·· and 48b· added. Architecture check due from 2026-12-10, duplication sweep not due; next core source C3 (substitute quality) | 15 |
| 2026-12-09 | Core source C2 (missing intolerances), 03:50 UTC: C1 still blocked (recipe portals unreachable from the cloud, issue #398), so C2: histamine liberators and DAO blockers are already SIGHI mechanisms, sulphites an EU allergen; new: alpha-gal (red meat after a tick bite) and baked milk and egg on the pollen heat state (web search: Hautarzt 2022, iMAP ladder, BSACI); coherence check, first of the day (13 PRs since 22:00; demo data, phone and desktop, recipes, recipe page, week, shopping, eating out, settings: no new overlap; the recipe page still shows two feedback cards and the empty week three links, both rows open; the kg bug of #372 visible on the potato mash); README checked: allergy card name (#391) and restock line (#384), images not regenerated (no visual change worth new images); issue #372 as urgent top row of Ready; ideas for later from #316–#402 (skipped: ops capacity issue, private repo; restock line in the digest, part of 30b; vote swap from the recipe page, too small; `neutral.json`, part of `unknown-lines`; written versions translated, after ADR 0008 step 2); core track not healthy yet (no C1 audit in 14 days), 11 breadth ideas parked; 14 wish rows and 10 core rows to Done, stages 43b·, 44b·, 47b· and pollen stages 1–2 added. Architecture check due from 2026-12-10, duplication sweep not due; source 2 (UX walkthrough) next | 18 |
| 2026-12-08 | Feature map gaps with a coherence check, 22:00 UTC (13 PRs since 12:50, occasions and course paths new; demo data, phone and desktop, recipes, week, shopping, diary, settings, help: occasions made the empty week's day row three equal links, `consolidate-week-day-actions` reworded and raised; diary double empty state and settings order still open; knowledge stays in help by ADR 0041); feature map: planned rows for wishes 42 to 48 added; README checked: vote on tonight's dish and the course path added, images not regenerated (no visual change in walked pages); ideas for later from #325–#367 (skipped: timeline print and line focus, too little benefit; calcium row and the avoid-for-good comparison, part of 44b; guest ticking link and live line claims, security change and no demand; map point for restaurants, [plans/restaurant-memory.md](../plans/restaurant-memory.md)); wishes 17f and 41b split into their next stages, 13 wish rows and one Ready row to Done. Architecture check due from 2026-12-10, duplication sweep not due; source 2 (UX walkthrough) next | 9 |
| 2026-12-08 | Principles and quality with a coherence check, 12:50 UTC (about 30 feature PRs since 10:45; demo data, phone and desktop, recipes, recipe page, week, shopping, at home, markets, diary, eating out, settings: two feedback cards after cooking (`consolidate-recipe-feedback`), seven "Invite guests" links on an empty week, diary report and monthly review shown before any entry; settings order and "How we rate" already rows; axe gate misses "At home" and the guest pages); README not changed (feature list still matches, no visual change in walked pages worth new images); ideas for later from #284–#348 (skipped: keeping the plate photo and remembering the report choice, rejected in [features/plate-photo.md](../features/plate-photo.md) and the care-share design; `?since` 304 for the app API, no native client yet; drinks for the guest menu and weekend lunch votes, too vague or too small; step thumbnails in print, too little benefit; a golden test over real stored recipes, real data stays out of CI; import jobs per household, part of 17c #325); 31 wish rows and one Ready row to Done. Architecture check due from 2026-12-10, duplication sweep not due; source 5 skipped until then, so source 1 (feature map gaps) next | 23 |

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
- `coverage-in-c4`: `idea-finder.md` C4 (and C1 while it is blocked) should name `knowledgeCoverage.top_gaps` of `/ops/status` as the work list for knowledge-base rows (idea from #467; the playbook is protected).
- `triage-wish-done-any-time`: `scripts/auto-triage.py` should treat a wish row as done when any merged PR ever had its branch, not only within 7 days and the last 100 closed PRs (it listed wishes merged days ago, e.g. 17e, 26b···, 40b, 42b; idea from #506; the triage is protected).

## Needs Marvin

- 2026-12-08 · **Ask the chains for product data**: once the app is public, ask Migros and Coop for access to their product data (the only way per `docs/product/shop-sites-research.md`); the request goes out under Marvin's name (idea from #206).
- 2026-12-08 · **Apple developer account**: needed only when the native app should run on Marvin's iPhone through TestFlight (wish 18g; 99 USD per year; Google Play 25 USD once for the store). Marvin decided 2026-12-08: later; 18a–18f run without it.

## Done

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
- Reminders that save food: one opt-in push a day with the today card's thaw and buy-fresh lines, VAPID key created by the deploy as a Fly secret, wake-up workflow every 30 minutes (wish 30b, Marvin's go-ahead 2026-12-09)
- Unknown lines shown as "Ungeprüft" instead of Green (Marvin 2026-12-09, ADR 0074)
- Accuracy audit 1 follow-ups: "A oder B" lines, sauces with histamine, staple and top unknown names on the histamine list, split "Salz und Pfeffer", E numbers, full and German 2024 SIGHI lists, measured histamine under Why? (#477, #480, #481, #487, #499–#501, #504)
- Swaps: plant raw dairy toppings, seed toppings, aquafaba, nickel and salicylate swaps, swap families checked for FODMAP (#474, #475, #478, #479, #502); meat kind from the title (#483); "Cooked is fine" for pollen (#482)
- Plans: one pot, two portions (ADR 0076, #503), test one group at a time (#505), other triggers in the diary (#508), motion and glass (wish 49a, ADR 0077, #506)
- Similar, and it fits (wish 50, #496); same word checked (#476); first-run E2E for plan and list (#509); opened too long, too long in the freezer, why articles everywhere, "hot" in the list (#468–#470, #510)
