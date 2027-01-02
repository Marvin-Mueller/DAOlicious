# Product picture and feature map

Compass for further development. Deliberately dropped things are in
[`rejected.md`](rejected.md). The developer agent looks for new features here first
(see `docs/automation/developer.md`, step 4a). Upkeep: update the status after every
merge, add new ideas as a line.

## Target picture

DAOlicious is the recipe collection for a household with food intolerances, allergies
and diets, rated per person (it started with histamine and lactose). You should see **on the phone, in seconds** what you can cook today, why a
recipe is yellow or red and what to replace, and keep your own collection as easily as in
a normal recipe app.

**From A to Z, but guided.** In the long run DAOlicious should cover cooking for
households with different intolerances and tastes from the idea to the plate: find,
plan, shop, cook, remember. At the same time the app stays very intuitive, beautiful and
clear: you find your way at once or are guided through the steps. Breadth must never
turn into clutter.

## Users

- **Two people** with fixed, different intolerances (profiles), sometimes guests. You
  pick "Today for" who is eating; groups such as "Household" with a default. Private for
  now, public later.
- Used mainly **on mobile** (shopping, cooking in the kitchen), import also on the
  desktop via the browser extension (Chefkoch and Swiss portals).

## Guardrails for features

- Architecture split from `CLAUDE.md`: expensive things (scraping, parsing, LLM) only in
  ingest, runtime only reads. Edited recipes go through ingest again, they are not rated
  at runtime.
- Every traffic light keeps its reasons (`FlaggedIngredient`), no medical promise.
- No running costs, new accounts or secrets without the maintainer (then under "Needs the maintainer" in
  `docs/automation/ideas.md`).

### Guiding principle: breadth with guidance (decided 2026-12-07)

- Every page has **one main task**; rare functions sit one level deeper, not in the
  first view.
- New functions attach to the **flow** (recipe → shopping → cooking), not as another menu
  item next to it. Same terms everywhere.
- Sensible defaults instead of settings; show advanced things only on request.
- **Fit instead of bolt-on** (decided 2026-12-08): every feature starts with a fit check
  (navigation, concepts, design system, architecture; `developer-build.md` section 4b) and adapts
  the app where it does not fit; the reviewer blocks bolt-ons. The idea agent checks the
  whole app's coherence daily and as areas pile up, and proposes consolidations
  (`idea-finder.md`, source "Coherence check").

## Feature map

Status: ✅ done · 🟡 partial · ⬜ missing. **M** = the maintainer's wish (takes priority over all
other gaps).

### Recipe management
| Feature | Status | Note |
|---|---|---|
| Add a recipe: the round button opens the camera; paste a link, text or picture (shown before it is added), choose a photo or PDF, or write it by hand. The recipe takes shape while it is added; going on takes it along on the round button. The check runs over the foods visibly; a certain reading is stored at once with undo, otherwise only the unclear lines are asked | ✅ | `/scan`, `ScanEntry`, link preview `peek.py`, ADR 0095; shared links and refused uploads land on `/import` with the same entry |
| Import by Chefkoch URL, in the background with progress | ✅ | `/import` |
| Re-rate automatically after updates | ✅ | at startup, only outdated rows, without reloading (ADR 0019) |
| **Edit** a recipe (title, ingredients, steps, times) | ✅ | `/recipe/<id>/edit`, draft with recipe id → ingest re-rates, origin `edited` |
| **Delete** a recipe | ✅ | with "Undo", final after 7 days including image and photos (ADR 0013) |
| Create your own recipes by hand (no source) | ✅ | #71; times and servings fields (#116) |
| Import any recipe page by link (schema.org/Recipe) | ✅ M | robots.txt is checked |
| Import by **photo, camera or PDF** (handwritten/printed), with a review page | ✅ M | Claude reads it, ADR 0011 |
| Recipes **from a cookbook**: book, author and page instead of a link | ✅ | "Aus einem Buch?" on the draft check and edit page, line on the recipe page, print foot, share text without the method; household knowledge in `recipe-extras.json` (wish 40b, [features/cookbook-pages.md](../features/cookbook-pages.md)) |
| **New finds**: the app looks for recipes at night and shows up to three that suit everyone | ✅ M | recipe list, title, source and verdict only, a tap imports; Fooby, and Migusto and Swissmilk while the app stays private ([features/discover.md](../features/discover.md), ADR 0094) |
| **A recipe by its name**: type "Lasagne" and pick a real recipe from the web | ✅ S | photo cards in the recipe search, below the own hits or first when there are none; no time or traffic light before the import, a tap imports; names from Fooby's sitemap, searched locally ([features/discover.md](../features/discover.md), ADR 0094) |
| **Learned taste**: each person's taste from stars, heart, repeats and votes orders what suits equally well | ✅ | orders the vote's candidates, new finds, the week, the idea on "Today" and the recipe list with its search; a small sign says why a dish is offered for a day; shown per person as ingredient pictures, a tap takes one back ([features/learned-taste.md](../features/learned-taste.md)) |
| Import from **Instagram/TikTok** (post caption) and pasted text | ✅ M | TikTok via oEmbed; Instagram via screenshots of the caption (its oEmbed has none); shared text; no scraping |
| **Share → DAOlicious** from other apps | ✅ M | Android: installed app as share target; iPhone via copied link or Shortcut. Illustrated setup guide per phone at `/guide/share` (import page, "Help and tours") |
| Share screenshots and photos from the iPhone's Photos app to the photo import (Shortcut "Bild an DAOlicious" with a personal share key) | ✅ M | wish 52, ADR 0081: key on the person page and in the guide at `/guide/share`, `POST /share/image` (30 drafts per key and day); [plans/share-image-shortcut.md](../plans/share-image-shortcut.md) keeps the open iPhone check (several images in one request or one per request) |

### Media and notes
| Feature | Status | Note |
|---|---|---|
| Recipe image from the source | ✅ | `data/recipe-images` |
| Upload your own **photos** | ✅ | resized to 1600 px in the browser, max. 12 per recipe, 300 MB in total (ADR 0012); one can be the recipe picture (list, shelves, hero), a strip in "Mehr zum Rezept" opens a full-screen viewer, a photo can belong to a step, "Foto vom fertigen Gericht" at the end of cooking ([features/own-photos.md](../features/own-photos.md)) |
| **Person and voice** of a recipe | ✅ | who it comes from, with name and photo, on any recipe; optional recording or audio file of them telling it, played on the recipe page, stays in the household and is in every backup ([features/family-voices.md](../features/family-voices.md)) |
| **Tell a recipe** ("Erzählen" beside "Selbst schreiben") | ✅ | someone tells it, the device writes it down itself (or the person types along), Claude sorts the words into a draft; on the check page the recording is kept or deleted ([features/family-voices.md](../features/family-voices.md)) |
| Link **videos** | ✅ | link; YouTube (nocookie) and Vimeo (dnt) embedded, only after a tap |
| **Notes** per recipe | ✅ | one note per household, searchable (ADR 0012) |
| "Tolerated it?" per person | ✅ | recipe page, per person, stored in `recipe-extras.json` (no effect on the verdict); on the recipe list as markers per person and filter "Tolerated by everyone"; the person page points out ingredients that keep coming back in "No" recipes ("What didn't agree with you?") |
| Stars per person ("How was it?") | ✅ | one to five stars per person next to "Tolerated it?" on the recipe page, words say "cook again?", sort "Most stars" (everyone 4 or 5 first); taste only, never the traffic light ([features/rating.md](../features/rating.md)) |

### Rating and transparency
| Feature | Status | Note |
|---|---|---|
| Traffic light with reasons ("Why yellow?") | ✅ | |
| Say what we do not know: lines on none of our lists named in "Why?", never silently Green | ✅ | [features/unknown-lines.md](../features/unknown-lines.md), ADR 0070, ADR 0074; gap flags (flags version 7, #435), coverage count on `/ops/status` (#467), a recipe with an unchecked line is yellow "Ungeprüft" with the line named (decided 2026-12-09) |
| Substitutes per ingredient | ✅ | |
| Adapted recipe: "Original · Adapted" switch, substitutes in the lines (amount × ratio) and next to the original in the steps | ✅ M | recipe page, print, cooking mode and share text; the list buys the substitute in its amount (15d); ADR 0034 |
| Written variant where a substitute cooks differently (steps, amounts, times), written by itself | ✅ M | written when "Adapted" is first opened (with a Claude key), shown right away with reasons, can be dropped; recipe page, print, cooking mode and share text show the taken version; German text only; ADR 0034 addendum, [features/written-version.md](../features/written-version.md) |
| Cooking context (frying vs. dough) | ✅ | |
| Substitutes that worked for us: "Did the substitute work?" inside the "How was it?" card, the household's answers put working substitutes first | ✅ M | recipe page and cooking mode; only reorders, never the traffic light; `substitute-experience.json`, [features/substitutes.md](../features/substitutes.md) |
| Rating per person (profiles) | ✅ | `/profile` |
| "Today for": combine people freely, groups with a default | ✅ M | chips above the list, ADR 0006 |
| Diet (vegetarian, vegan, pescatarian) and allergies (14 EU allergens, pork, alcohol) per person | ✅ M | rating and setting per person; insects, carmine (E 120) and shellac (E 904) count for every meat-free diet, beeswax (E 901) for vegans; ADR 0007 |
| Fructose and sorbitol | ✅ M | food traits like the allergens, chips under "Allergies and more"; "small amounts are fine" per person (ADR 0028), also for fructans; a shared note under the fructan, GOS and polyol chips says the published FODMAP tables disagree, and so does "why?" on those flags |
| Single tree nuts (almond, hazelnut, … under "nuts") | ✅ M | sub-traits like pork under meat, chips under "More" |
| Pine nuts (seeds, not under "nuts") | ✅ M | own trait in "Other", hint that "nuts" does not cover them, pesto "check the label", sunflower seeds as substitute |
| Wheat allergy (apart from gluten) | ✅ M | own trait in "Other" with a hint that it is not coeliac disease; wheat and its kinds (spelt, einkorn, emmer, kamut) and gluten-free wheat starch flagged, rye, barley and oats not; rye bread "check the label"; gluten-free swaps solve it, maize starch for wheat starch |
| Rye (apart from gluten) | ✅ M | own trait in "Other", for an allergy or an intolerance to rye alone; rye flour, rye bread, mixed bread and pumpernickel flagged, other bread, rolls, muesli and gingerbread "check the label"; swaps: spelt flour, bread or rolls without rye; label traces and allergy card name it |
| Buckwheat (gluten-free, no EU label allergen) | ✅ M | own trait in "Other", hint that labels need not warn about traces; galettes and blinis "check the label"; millet, white rice, rice flour and rice noodles as substitutes |
| Red meat allergy (alpha-gal: mammal meat, offal, gelatine) | ✅ M | own trait in "Other" (`MeatKinds`: pork is mammal meat, meat without a species "depends on the product"), poultry mince as substitute for mince, dairy not flagged (hint, article `alpha-gal`) |
| Pollen allergy (birch, grass, mugwort, ragweed pollen food syndrome) | ✅ | [features/pollen-food-fit.md](../features/pollen-food-fit.md) (ADR 0071): family "kind unknown" with four kinds in "Other", only foods every source lists, celery/hazelnut/peanut bring their kind (`PollenKinds`), a substitute takes the cross-reaction away, article `pollen`; per-person "cooked is fine" switch, heat state per line at ingest (`heat_state.py`, flags version 8), unknown counts as raw; the cooked form of raw fruit as a noticeable substitute for who takes it cooked |
| Baked milk and egg for a diagnosed allergy ("baked is fine" per person, only with the practice's go-ahead) | ⬜ | plan [plans/baked-milk-egg.md](../plans/baked-milk-egg.md): a stricter fact than the heat state (oven, time, wheat dough, amount per portion), measured before anything is visible |
| LTP allergy (peach type: rose family fruit, tomato, hazelnut, walnut, almond, peanut) | ✅ M | own trait `LtpFoods` in "Other", its nuts through `TraitFamilies`; heat stable, so no "cooked is fine"; jam, fruit juice, muesli and barbecue sauce "check the label"; article `ltp-allergy` |
| Latex allergy (latex-fruit syndrome: banana, avocado, kiwi, chestnut) | ✅ M | own trait `LatexFruits` in "Other" with a hint that names the four foods; raw and cooked count alike; muesli, dried fruit, juice, smoothie and sushi "check the label"; berries as substitute for banana and kiwi; article `latex-fruits` |
| Legumes | ✅ M | trait under "More"; avoiding legumes also avoids soy, peanut and lupin (`TraitFamilies`); peas, lentils, chickpeas, beans and fenugreek can be picked one by one below it (`LegumeKinds`), "legumes" without a name may be any pulse |
| Nightshades (tomato, potato, pepper, aubergine, chilli) | ✅ M | avoidable trait under "More" (wish 10b, #201); noticeable swaps for tomato sauce, potato, aubergine |
| Salicylates (foods high in every source) | ✅ M | trait under "More"; "why?" and a note under the chip say the data is less certain than SIGHI (wish 9a, #198) |
| Pollen allergy and raw fruit: birch, grass, mugwort and ragweed cross-reactions, "cooked is fine" per person | ✅ M | all three stages live ([features/pollen-food-fit.md](../features/pollen-food-fit.md), ADR 0071, #400, `pollen-cooked-swaps`): stewed fruit instead of raw for people who take it cooked |
| Homemade ingredients: a household's own stock, pesto or dough stands in for the bought one in every recipe and carries its rating | 🟡 M | [plans/base-recipes-fit.md](../plans/base-recipes-fit.md), ADR 0073: rating through links, "Selbst gemacht für …" on the recipe page and the substitute sheet's "Selbst gemacht" live; shopping and cooking mode next |
| One pot, two portions: when only some of the party avoid (or dislike) a late, non-defining line, take their portion out before it goes in | ✅ | [features/split-portion.md](../features/split-portion.md), ADR 0076: split point at ingest, offer in the "Why?" sheet and under the taste notes, kept per recipe; ingredient list, shopping list, cooking mode and used-up sheet follow |
| Grouped allergy picker with search | ✅ M | groups and six common chips on the person page (wish 10d, #221) |
| A new person from one sentence or a photo of an allergy card, every setting confirmed one by one | ✅ | read on the own server first, only open sentences and the photo go to the model, on a tap ([features/person-in-own-words.md](../features/person-in-own-words.md)); not in the native app yet |
| Product scanner (barcode in the shop, answer per person) | ✅ M | design ADR 0032 (#217), products from Open Food Facts at import (13b, #235), camera sheet (13c, #240), small amounts late on the label (13d, #252), scan to tick off and keep as our product (13e, #254), avoid traces too per allergen, wheat, buckwheat and pine nuts when the label names them, factory notes read as traces, gluten traces flagged as possibly wheat unless the label names rye, barley or oats (ADR 0032 item 6), label photo when Open Food Facts has no German list (`scanner-label-photo`, #450) |
| Add guests quickly (just for today) | ✅ | guest count (− / +) under "Today for", counts for amounts only; someone with an intolerance via "+ Person", who then eats along today |
| Guests fill in themselves (invite link per meal, deleted the day after) | ✅ M | "Invite guests" on a week-plan day, guest form without account, guest joins the dishes of that meal; [features/guests.md](../features/guests.md); "Suggest a menu for everyone" in the guest strip plans a starter, main and dessert Green or Yellow for the whole table (21c) |
| Occasions with a prep timeline (Christmas at 18:30: courses, what starts when, the day before) | ✅ M | "Anlass" on a week-plan day names a meal with a serving time, its dishes show their course, "Ablauf" counts back from stored times and lists "Zeit fehlt"; [features/occasions.md](../features/occasions.md), wish 33b; a year ahead, the Today card and moving dishes ahead under the storage rules come later |
| Culinary journey: a dish from another country each week, a world map that fills with what the household cooked | ✅ | row in the week plan, `/journey`; 52 own recipes, one per country, rated like any other ([features/journey.md](../features/journey.md)) |
| Print a menu: overview by day, a sheet per recipe with substitutes in place, shopping list; an occasion as a menu card; five looks, the fitting one preselected, or one of your own from a short description; keep a menu under a name and plan it again | ✅ | printer button of `/week` and "Menu card" on an occasion open `/week/menu`; [features/menu-booklet.md](../features/menu-booklet.md) |
| Print a cookbook: the favourites with cover, contents by category and a sheet per recipe; for the household with substitutes, notes and own photos, or to give away without anything about its health and with a QR code instead of other people's steps | ✅ | the card with the book's name at the top of the recipe list (as soon as there is a favourite) opens `/cookbook`; [features/printed-cookbook.md](../features/printed-cookbook.md) |
| Design the cookbook or a menu with one sentence: title, look, for the cookbook also dedication, cover and recipes; then change it the same way or take it back | ✅ | the field below the first sheet on `/cookbook` and `/week/menu` (with a Claude key); [features/printed-cookbook.md](../features/printed-cookbook.md) |
| Order the cookbook as a bound book: a finished PDF with bleed and page numbers, and printers in Switzerland or Germany with price and link; the household orders there itself | ✅ | "Order as a book" on `/cookbook` opens `/cookbook/order`; [ADR 0100](../adr/0100-the-server-lays-out-the-book.md) |
| "Today for" shows the household only, everyone else behind "More" | ✅ | default group = household |
| **Tastes** per person (doesn't like olives) | ✅ M | dislikes in the profile, note on the recipe page (ADR 0006); note per row on the list and filter "Everyone likes it" (#35) |
| "Likes it mild" per person: hot lines (chili, wasabi, horseradish, hot sauces) stamped at ingest, a quiet "Hot for Mia" note on the recipe page; on by default for 1 to 6 years | ✅ | `kids-mild`, wish 26b stage 3 ([features/kids.md](../features/kids.md) point 4) |
| Override your own tolerance per ingredient ("I do tolerate it") | ✅ | per person "tolerates anyway" / "does not tolerate" in the settings; runtime compares names with flags and recipe lines (#70) |
| **Food and symptom diary** per person (meals, complaints, hints, report for the doctor, elimination phases) | ✅ M | `/diary` (row and "How are you?" on the start page), ADR 0025; hints only, never a diagnosis; stages 1–4 built (#105, #113); nutrition per meal, day total and report averages (`nutrition-diary`, wish 12f), CSV export per meal and per day from the report (`nutrition-export`, wish 12g); the person chooses the report's parts, notes off by default, and the document ends with a line naming date, person, period and parts (`care-share`, wish 29b, [features/doctor-report.md](../features/doctor-report.md)); offers to count small amounts of an avoided trait as fine from the counts (wish 16b, [features/personal-thresholds.md](../features/personal-thresholds.md)), and single ingredients up to an amount per serving ("tolerates up to X g", wish 16c); meals to Apple Health on iPhone/iPad through a one-time Shortcut (`apple-health-shortcut`, wish 12h), from the native app straight to Apple Health or Health Connect (18e-4); monthly review card per person with plain counts and a share image without health data (`month-review`, wish 32b, [features/monthly-review.md](../features/monthly-review.md)); the meal sheet offers today's planned and cooked dishes first and matches a plate photo against the household's own recipes (`plate-photo`, wish 38b, [features/plate-photo.md](../features/plate-photo.md)); "Gekocht" on a dish of the Today card logs it for everyone of its party whose diary the account may see, once per person and day (`today-card-cooked`); a day is confirmed "Ohne Beschwerden" with one tap in the timeline, and only such days or days with complaints count meals as tolerated in hints and offers (`diary-symptom-free-days`, ADR 0025 addendum 3) |
| Nutrient gaps during elimination phases: a calm weekly hint with covering recipes | ✅ M | fibre and calcium in the phase card on `/diary` (wish 44b), plus a sourced reminder at the start of low FODMAP ([features/nutrient-gaps.md](../features/nutrient-gaps.md)) |
| Guided test of one FODMAP group or histamine food: three days in rising amounts, a day check, a pause, and a result written into the person's settings at the amount found | ✅ M | stages 1 and 2 (`reintroduce-days`, `reintroduce-result`): the low FODMAP test with day strip, "Gegessen", day check, pause and the chosen result written into the settings, undo while the pause runs; stage 3 (`reintroduce-histamine`): histamine tests with a typed food, result onto the person's own lists ([features/reintroduction.md](../features/reintroduction.md)); stage 4 (`reintroduce-day-check`): day-mark chips in the day check, "test again later" suggested for a marked test day, histamine start suggestions from the diary; the food field offers the testable foods of the recipes while typing (`reintro-food-suggest`) |
| Diary in one sentence, typed or dictated ("Bauchweh nach dem Abendessen") | ✅ | field under "How are you?" on Today and `/diary`; fixed words (German with Swiss German, English, Spanish), no model; a filled sheet to confirm, asks about the planned dish ([features/diary-sentence.md](../features/diary-sentence.md)) |
| Other triggers in the diary: one-tap day marks (alcohol, painkillers, exercise, period, stress, sick) that leave that day's meals out of the hints and the threshold offers | ✅ M | stage 1 (`diary-cofactors`, [features/day-marks.md](../features/day-marks.md), ADR 0025 addendum 4): day row and sheet, chips in the complaint sheet, "not counted" line, marks in the report; stage 2 (`diary-cofactor-hints`): a counting hint per mark, marks in the monthly review; the day check's complaint answer sets marks through the complaint sheet, and a marked test day suggests "test again later" |
| **Eating out: allergy card** (what to leave out and what to ask, in the restaurant's language) | ✅ M | `/eating-out` under Recipes, from the "Today for" sheet, the person page and the app icon; fixed templates in de, en, es, fr, it, pt (es–pt unchecked), offline, ADR 0033; "not even traces" under a line whose traces someone avoids too; one "Share card" sheet (image, text, print) and the card language remembered per device (14b·); label words for the shop under the card ("Auf Etiketten im Laden", also for single nuts, pine nuts and the FODMAP groups, 25b stage 1, [features/travel-packs.md](../features/travel-packs.md)); typical dishes per cuisine (25b·) still open |
| **One scan for everything** (barcode, package label, recipe, menu, dish, ingredient, shopping list, receipt or QR code with a recipe link by camera, clipboard or photo library; the app works out what it is, also for several things in one upload or picture) | ✅ M | round button beside the tab bar, `/scan`, ADR 0095; barcodes on the device, photos sorted by one small vision call at ingest (`recognise.py`) and handed to the existing readers, asks when unsure; a shopping list read without a doubt goes on the list at once, with one message that says so and undoes it, otherwise it is checked on `/shopping/add/{id}` first; a package without its barcode goes to the label check, a receipt to the receipt check; not in the native app yet |
| **The scan camera stays open** (product after product, further pages of a recipe or menu, a walk along fridge and cupboards that fills "At home") | ✅ M | no mode to choose, `js/pages/scan-keep.js`, ADR 0098; stills taken by themselves on the walk, foods named at ingest (`stocktake.py`), certain ones put away at once with an undo, only guesses asked at the end |
| **Cooking for us**: a link for whoever invites the household, to check an ingredient, a dish, a list, a recipe, a link or a photo against what its members tolerate and share the recipe with them if the host wants to; what to leave out, dishes that suit and words for the shop are folded below | ✅ M | "For your host" below the allergy card, `/host/{token}` without sign-in and without names until the day of the meal is over; [features/host-guide.md](../features/host-guide.md), ADR 0092 |
| **Eating out: menu photo** (each dish "probably not" or "ask about X" for the party) | ✅ M | read by the round button, `/eating-out/menu`, kept menus folded under `/eating-out/restaurants`; one vision call per menu at ingest, review of the read dishes, likely hidden ingredients per dish type (`hidden-ingredients.json`), rated by `VerdictRule` + `DishEstimate`, `menus.json` per household; questions per dish in the menu's language from the kitchen card's fixed sentences (14d) |
| **Any dish from a photo** (ingredients to check, nutrition as a range, into the diary) | ✅ M | the round button and "Foto vom Teller" in the diary; one vision call at ingest, review at `/diary/plate/{id}`, only confirmed foods count for the hints, estimates stay out of averages, exports and Health ([features/plate-photo.md](../features/plate-photo.md)); not in the native app yet |
| **Eating out: restaurant memory** (where it went well, what each person ordered and tolerated) | ✅ M | `/eating-out/restaurants`, second half of the segmented control; `restaurants.json` per household, visits with one order per person and the "Tolerated it?" yes/no, shown for "Today for" with "did not go well" first; a kept menu can be picked for a restaurant and then shows "Letztes Mal" per dish (46b); the morning after a visit the Today card asks "Vertragen?" for open orders (46b·, [features/restaurant-memory.md](../features/restaurant-memory.md)); diary copy and offline writes still open |
| **Nutri-Score and balanced plate** in the recipe list, chosen per person | ✅ M | computed at import for the original and the default substitution (2023 Nutri-Score method, SGE plate), neutral badge, person page "Nährwerte"; shows once the food table is in the private data repo (ADR 0031) |
| Disclaimer / note "test your individual threshold" | ✅ | under "So bewerten wir", linked from every traffic light, in articles and in print; the one-time card on list and recipe page was dropped 2026-12-10 (declutter); a one-time confirmation at sign-up is planned before going public ([plans/public-readiness.md](../plans/public-readiness.md)) |

### Search and filters
| Feature | Status | Note |
|---|---|---|
| Show/hide red recipes | ✅ | |
| Search (title, ingredient), typo-tolerant, while typing | ✅ | ADR 0012; multilingual with `recipe_translations` |
| Check an ingredient (load, substitute and verdict per person of "Today for") | ✅ | in the recipe search, from the flags stored at import, no lookup at runtime |
| "What can I eat?": the foods of the household's own recipes per person (suits, depends, better not), by kind of food | ✅ | a row on the person page ([features/food-overview.md](../features/food-overview.md), ADR 0090) |
| Substitute sheet: amount, where it works, taste, product hint, note and the other substitutes with whom they suit | ✅ | tap the substitute in the "why" rows or in "Check an ingredient", or the info button next to a substitute line in the cooking mode; only what the stored flag carries (36b, [features/substitutes.md](../features/substitutes.md)); household learning "Did the substitute work?" follows (36c); on the recipe page "Use for this recipe" keeps another substitute that suits everyone for that recipe (`substitute-picks.json`) |
| Hard-to-find ingredients: what it is, where to buy it and alternatives that suit "Today for" | ✅ | quiet "?" on the line opens a sheet; `hard-to-find.json` matched at ingest, stored in `finds_json`, filtered per party at runtime ([features/hard-to-find.md](../features/hard-to-find.md), ADR 0083); next: shopping list and cooking mode |
| Filter by time, favourites; sorting (best match, in season, A–Z, quickest) | ✅ | filter sheet above the list with a count on every choice and on the button, groups that fold; active filters and the order above the results (49k, [features/filter-counts.md](../features/filter-counts.md)) |
| Categories: suggested at import, editable, custom | ✅ | ADR 0012 item 5; chips on the recipe page |
| Filter by category; sort "Newest" | ✅ | filter sheet, a chip on the recipe page leads to the filtered list |
| Filter by diet | ✅ | pescatarian/vegetarian/vegan from the traits (ADR 0007), recipe as written; old rows after the automatic re-rating (ADR 0019) |
| Favourites | ✅ | heart on the recipe page, filter "Favourites" |
| "In season" mark (Switzerland) | ✅ | leaf on ingredient lines (no longer on the recipe list cards, declutter 2026-12-10) and "Saison" in the recipe's meta row, month masks stored at import (ADR 0039, wish 19b); filter "In season" and the seasonal preference of "Fill the week" (19c) |

### Planning and shopping
| Feature | Status | Note |
|---|---|---|
| Scale servings to "Today for" (people + guests), recipe page and shopping list | ✅ M | `servings` column from schema.org `recipeYield`, backfill at startup, household correction |
| Children's portions: age group per person, a child counts as part of a portion (D-A-CH guide values) on recipe page, cooking mode, shopping list and week plan; plus an appetite per person ("Eher wenig · Normal · Eher viel", a quarter less or more) for everyone | ✅ | `kids-profiles` stage 1, `kids-plan-portions` stage 2, `kids-help-steps` stage 4: steps kids can help with marked in the cooking mode (wish 26b, [features/kids.md](../features/kids.md)); "Mag es mild" is its own row above |
| Weekly plan: days and meals, party and traffic light per dish, whole week onto the shopping list | ✅ M | `/week` |
| **Choose together**: vote on tonight's dish from three suggestions that suit the whole party, the winner goes into the week plan | ✅ | "Today" card on the start page, [features/dish-vote.md](../features/dish-vote.md) (wish 31b); guests of tonight vote on their invitation page (31c); whoever started it swaps a candidate through a pick mode ("Zur Wahl" on the recipe page) and shares the link |
| Move a planned dish to another day or meal (party, leftovers mark and fresh lines follow) | ✅ | sheet next to the dish, `MealPlan.Move` |
| "Fill the week": green dinners for the free evenings, for the party under "Today for" | ✅ | `WeekFill` |
| "Fill the week": favourites everyone liked and something else take turns, nothing somebody did not tolerate; swipe a dish to exchange it | ✅ | wish 37b, [features/week-fill.md](../features/week-fill.md), `WeekFillMode`, `WeekSwap` |
| Histamine hints in planning: leftovers ("freeze the second portion"), perishable fish and minced meat ("buy on the cooking day or frozen") | ✅ | `leftovers-histamine` (#153), `fresh-fish-timing` (#154); the today card and "Cook once, eat twice" build on them |
| "Cook once, eat twice": plan leftovers, the list counts the amounts once | ✅ | #180 |
| Meal prep: "Vorkochen" sheet in the plan row, later days and freezer portions eat from one batch, bought once, histamine storage hints (wish 24b, [features/meal-prep.md](../features/meal-prep.md)) | ✅ | `meal-prep-plan` |
| Freezer: batch portions go into "Zu Hause" as dish rows, frozen dishes first when picking a day, planned from the freezer buys nothing, "Herausgenommen" takes portions out (wish 24c, [features/meal-prep.md](../features/meal-prep.md) point 5) | ✅ | `meal-prep-freezer`; storage-time rows with sources and "too long in the freezer" next |
| "Today at a glance" card on the start page (today's dishes, party, what to buy fresh; on the usual shopping day the way to the list above it) | ✅ | #177 |
| Photo shelves at the top of the recipe list (fits today, quick, in season, cooked lately) with a chevron to the filtered list, categories as photo tiles | ✅ | wish 49h, `ShelfPicker`, [design README](../design/README.md); only on the plain list, only recipes with a photo |
| Reminders: one opt-in push a day per device with the today card's thaw and buy-fresh lines and what to take along across the border, at a chosen hour (Settings → App → Erinnerungen) | ✅ M | wishes 30a, 30b, ADR 0049, [plans/reminders.md](../plans/reminders.md); "opened too long" and "from the freezer" kinds come with their stages |
| Shopping list from recipes, follows "Today for", substitute instead of original; what the recipe leaves out is named under the list and added on a tap | ✅ M | `/shopping`, same rule as the recipe page (`LeftOutLines`) |
| Shopping abroad: Swiss allowances and the distance to the German export slip, counted on the list for everyone who comes along | ✅ | [features/shopping-abroad.md](../features/shopping-abroad.md): allowances, prices in two currencies with a daily rate and where an item or a kind of food is cheaper in the end, export slips from the receipt to redeeming them (scanned on paper or in the customs app), what to take along before leaving, several purchases a day, stocking up on what keeps and whether the trip pays off; rules with source and date in `border-rules.json` |
| Shopping list grouped by store department in a default walking order | ✅ | ADR 0024, `ingest/daolicious_ingest/departments.json`; own walking order per market (`market-walk-orders.json`), learnt from the order and timing of ticks, offline too, with aisles per item (`market-walks.json`, `market-aisles.json`, ADR 0079); department choice for own entries (#125), move a line to another aisle (#149), remembered for the next add (`shopping-aisles.json`) |
| Opened in a saved market, the app shows the list at once, in that market's order | ✅ | [features/in-store.md](../features/in-store.md), `js/in-store.js`; switched on per device, the position stays on the phone |
| Shop together: split the list between the people shopping along, by department in one market or by market across several | ✅ | wishes 42b and 42c, [features/shopping-together.md](../features/shopping-together.md), `ShoppingSplit`, `shopping-together.json`; not yet: "Nur meinen Teil", owner on department headings, who ticked it |
| Check a product in the shop: barcode by camera or number, answer for "Today for" with the why, never green on missing data | ✅ | wish 13c, ADR 0032, `ProductScanSheet`, `js/pages/scanner.js`; scan to tick off the matching line and keep the product as our product (wish 13e, `ProductScanLines`); a label photo, read at ingest and checked by a person, when Open Food Facts has no German list (`ProductLabelCheck`, ADR 0032 addendum); when the product does not suit, our own product of that kind if it suits (`OwnProductOffer`); the products checked last with their answer for "Today for" as it is now (`ProductScanRecent`, `checked-products.json`) |
| Products with small amounts: label percentages and serving size give an upper bound per serving, Yellow where a person takes small amounts | ✅ | wish 13d, ADR 0032 (addendum 13d), `product_doses.py`, `ProductAnswer.Lifted`; also for label photos, whose serving is read and checked with the list (`label-serving-size`) |
| Our product per item and market (household memory, set in the item sheet) | ✅ | wish 11c, `shopping-products.json` |
| Pantry "Zu Hause" in the Shopping tab: ticked lines go home by themselves after the trip, with undo, or at once with a tap; add by hand, amount left, opened date, used up | ✅ | wish 20b part 1, [features/pantry.md](../features/pantry.md), `pantry.json`; what was cooked leaves by itself when the cooking mode ends, with undo ([features/after-cooking.md](../features/after-cooking.md)); offline pantry changes through the outbox next |
| Scan into the pantry: "Zu Hause einräumen" on the scan answer, package size as amount | ✅ | wish 20c, [features/pantry.md](../features/pantry.md) item 3 |
| "Cook with what I have": recipe list filter by pantry coverage for "Heute für", missing ingredients per row, entry on "Zu Hause" | ✅ | wish 20d part 1, [features/pantry.md](../features/pantry.md) point 6 |
| Opened too long: quiet clock line on opened pantry items near and past the stored guide value, rule and source in the item sheet | ✅ | wish 20d part 2, [features/pantry.md](../features/pantry.md) point 5, `storage_rules.json` exported as table `storage_rules` (schema 8), pure `PantryStorage`; items past their value are also named on the Today card (`today-opened-past`); stricter histamine values only once a source is found |
| "I still have": typed words in the filter sheet, recipes that use most of them first, "You have / Missing" per row, chips to remove | ✅ | wish 28b, [features/leftovers.md](../features/leftovers.md) (amendment 28b), `RecipeListView.Have.cs`, same rule as 20d (`PantryCoverage`) |
| Recipe from leftovers: when nothing uses the words, "Rezept daraus entwerfen" writes a draft with the AI (reviewed before saving, rated like any recipe, five a day, only with a Claude key) | ✅ | wish 28c, [features/leftovers.md](../features/leftovers.md) (amendment 28c), `generate_draft.py`, `LeftoverDraftEndpoints` |
| Bring back a missed dish: a searched dish nothing suits for, or a red recipe, becomes a drafted version that suits; after cooking "What is still missing?" leads to the next one, earlier versions can be brought back | ✅ M | [features/bring-back.md](../features/bring-back.md), `bring_back.py`, `ComebackEndpoints` |
| Our product learned from a receipt (switch on the receipt check, never over a hand-set product) | ✅ | wish 11c |
| The usual market comes first, scanned own brands tell the market of a trip, a product bought twice in a row becomes ours | ✅ | [features/learned-market.md](../features/learned-market.md), `OwnBrands`, `TripLearning`, `bought-products.json` |
| Receipt photo or PDF on the receipt page: PDFs from the chains' apps read without Claude, photos with one Claude call, checked on the same form, file deleted once read, folder when saved | ✅ | wish 11a stage 2, ADR 0030 amendment |
| Share the shopping list: one share icon top right, sheet with "Share with app" (Web Share: WhatsApp & co.), "Copy text" and Bring! | ✅ M | |
| Send the shopping list to Bring! (official deep link, token link) | ✅ M | stage 2 |
| Favourite markets with opening hours and directions (OpenStreetMap, loaded on request) | ✅ M | `/shopping/markets`, stage 3, ADR 0014; map with "Search this area" up to 25 km and more chains, ADR 0020; household notes per favourite market (`market-notes.json`); chain chips grouped by kind of shop (supermarket, drugstore, organic; wish 48e, `MarketKinds`); own shops that are no chain, by name and address or a tap on the map (wish 48f, `OwnMarket`) |
| Hints per chain where to find substitute products (own brands lactose/gluten-free) | ✅ M | stage 4, maintained by hand in ingest |
| Own prices ("last paid") per item | ✅ | noted per item while shopping, trip total after saving (#139, #141), per market (#159) |
| Shopping cost per recipe and for the rest of the week (own paid prices, basics left out, nothing guessed); cost per serving and whole packs needed from the pack size printed on receipts | ✅ | wish 27b stage 1, [features/budget.md](../features/budget.md), `ShoppingCost`, `basics.json` at ingest; 27c: `PackSize` on `PaidPrice` from receipt lines; weekly budget on `/week` (`plan-settings.json`), "Fill the week" takes cheaper dishes of the same fit and stops at the budget (stage 2); next: typing a pack size by hand |
| One shopping trip across several markets: a market per line, sections in each market's walking order, suggested market from own prices, order by opening hours, one maps link and cost per market | ✅ M | `/shopping`, [features/multi-market-trip.md](../features/multi-market-trip.md) (wishes 48a to 48f): kinds of shop, market per line with sections and „Wo kaufen?“, ordered trip, own shops, offline market move, suggested market per line, „Nach Öffnungszeiten ordnen“, „Weg über alle Märkte“ and cost per market and round |
| Restock the basics: staples go onto the list when they run low at home | ✅ M | design (wish 47a, #363); "Immer im Haus" in the pantry item sheet, a used-up or low staple goes back on the list once with "Nachkaufen" (47b part 1, #384); the switch in the list's item sheet, muted "Nicht da" rows at home with "Auf die Liste", the cooking notice line (47b part 2); the list sheet's switch works offline (47b part 3); what is bought regularly comes back by itself, learned from ticks and receipts; `docs/features/restock.md` |
| History: what the app added in the last 30 days, each row with its undo, small picture beside the shutter | ✅ | [features/history.md](../features/history.md), `/history`, `history.json` |
| Nutrition per person on the recipe page (energy and seven nutrients, share of the reference intake, substitutes of "Today for" counted) | ✅ | ADR 0031, wish 12d; values from the ingest (12c), below 80 % counted lines the nutrition sheet names what is missing; scores and diary build on it (rows below and above) |
| Cooking mode (screen stays on, tick off ingredients, step by step) | ✅ | `/recipe/<id>/cook`, timers from the step text, ingredients per step with substitute ([features/cooking-mode.md](../features/cooking-mode.md)); "Untick all" clears the ticks for a second round; the last step answers "How was it?" for everybody with one tap ("All good"), "Not quite" asks what was not ([features/after-cooking.md](../features/after-cooking.md)); voice commands and read-aloud on the device only, "read new steps aloud" as a switch per device (22b, 45c, [features/voice-in-cooking-mode.md](../features/voice-in-cooking-mode.md)); "So geht's" how-tos for kitchen techniques on the step, tagged at ingest (`techniques_json`), sheet with the how-to, also listed in help (34b, [features/techniques.md](../features/techniques.md)); the source's picture per step under the step text and its video as a link, a camera mark on the recipe page (`step_media_json`, 41b stage 1, [features/step-media.md](../features/step-media.md)); own photo per step ("Foto zu diesem Schritt", also from the recipe page's add sheet), shown instead of the source's picture (41b stage 2); amounts in a right-aligned column of their own here and on the recipe page (49f stage 1); a named time opens the large timer already set, drag around its ring to change it, end time "endet um", clock button in the bar for a timer by hand (49f stage 2; timer pill follows, [features/cooking-mode.md](../features/cooking-mode.md)) |
| **Kitchen fit**: the steps follow the household's kitchen | 🟡 | stage 1 live: an oven temperature whose mode the recipe names is a chip in the step; one tap picks fan or top and bottom heat (two oven pictures), kept per household in `kitchen.json` and shown in every recipe from then on, on the recipe page, in the cooking mode and in the step's picture (`StepOven`, display only, fan = minus 20 °C); changed or forgotten under Settings → Sprache. A bare temperature stays as written. Air fryer, preheating at the right moment, tin sizes and serving counts follow ([plans/kitchen-fit.md](../plans/kitchen-fit.md)) |
| Cook together: two phones on one recipe, the steps divided into "at the stove" and "prepares", live | ✅ | [features/cooking-together.md](../features/cooking-together.md), `CookDivision`, `cook-together.json`; timers stay on their phone, not yet in the native app |
| Go on cooking on another device: one tap takes over step, ticks and timers; large tablet layout | ✅ | [features/cooking-on-another-device.md](../features/cooking-on-another-device.md), `cook-now.json`; not yet in the native app |
| Small drawn icons beside the ingredient lines in the cooking mode, so a line is found by its shape | ✅ M | wish 51a, [features/ingredient-icons.md](../features/ingredient-icons.md): 124 own drawings, stamped at ingest |

### Sharing and access
| Feature | Status | Note |
|---|---|---|
| Sign-in with passkeys, invitations as a QR code or link, own token for the extension (ADR 0015; site password only for `/ops`) | ✅ | |
| Browser extension for chefkoch.de | ✅ | |
| Extension traffic light on more portals (Fooby, Betty Bossi, Swissmilk, Migusto, GuteKüche; schema.org/Recipe pages) | ✅ | `more-portals` |
| Extension traffic light on any site the person adds (options page, access per site) | ✅ | `extension-any-site` |
| Share a recipe as text (Web Share or copy), substitutes for the chosen party in the ingredient lines | ✅ M | PDF via the print view (#44); a public link was rejected (`rejected.md`) |
| Multiple logins (own accounts per person, household, "that's me", "added by") | ✅ | ADR 0015 |
| Edit the shopping list together (live for everyone in the household) | ✅ | live without reloading, "added by" per account; every other open page follows changes the same way (ADR 0089) |
| Several households (family and friends with their own data, share vetted recipes) | 🟡 M | design and ADR 0036 (#239); stores per household (17b part 1, #263), recipes and background jobs per household (17b part 2, #314), backup per household (17b part 3, #317), isolation checks (17d, #330); another household by invitation link from Settings, "Other households" (17c); send a vetted recipe with note, photos and tolerated count to another household from the share sheet (17e); sign-up limits and the privacy note for invited households (17f stage 1, `docs/plans/public-readiness.md`); delete a household from Settings, typed name to confirm (17f stage 2, #369); per-household size and pause in `/ops/status` (17f stage 3, #370); later stages of 17f in `docs/plans/households.md` |
| Print a recipe or save it as PDF (ingredients with the substitute for the chosen party, reasons as numbered notes) | ✅ M | print view |
| Our version of a recipe: the household's changes as its own version, the original one tap away | ✅ M | [features/our-version.md](../features/our-version.md); design (wish 43a, #355); data and ingest (43b stage 1, #366); on the page (stage 2): save from the edit page, "Original · Unsere" / "Unsere · Angepasst", cooking mode, print, share, plan and shopping list follow it, delete with confirmation; list row title and verdict from ours, "the original changed since" on the switch, ours next to the original in the data export (stage 3); written versions adapt ours, and a restore brings ours back (stage 4) |

### Usability and accessibility
| Feature | Status | Note |
|---|---|---|
| Mobile-friendly layout | ✅ | |
| New look "cookbook under glass": paper content, glass only on floating controls, scroll edge top bars, photo-first cards, full-bleed recipe photo, food-label facts, native-like motion, profile photos | ✅ | ADR 0085, [features/redesign.md](../features/redesign.md); VoiceOver pass still open |
| **Dark mode** with "Auto" (system) as default, switchable | ✅ M | Settings → Appearance |
| Installable as an app (PWA) | ✅ | manifest + icons; shortcuts on the app icon (shopping list, week plan, import) in the UI language, manifest served per language (`Pwa/AppManifest.cs`) |
| Offline reading (service worker) | ✅ | visited recipes, favourites, shopping list; ADR 0017 |
| Feels instant: taps answer at once, stored and prefetched pages open without waiting, local data in the native app | ✅ M | wish 53, ADR 0089, [plans/instant.md](../plans/instant.md); heart, stars, tolerated, substitute worked (#736), people count and "no complaints" (#760) answer at once, taps without a connection wait in one outbox (53c), every open page follows changes (53d, #761), pages seen before open from the device and refresh in place (53e, #767); page scripts come as one file (53g, #768), tabs and visible recipes are loaded ahead (53f), long pages skip far rows (53h), a budget in CI for taps and stored pages (53i, #784); opening the installed app shows the stored page at once (53j, #841) |
| Shopping list, favourites, stars and diary marks offline (tap now, sync later) | ✅ | ADR 0017, one outbox `js/outbox.js` (ADR 0089) |
| Native apps (App Store, Play Store) | 🟡 | decided: one .NET MAUI codebase showing the web app's Razor components (Blazor Hybrid, ADR 0084) inside a native frame (system tab bar, navigation, sheets, menus, Liquid Glass on iOS, ADR 0088), Swift extensions for Watch and widgets (ADR 0037); stages 18b to 18g; 18b part 1 (device tokens, passkey sign-in, read API `/api/app/v1`) and part 2 (shopping list, week plan and diary with outbox sync) built; 18c: app core with recipes, household data and outbox on the device, app with sign-in, the household's recipe list and recipe page, our version, cooking mode, shopping trip, week plan and diary; 18d: product scanner with the phone's own camera; 18e: running timers on the lock screen (Android notification, iPhone Live Activity with the system's alarm) and home screen widgets on Android and iPhone (today's dishes, open shopping lines); 18f: cooking mode on the Apple Watch |
| Multilingual: de, en, es, Swiss Standard German, Zurich German, Bernese German | ✅ | ADR 0008, Settings → Language and units |
| Knowledge base names (ingredients, substitutes) translated | ✅ | `names.json`, ADR 0008 step 2 |
| Imports in other languages stored in German with metric measures; metric or US units per device | ✅ | ADR 0080, [features/recipe-language-and-units.md](../features/recipe-language-and-units.md) |
| Translate recipe content (title, ingredients, steps) | ✅ | ingest via Claude, cached, "Show original" |
| Large text as a device setting (125 % / 150 %, pages hold at 320 px) | ✅ M | Settings → Appearance → Text size (wish 45b) |
| Permissions of this device (notifications, camera) at a glance and the location as a switch ("list opens in the shop"), with the way to change them on the iPhone or in the browser | ✅ | Settings → App → Permissions (wish 49l stage 2, [features/settings.md](../features/settings.md)) |
| Plain language as a setting, read each new step aloud | ✅ M | wish 45a (#367); plain language: Settings → Darstellung → "Texte: Einfach" shows short sentences for the verdict meanings, "why" lines, substitutes (sheet with its notes, short actions, step notes), disclaimer and empty state; new steps read aloud via the cooking-mode switch (45c) |
| Choose the areas you use (week, shopping, costs, eating out, diary, nutrition); off = gone from tabs, recipe page, news and tours, data kept | ✅ M | ADR 0078, [features/feature-areas.md](../features/feature-areas.md); Settings → App → Areas |
| A new household starts with the core; diary, week, nutrition, costs and "At home" join by and by, already filled; "Show everything" skips it | ✅ | ADR 0099, [features/feature-areas.md](../features/feature-areas.md) |
| In-app feedback ("Send a wish" → GitHub issue) | ✅ | settings → Help → Feedback, the ops check files the issues |

### Releases and quality
| Feature | Status | Note |
|---|---|---|
| Changelog for users (`CHANGELOG.md`) | ✅ | mandatory in every feature PR |
| Health check and smoke test after deploy | ✅ | `/healthz` |
| Which pages and actions are used: monthly counts per route, no ids or cookies, routes never used listed | ✅ | `/ops/status` `usage`, [features/usage-counters.md](../features/usage-counters.md) |
| How fast pages feel in real use: LCP, slowest tap and layout shift per area, kept 7 days, waits for the waking machine apart, no ids | ✅ | `/ops/status` `vitals`, [prod-access.md](../automation/prod-access.md) |
| Version shown in the app (linked to the changelog) | ✅ | under Help (#56) |
| "What's new" hint after an update (can be turned off) | ✅ M | `/news`, ADR 0010 |
| Guided tour through new functions (optional, skippable) | ✅ M | tours, any time under settings → Help |
| Knowledge articles: short, sourced background behind the "why" (histamine in food, fresh and leftovers, DAO, small amounts, lactose, how we rate, allergens and "may contain", fructose/sorbitol/FODMAP, salicylates, nickel) | ✅ M | `/knowledge/{id}`, "Mehr dazu" in the verdict panel, help section "Hintergründe" (ADR 0041, wishes 23b, 23b·); nightshades, legumes and diets later |
| Cooking course paths: a short order of articles and kinds of dishes from the household's own recipes, progress from "How was it?" | ✅ | `/knowledge/course/{id}`, help group "Kochkurse", link on the diary's histamine phase card; first path "Low-histamine cooking: the basics" (wish 39b, [features/course-paths.md](../features/course-paths.md)) |
| Roadmap: planned, in progress, live at a glance | ✅ M | `/roadmap` under settings → Help, ADR 0022 |
| Onboarding on the first visit (pick a profile, explain the traffic light) | ✅ | the start page first asks for name and intolerances while only "Standard" exists (#60); the five-step tour is in the help, under the tours |
| Well-designed empty, loading and error states on all pages | ✅ | recipe list and drawn empty states (#68), week plan and walk of the other pages (#117); diary without the recipe DB: `diary-without-db` |
| Accessibility pass (contrast, screen reader, keyboard, font size) | ✅ S | axe (WCAG 2.2 AA) clean on every page and sheet light/dark, 200 % text without sideways scrolling, every focus stop has a ring and stays clear of the bars |
| Data backup and export (JSON/ZIP) to download | ✅ S | "Download everything" on `/privacy`: household files + recipes as JSON, no images, no reminders, no sign-in data; "Restore from a ZIP file" puts the household files back (old ones kept in `restore-backup/`) and re-imports linked recipes; own recipes are stored again from their text under their old id; daily ops backup separately |
| Privacy note (what is stored, no sharing) | ✅ | `/privacy`, Settings → Help (#54) |

## Where new ideas come from

1. **Maintainer wishes first** (marked M here and at the top of `ideas.md`).
2. Gaps from this map, weighted by everyday use on the phone.
3. About every third feature run: compare with common recipe apps (scope of functions,
   don't copy the look) and add the gaps found here.
4. Own observations while reading the code (e.g. awkward flows).
