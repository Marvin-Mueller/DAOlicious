# Knowledge base sources

| Abbr. | Source | Used for |
|---|---|---|
| SIGHI | Schweizerische Interessengemeinschaft Histamin-Intoleranz (Swiss Interest Group Histamine Intolerance), food list (not in the public domain, private only) | histamine class and mechanisms (`data/sighi-cache.json`) |
| EU | Regulation (EU) No 1169/2011, Annex II | the 14 major allergens and their boundaries (e.g. oats count as cereals containing gluten; tree nuts = almond, hazelnut, walnut, cashew, pecan, Brazil nut, pistachio, macadamia; pine nuts are seeds and not on the list, so they are an own trait) |
| EUK | Commission Notice 2017/C 428/01 | interpretation of allergen labelling |
| DZG | Deutsche Zöliakie Gesellschaft (German Celiac Society), cereal list | gluten-free: buckwheat, millet, corn, rice, quinoa, amaranth, teff; baking powder rarely with wheat starch |
| PV | ProVeg / Vegetarierbund (German vegetarian society) | animal rennet, gelatin, hidden animal ingredients |
| FM | Monash University FODMAP research (food groups "excess fructose" and "sorbitol"); DGE and clinic patient leaflets on fructose malabsorption | fructose and sorbitol: only clearly high sources (apple, pear, mango, watermelon, cherries, figs, dates, raisins, asparagus, honey, agave; sorbitol in apple, pear, stone fruit, blackberries, avocado, E 420); hidden in processed ingredients: apple and pear juice, concentrates and "Dicksaft", Swiss "Süssmost" (contains), generic fruit juice and fruit sweetener (depends on the product). Balanced fruit (banana, berries, citrus) stays unflagged |
| BOT | Botanical family Fabaceae (Leguminosae); EU Regulation 1169/2011 Annex II for the three legumes with an allergen trait of their own (soy, peanut, lupin) | legumes: beans (incl. green beans), lentils, peas (incl. snow peas), chickpeas, fenugreek, and dishes made from them (hummus, falafel, dal); curry powder (often fenugreek) and glass noodles (mung bean or pea starch, or potato starch) depend on the product. Soy, peanut and lupin keep only their own trait; avoiding legumes covers them at runtime. Left out on purpose: carob and guar gum, tamarind, liquorice. Counterexamples: cocoa, coffee, vanilla and tonka beans, jelly beans, savory ("Bohnenkraut") |
| EUZ | Council Directive 2001/111/EC relating to certain sugars intended for human consumption (Annex, "glucose syrup"); German Zuckerartenverordnung | naming of fructose syrups: more than 50 % fructose in the dry matter is "Fruktose-Glukose-Sirup" (contains fructose), otherwise "Glukose-Fruktose-Sirup" (up to 50 %, depends on the product) |
| FOD | Monash University FODMAP research papers (published group membership only: fructans, GOS, mannitol; the per-food values of the licensed Monash app are not used) and public patient leaflets of clinics and national health services on the low-FODMAP diet | fructans: wheat, rye, barley (and their products), onion, shallot, white of leek, garlic, artichoke, Jerusalem artichoke, inulin/chicory root; counterexamples: chives, spring onion and leek greens, garlic-infused oil, wheat starch, traditional spelt sourdough ("depends on the product"). GOS: beans, lentils, chickpeas, peas, soybeans, cashew, pistachio; counterexamples: green beans, bean sprouts, firm tofu. Mannitol: mushrooms (not oyster mushrooms), cauliflower, celery stalk, snow peas, the sweetener mannitol. Gluten-free grain products are offered as the fructan-free alternative to wheat |
| NI | Low-nickel diets in dermatology: Sharma 2013, "Low nickel diet in dermatology" (Indian J Dermatol 58:240); Zirwas & Molenda 2009, "Dietary nickel as a cause of systemic contact dermatitis" (J Clin Aesthet Dermatol 2(6):39); DermNet patient leaflet | nickel: only foods every source lists as high (cocoa and chocolate, soy, legumes, peanuts, tree nuts, lupin, oats, buckwheat, whole grain); canned food counts too (the sources advise avoiding it; nickel leaches from the can and no label states it). Refined oils (also nut, pistachio, macadamia, soybean oil), soy lecithin, cocoa butter and white chocolate, coconut, nutmeg and coffee or espresso beans stay unflagged. Content varies with soil and cookware, so the data is less certain than SIGHI |
| SAL | Swain, Dutton, Truswell: "Salicylates in foods", J Am Diet Assoc 85 (1985) 950–960; Royal Prince Alfred Hospital (RPAH) Allergy Unit elimination diet food lists | salicylates: only foods "high" or "very high" in every source (dried spices, paprika powder, cinnamon, turmeric, cumin, dried herbs, dried fruit incl. prunes and dried figs, berries, grapes and grape juice, tomato paste, honey, mint, black and green tea, wine and wine-based drinks incl. sparkling wine, sherry, port, Marsala, Madeira, vermouth, mead, Worcestershire sauce, curry powder); herbal and fruit teas, curry pastes and dishes named after curry. Later measurements found lower values for many foods, and levels vary with variety, ripeness and drying, so this list is **less certain than SIGHI**; herbs used fresh or dried only "depend on the product". Everything else stays unflagged |
| BLS | Bundeslebensmittelschlüssel 4.0, Max Rubner-Institut, 2025, DOI 10.25826/Data20251217-134202-0, CC BY 4.0 | nutrient values per 100 g (`data/nutrition-cache.json`, private data repo, converted by its `scripts/bls_to_nutrition_cache.py`, copied in at deploy; ADR 0031). The demo excerpt `data/nutrition-demo.json` holds rounded typical values written for the demo, not BLS figures |
| PDO | PDO product specifications (g.U./AOP) | calf rennet mandatory: Parmigiano Reggiano, Grana Padano (additionally lysozyme from egg), Pecorino Romano, Gruyère, Sbrinz |
| SOL | Botanical family Solanaceae: USDA GRIN Taxonomy (family pages), Royal Botanic Gardens Kew "Plants of the World Online" | nightshades: tomato and tomatillo, potato, bell pepper and chili (Capsicum, incl. paprika and cayenne powder), aubergine, goji (Lycium), physalis (contains); spice mixes, curry, sauces like salsa and sugo, kimchi, gnocchi and croquettes (depends on the product). Counterexamples: sweet potato (Convolvulaceae), black pepper (Piperaceae), allspice ("Piment", Myrtaceae), nutmeg |
| EFSA-F | EFSA Panel on Dietetic Products, Nutrition and Allergies (2010), "Scientific Opinion on Dietary Reference Values for carbohydrates and dietary fibre", EFSA Journal 8(3):1462: adequate intake of 25 g dietary fibre a day for adults | nutrient gaps in the diary (wish 44b): a recipe is named as bringing more fibre from 3.75 g per serving, 15 % of the adequate intake (`NutrientGaps.MinPerServing`) |
| MON-N | Monash University FODMAP blog: Varney J. (2021-01-14), "Getting enough fibre" (monashfodmap.com/blog/getting-enough-fibre: "many of the restricted, high FODMAP foods are also high in fibre"), and "Getting enough calcium on low FODMAP" (monashfodmap.com/blog/getting-enough-calcium-on-low-fodmap: people may restrict dairy to lower lactose; lactose-free yoghurt and lactose-free or calcium-fortified plant milk as calcium sources) | the one reminder at the start of the low FODMAP avoidance phase (wish 44b stage 3, `Diary.Fodmap.Watch`): fibre and calcium are worth watching because wheat, rye, legumes and milk products with lactose are left out; lactose-free ones still count |
| EU-NRV | Regulation (EU) No 1169/2011, Annex XIII part A: nutrient reference value of 800 mg calcium a day for adults | nutrient gaps in the diary (wish 44b stage 2): a recipe is named as bringing more calcium from 120 mg per serving, 15 % of the reference (`NutrientGaps.MinPerServing`); calcium per 100 g from BLS column CA (mg), the optional ninth value of `nutrition-cache.json` |
| AGS | Fischer J, Reepschläger T, Schricker T, Raap U: "Alpha-Gal-Syndrom: Ein Überblick zum klinischen Bild und zu pathophysiologischen Konzepten", Der Hautarzt 73 (2022) 195–200, doi 10.1007/s00105-022-04943-4 | mammal meat (`MammalMeat`, alpha-gal): beef, veal, pork, lamb, goat, game, rabbit, horse, offal and gelatine contain it; poultry and fish are safe; dairy is not flagged because most people with alpha-gal syndrome tolerate it in everyday amounts (the article says so in the help instead). Meat that names no species ("Fleisch", "Brühe", "Wurst") counts as "depends on the product" |
| EGG | University of Wisconsin–Madison Division of Extension, "Egg Substitutes for Baking" (2025); Illinois Extension, Kristin Bogdonas, "Egg substitutes when baking" (2023-02-10) | egg substitutes in the Baking context, amounts per egg in the note: 1 tbsp ground flaxseed with 3 tbsp water, left 5 to 10 minutes; 3 tbsp aquafaba; 1/4 cup (about 60 g) unsweetened apple purée. No `ratio` (the unit changes from pieces to spoons or grams). Offered only where the egg is not the defining part of the dish (`notWhenDefining`): omelette, quiche, sponge or meringue keep their Red |
| RAT | Bob's Red Mill, "Meat Substitution using TVP or TSP" (1/3 lb dry TVP per 1 lb ground meat); The Kitchn, "How to Substitute Lentils for Ground Beef" (1 cup dry lentils per 1 lb ground beef, with 1 cup raw lentils ≈ 192 g after USDA FoodData Central) | `ratio` of dry substitutes for meat: soy mince and soy chunks 0.33, red lentils 0.4 (192 g / 454 g, rounded down). Left without a ratio on purpose: agar-agar for gelatine (gelatine is counted in sheets, agar-agar in grams), dextrose for fructose (sweetness figures vary between sources), garlic oil for garlic (unit change) |
| CMP | Composition of the food itself: pure water or sodium chloride, no protein, no carbohydrate, no fermentation | `neutral.json` (ADR 0070): water, mineral and sparkling water, ice cubes, salt (table, sea, iodised). Known on every axis, so a recipe line with such a name is never a knowledge gap. Only foods that carry nothing at all; a food that is simply missing from a list stays a gap |

## Rules for new entries (`traits.json`)
- "Contains" only if the product practically does not exist without the trait;
  otherwise "depends on the product" (`may`). Traces stay out.
- Always check new word parts against false matches: what else contains the word
  part? ("wein" is in "Schwein", "mehl" in "mehligkochend".) Record a counterexample as
  a longer entry without traits or in the golden set.
- A substitute names in `fixes` what it solves. What it brings along itself (Haferdrink:
  gluten), the knowledge base finds via the name or `toCanonical`.
- A substitute must not bring back anything it names in `fixes` (test
  `SubstitutionInvariantTests`). If it does bring it along, shrink `fixes`
  (gluten-free pasta: depending on the product with egg, so only `Gluten`).
- Purpose ("zum Anbraten"), replaced ingredient ("statt Hähnchen") and exclusion
  ("ohne Weizen") do not count as content. Qualifiers ("vegan") never apply in an
  alternative ("Hackfleisch oder veganes Hack" stays meat).
- Substitute suggestions come only from the head of the word ("Haferdrink" gets no
  oat substitute).

## Histamine without an exact SIGHI entry
Order: exact entry, then alias (`HistamineAliases`: aged cheeses by variety,
Tomatenmark, Erdnussbutter; plant drinks and creams → "…milch"), then "Alkohol" for
alcoholic ingredients, then the head of the compound ("Gemüsebrühe" → "Brühe").
Wrong heads are listed in `CompoundExceptions` ("Butterschmalz" is not "Malz"). Every new
case goes with `H=` into the golden set, which runs through the real parser
(`traits-golden.canonical.tsv`, regenerate with `DAO_UPDATE_GOLDEN=1 pytest tests/test_golden_canonical.py`).

## Dose data (`trait-doses.json`, ADR 0028)

| Abbr. | Source | Used for |
|---|---|---|
| VA | Varney J. et al. (2017), "FODMAPs: food composition, defining cutoff values and international application", J Gastroenterol Hepatol 32 Suppl 1:53–61 (PMID 28244665); the per-serving cut-offs as cited in later reviews: excess fructose < 0.15 g, total oligosaccharides < 0.3 g, polyols < 0.4 g (quoted e.g. in Ispiryan et al. 2020, Eur Food Res Technol, doi:10.1007/s00217-020-03633-6) | thresholds per serving: fructose 0.15 g; sorbitol 0.2 g, half the polyol cut-off, because mannitol may come on top; fructans 0.15 g, half the oligosaccharide cut-off, because GOS may come on top (conservative). Only the published group cut-offs, never per-food values from the Monash app |
| FDC | USDA FoodData Central, SR Legacy (public domain, CC0) | excess fructose (fructose minus glucose) per 100 g and typical piece and spoon weights: honey (FDC 169640), apple (NDB 09003), pear (NDB 09252); weights only: garlic clove 3 g (NDB 11215), wheat flour cup 125 g (NDB 20081); fruit pieces: apricot 35 g (NDB 09021), plum 66 g (NDB 09279), peach medium 150 g (NDB 09236), nectarine 142 g (NDB 09191), mango without refuse 336 g (NDB 09176), Medjool date pitted 24 g (FDC 168191), prune pitted 9.5 g (NDB 09291). Rounded up |
| FDA-RF | U.S. Food and Drug Administration, "Raw Fruits Poster" (nutrition labeling of the 20 most frequently eaten raw fruits, public domain) | sweet cherries 21 per 140 g (7 g each, rounded up); cross-check for peach (147 g) and nectarine (140 g) |
| NID-5 | nidirect (Northern Ireland government), "Fruit and vegetables": "One 30g portion could be three dried apricots" | piece weight of a whole dried apricot: 10 g |
| MU07 | Muir J.G. et al. (2007), "Fructan and free fructose content of common Australian vegetables and fruit", J Agric Food Chem 55(16):6619–27 (PMID 17625872): garlic, artichoke, shallots, leek bulb and onions 1.2–17.4 g fructans/100 g fresh weight | fructans in garlic: the top of the range, 17.4 g/100 g (conservative) |
| BLS | Bundeslebensmittelschlüssel 4.0, Max Rubner-Institut, 2025, DOI 10.25826/Data20251217-134202-0, CC BY 4.0; columns SORTL (sorbitol), FRUS and GLUS | sorbitol per 100 g: apple, pear, cherries, plums, dried plums, apricots, dried apricots, peach, nectarine, blackberries; excess fructose (FRUS minus GLUS): mango, watermelon, dates (dried), raisins, currants. Rounded up to 0.1 g; BLS codes in the `source` field of each entry |
| LI20 | Liljebo T., Störsrud S., Andreasson A. (2020), "Presence of FODMAPs in commonly eaten foods: extension of a database", BMC Nutrition 6:47 (doi:10.1186/s40795-020-00374-3, open access) | fructans in wheat flour: 1.3 g/100 g |

- A food gets a content value only from a citable composition table; without one its amount
  stays "unknown" and always counts. USDA does not list sugar alcohols, so sorbitol values
  come from BLS. Where BLS contradicts the FODMAP research the food stays "unknown" rather
  than turning "small": avocado (sorbitol below detection in BLS), cherries and fresh figs
  (no excess fructose in BLS), dried figs (fructose and glucose equal). Agave syrup is not in
  BLS and stays "unknown" (a spoon is far above the threshold anyway). BLS has no piece
  weights; those come from FDC and FDA-RF, so a bare count ("4 Aprikosen") is classed for
  apricots, plums, prunes, peach, nectarine, cherries, mango and dates. FDC weighs dried
  apricots only as halves; a whole one weighs 10 g after NID-5. Fruit halves written as one
  word ("4 Aprikosenhälften", "Pfirsichhälften", also Marillen and Nektarinen) keep the
  compound as their name and get their own entries with half the piece weight.
- The ingest strips qualifiers ("Aprikosen, getrocknet" becomes `aprikose`), so a raw line
  marked dried (`driedMarkers` in `trait-doses.json`) never takes the fresh value: it takes
  the entry `getrocknete <name>` when there is one, otherwise it stays "unknown". A candied
  line (`candiedMarkers`) always stays "unknown".
- Spoon and piece weights err on the heavy side, so a line is rather "large" than wrongly
  "small".
