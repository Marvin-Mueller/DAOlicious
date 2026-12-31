# Accuracy audits

How well the ingest detects what a recipe contains, measured on real recipes and repeated so
the numbers can be compared. Run by the idea agent as core source C1
([idea-finder.md](../automation/idea-finder.md)) and by the backlog row `accuracy-audit`.

## Method

1. Pick about 100 recipes from the supported portals, spread over courses and cuisines.
   Respect robots.txt and the portals' terms, rate-limit, and keep nothing third-party in the
   repository: no recipe texts, no images, only canonical names and counts.
2. Run them through the real ingest (parsing, canonical names, structural roles, histamine,
   lactose and trait matching) without writing to any production database.
3. Count per run:
   - lines without a canonical name (parser gaps);
   - canonical names the knowledge base does not know (no histamine, lactose or trait entry);
   - wrong canonical names (checked by hand on a sample of 50 lines);
   - flags that look wrong against the sources in `sources.md` (missed or false);
   - missed hidden ingredients (stock, pesto, spice mixes, ready-made products);
   - structural roles that look wrong (a defining line marked as garnish and the reverse).
4. Fix small knowledge-base gaps with a source in the same PR; enter the rest as core rows
   in [ideas.md](../automation/ideas.md).

## Gold set

The audits above sample real recipes once; the gold set keeps a fixed yardstick in CI.
`tests/DAOlicious.Ingest.Cli.Tests/Golden/accuracy-gold.json` holds 209 own short recipes
(Swiss, German, Mediterranean, Asian, Indian, Mexican, baking, breakfast, drinks): per line
the canonical name, the structural role, every flag a careful person expects (including what
depends on the product, "check label") and the line as a recipe writes it, with amounts,
plurals, adjectives and Swiss or German names, plus own short steps. No third-party texts; the
amounts fit the line, not always the dish.

`AccuracyGoldTests` runs every recipe through the real ingest with the shipped knowledge base
and reports, per judged flag, precision (how many of its flags were expected) and recall (how
many expected flags it found), plus the **false greens**: recipes rated Green for a person who
avoids a flag the recipe really has. The test fails on any false green and when a flag's
precision or recall drops below `accuracy-baseline.json`; a second test fails when the baseline
lags behind, so a gain is kept. After a deliberate change (a corrected expectation, a better
entry), run `DAO_UPDATE_GOLDEN=1 dotnet test tests/DAOlicious.Ingest.Cli.Tests` and commit the
baseline. The table and every difference are in the test output.

Every measure runs **twice**: on the canonical names (the knowledge base alone,
`accuracy-baseline.json`) and on the written lines with the name, amount and unit the Python
parser reads from them (`accuracy-baseline-written.json`), so a parsing error counts as an
accuracy loss too. A flag lost only in the second run is the parser's or a missing spelling's.
The parser's output is the generated table `accuracy-gold.parsed.tsv`; after changing a written
line or the parser, regenerate it first with
`DAO_UPDATE_GOLDEN=1 pytest tests/test_golden_canonical.py` (in `ingest/`).

**Structural roles** are judged on the Python side: `ingest/tests/test_accuracy_roles.py` runs
title, steps and written lines through `build_recipe_dict` without the LLM tie-breaker and
compares the roles with the hand-set ones. The generated table `accuracy-gold.roles.tsv` holds
precision and recall per role and every line that differs, marked "borderline" where the import
would ask the LLM. After a change to the heuristic, the parser, the title or step matching or
the gold set, regenerate it with `DAO_UPDATE_GOLDEN=1 pytest tests/test_accuracy_roles.py` (in
`ingest/`) and read the diff: it names each line that got better or worse. A defining line
detected as garnish always fails. The C# accuracy run keeps the hand-set roles, so a role error
never hides a flag error.

- **Judged flags:** the 14 EU allergens, meat, pork, mammal meat, honey, alcohol, legumes,
  nightshades, pine nuts, lactose (any load) and histamine (a class other than well
  tolerated). FODMAP groups, salicylates, nickel, pollen kinds and the single tree nuts are not
  judged: they depend on amounts or on lists that disagree, so a hand check would only repeat
  the knowledge base.
- **Histamine** is judged only on names in the demo excerpt, so CI and sessions with the full
  list agree and no rating from the private list lands in this repository (ADR 0016).
- **Known misses (2026-12-20, first baseline):** pizza and tarte flambée dough are flagged "may
  contain egg and milk" (8 lines); "Sojasprossen" (usually mung bean sprouts) carry soy (2 lines).
  Every judged flag is at 1.000 recall since ready doughs ("Kuchenteig", "Mürbeteig") and the
  butter doughs carry their low lactose load (`lactose-butter-doughs`, source RDO).
- **Written lines (2026-12-22, first baseline):** 1,233 lines, 831 different ones, no false
  green, recall 1.000 for every flag. One extra difference to the names: "Pita-Brote" carry the
  "check label" warnings of any bread, "Pita" does not. Found and fixed: "Cervelas" had no meat,
  "Gschwellti" no nightshades and "Vanille-Extrakt" no alcohol (`spellings.py`).
- **Roles (2026-12-22, first baseline):** defining precision 0.687 and recall 0.525, supporting
  0.699 and 0.796, garnish 0.645 and 0.586. No defining line is garnish, but 151 of 318 defining
  lines are only supporting (minced meat in a chili, cheese in a fondue, flour in a bread), and the
  LLM would be asked about 52 of them. Such a recipe can be rated too mildly: a problem without a
  substitute is Red only on a defining line. A lower threshold alone trades one mistake for the
  other (at 2.5: precision 0.600, recall 0.770), so the fix needs better signals.
- **Roles with the dish carrier (2026-12-22, `dish_carrier.py`):** comparing all lines by kind and
  weight brings defining to precision 0.721 and recall 0.723, supporting to 0.756 and 0.777. The
  default verdict equals the one with the hand-set roles in 164 of 207 recipes (152 before). The
  shares were tuned on this gold set, so the numbers are in-sample; the next audit measures fresh
  recipes, and also how often a line lifted from far below the threshold is wrong, because the LLM
  is never asked about those.
  Known weak spots to look at there: a liquid can still count as the main food when it outweighs
  everything else (a vegetable stew in 7.5 dl wine), and so can the flour of a very thin gravy.
- **Sides in the title (2026-12-22, `title_side.py`):** a food named only after "mit", "auf" or "in"
  no longer counts as defining by itself when the words before it are known to be a dish of their
  own: they name a line that a dish can be about (not a starch, a seasoning or an unknown word), or
  a dish complete by its name ("Brownies"). That brings defining to precision 0.772 and recall 0.731,
  supporting to 0.761 and 0.801, and the default verdict equals the one with the hand-set roles in
  174 of 208 recipes (165 before, none got worse). In-sample again. Everything not known keeps the
  title's word, so "Reis-Pilaw mit Mandeln", "Pancakes mit Ahornsirup" and "Entenbrust mit
  Orangensauce" stay too strict on purpose. So do the filling of a stuffed dish, a food in front of
  a starch ("Kartoffelgnocchi") and one the title says is missing ("Käsefreie Lasagne"). One line
  got stricter: without a defining line the heaviest one takes over, as the strawberries do in
  the meringues with cream.
  Two marks read the same role (ADR 0039): "in season" and the variety of the filled week go by the
  defining lines only, so "Salmon with asparagus" counts for neither its asparagus season nor as an
  asparagus dish. That is intended: what is served next to the dish neither makes it seasonal nor
  makes two dishes alike. A big share of asparagus still becomes defining by its amount.
- **More words for sides (2026-12-24):** dumplings, rösti and pilaf are starches ("Kartoffelknödel mit
  Spinat"), but a dumpling of meat, fish or fruit is the dish itself. "-füllung" is a filling. Pesto,
  gravy, jus, dressing, "-curry" and a cream sauce ("Senfrahm") keep the food in front of them ("Poulet
  mit Erdnusspesto"), but neither the pesto, curry powder or cream itself nor a colour ("in rotem
  Curry"). Cream named after a spice or herb is read as a topping. "Ohne …" is cut off to the end of
  the phrase, and "kohlenhydratarm" no longer reads as cabbage.
- **Fixed while building it:** "Hörnli", "Bucatini", "Grissini", "Bürli", English muffins and
  "Röstzwiebeln" had no gluten; "Thon", "Rotbarbe" and "Seeteufel" no fish; "Greyerzer" and
  "Vacherin" no milk; vanilla "Glace" was unknown; "Kalbsnuss" carried tree nuts and
  "Tamarindenpaste" soy; kimchi now may hold fish and shrimp, gravy celery, barbecue sauce
  mustard; "Sherryessig" no longer counts as sherry; "Vin Santo" and "Japonais" are known.

## Results

| Date | Recipes | Lines | No canonical name | Unknown to the KB | Wrong name (sample) | Doubtful flags | Missed hidden | Notes |
|---|---|---|---|---|---|---|---|---|
| 2026-12-09 | 100 (50 Fooby, 50 Betty Bossi) | 1087 | 0 | 271 lines unknown, 375 not on the histamine list; after the fixes 138 and 105 | 4 of 50; after the fixes 1 of 50 | 6 false (beer in "halbiert" 5, Maggi in "Formaggini" 1), 1 missed allergen (fish in "Eglifilets") | 2 (soy sauce in teriyaki sauce, aged cheese in pesto) | First run, details below |
| 2026-12-09 (b) | 80 Betty Bossi (other sample) | 851 | not counted | 89 lines unknown, 82 not on the histamine list; with the full SIGHI list 34 and 41 | not counted | not counted | not counted | Histamine coverage only, details below |
| 2026-12-09 (c) | same 80 Betty Bossi recipes | 851 | not counted | with the German 2024 list on top: 32 unknown, 35 not on the histamine list | not counted | not counted | not counted | Histamine coverage only, details below |
| 2026-12-10 | 105 (45 Fooby, 60 Betty Bossi, new sample) | 1193 | 0 | 63 lines unknown, 52 not on the histamine list | 2 of 50 | 2 false (egg in "Eierschwämme", molluscs in "Conchiglie"), 1 doubtful (gluten in "Lebkuchengewürz"), 1 missed (gluten in "Butterguetzli") | 2 (pesto and stock flakes behind a brand name) | First role count: 103 garnish lines of 100 g or 1 dl and more, details below |
| 2026-12-20 | 32 Chefkoch (most-rated hits of ten searches) | 377 | 0 | 6 lines unknown, 24 not on the histamine list | 15 of 377 before the fixes (stray brackets 11, size words 4), 0 after | 3 doubtful (white pepper shown as black, thyme shown under its wild-thyme entry, plain "Eis" only may contain milk) | 0 | No Green, so no false green; details below |
| 2026-12-22 | 102 (70 Betty Bossi, 32 Fooby, new sample) | 1034 | 0 | 40 lines unknown, 54 not on the histamine list | 14 of 416 different names | 2 false (gluten and nuts on potatoes, meat on edible flowers) | 2 (vegan yoghurt and vegan quark substitute) | Histamine too low on food preserved in oil or water; details below |
| 2026-12-31 | 102 (70 Migusto, 32 Fooby, new sample) | 1013 | 0 | 37 lines unknown, 87 not on the histamine list | not counted | 1 false (nuts in "Nuss-Schinkli") | 2 (pork in "Nuss-Schinkli", possible celery in "Bratenfond") | First Migusto sample: a size behind "à" stays in the name; details below |

## 2026-12-09: first run

**Sample.** 100 recipes drawn at random (fixed seed) from the recipe sitemaps of fooby.ch
and bettybossi.ch, read with the import's own scraper (robots.txt checked, 10 s apart on
Fooby as its robots.txt asks, 3 s on Betty Bossi), scored with the real ingest and the full
histamine list, nothing stored. Chefkoch answers every recipe page from a cloud machine
with HTTP 403 (its own CDN, not the network policy), so this run has no Chefkoch recipes;
the next run reads them through the browser extension or a home connection.

**What was wrong.**
- **False flags.** The trait word part "bier" matched "längs halbiert": five lines (new
  potatoes, plums, white and green asparagus, chicory) carried gluten, alcohol and the
  histamine of alcohol, and turned two recipes Red. "Maggi" matched the cheese "Formaggini".
- **Missed allergen.** "Egli" (perch) matched only as a whole word, so "Eglifilets" had no
  fish.
- **Histamine gaps.** The histamine list names many foods only through a general entry
  ("Pflanzenöle", "Zitrusfrüchte", "Küchenkräuter", "Gemüse (alle übrigen)"), and Swiss names
  ("Vollrahm", "Rüebli", "Speckwürfeli") found none. 375 lines were "not on the histamine
  list" and lemon juice, clementines and diced bacon rated Green.
- **Parser.** Swiss units ("Zweiglein", "Päckli", "Briefchen", "cm") and endings ("in
  Tranchen", "ohne Haut", "mit dem Grün", "aus der Mühle") stayed in the name, and
  "gesalzene, geröstete Pistazien" lost its noun to the comma rule.

**Fixed in the same PR.** Guard words for "halbier", "probier", "formaggi" and
"maggikraut"; "egli" as a prefix; everyday and Swiss names in the one histamine alias table
(`SighiProfileRepository.Aliases.cs`, whole name, or the last word of a longer name); Swiss
units and endings in the parser. Effect on the same 100 recipes with the default settings: 11 verdicts changed.
Two recipes were wrongly Red (now Yellow), seven were wrongly Green (now Yellow: lemon,
lime, bacon, nuts), one Green and one Yellow are now Red (clementines and bacon carry the dish).
These numbers were measured before the staple aliases of #477 and #481 merged into the same
table; mint and seed oils other than rapeseed, sunflower and corn were taken out of it then.

**Left for later** (rows in [ideas.md](../automation/ideas.md)):
- Spices the histamine list we have does not name: pepper (50 lines), nutmeg, cinnamon,
  caraway, sesame, baking powder. They need the full SIGHI food list (Needs the maintainer).
- "A oder B" lines (8 in 100 recipes) and "Salz, Pfeffer" are read as one name. ("A oder B"
  is rated by both alternatives since `either-or-lines`, see sources.md; "Salz, Pfeffer" and
  "Salz und Pfeffer" are the backlog row `split-and-lines`.)
- Sauces and spreads whose histamine comes from an ingredient: pesto (aged cheese), sweet
  chili sauce, tapenade, hummus. Done in `hidden-sauce-histamine`: alias to the defining
  ingredient's entry; harissa, sambal, gochujang, tzatziki, raita, guacamole and baba ganoush
  followed in `ready-sauces-more`. Ajvar stays a gap (peppers alone or with aubergine).
- Roles were not counted by hand in this run; the next run should sample 50 defining and
  garnish lines.

## 2026-12-09 (b): full SIGHI food list

**Sample.** 80 recipes drawn at random (fixed seed) from the Betty Bossi recipe sitemap, read
3 s apart, scored with the real ingest before and after, nothing stored. Only the histamine
coverage was counted.

**Change.** The private histamine list now also carries the full SIGHI food compatibility
list (2014) where the 4-page leaflet is silent: 240 → 1203 entries (spices, additives, single
meats, fruits and vegetables). The leaflet wins wherever it rates a food, also through a
group entry, so onion, wheat flour or pork keep the leaflet's rating; 40 names where the two
lists differ were left to the leaflet. More everyday names point to the leaflet's entries
(pork cuts, minced meat, pasta, doughs, black tea, offal).

**Effect** (same code, old and new list). Lines with a gap 171 → 75 of 851 (unknown 89 → 34,
not on the histamine list 82 → 41). Verdicts with the default settings: 7 of 80 changed, 6
Yellow → Red (rhubarb and plums uncertain and defining, chickpea flour, liquorice, green curry
paste, pepper), 1 Green → Yellow.

**Left for later.**
- Not on either list: cloves, capers, lemongrass, star anise, pine nuts, cress; stay a gap.
- Products and doughs with ingredients that vary (bread, pizza dough, mayonnaise, ready
  stock powder, sugar decorations): a gap until hidden ingredients cover them.
- Role: "wenig Pfeffer" became defining because the title names "rosa Pfeffer".

## 2026-12-09 (c): German SIGHI list 2024

**Sample.** The same 80 Betty Bossi recipes as run (b), scored with the real ingest before and
after, nothing stored.

**Change.** The private histamine list now also carries SIGHI's current German food
compatibility list (version 2024-08-29) and ranks it first: 1203 → 1932 entries. It changes 16
leaflet ratings and 16 ratings from the 2014 list, for example yeast (avoid → well tolerated),
garlic (well tolerated → uncertain) and mushrooms (uncertain → avoid). Two rows stay out for now:
coconut (incl. coconut milk) and lactose-free milk, which the 2024 list rates "1". The swaps
"coconut milk for crème fraîche or cream" and "lactose-free milk for raw milk" claim a histamine
fix, and the demo recipe and its E2E tests rely on the first; both need rework before those rows
can come in.

**Result.** Gap lines 75 → 67 (unknown 34 → 32, not on the histamine list 41 → 35). Five recipes
went from "with adjustment" to "does not fit" and one from "fits" to "with adjustment", all
through the new list (same code before and after).

## 2026-12-10: roles and a new sample

**Sample.** 105 recipes drawn at random (seed 20261210, other recipes than the runs of
2026-12-09) from the recipe sitemaps of fooby.ch (45, 10 s apart as its robots.txt asks) and
bettybossi.ch (60, 3 s apart), read with the import's own scraper, parsed and scored with the
real ingest and the full histamine list, without the LLM role tie-breaker, nothing stored.
Swissmilk is not reachable from the cloud (network policy), Chefkoch still answers 403.

**Coverage.** No line without a canonical name. 115 gap lines of 1193 (63 unknown, 52 not on
the histamine list), against 243 of 1087 after the fixes of the first run; 23 recipes have an
unknown and 15 a histamine gap on a defining or supporting line. Most frequent gaps: fleur de
sel (6), lemongrass, saffron, raw egg white, capers, passion fruit, cress, buckwheat flour,
gingerbread spice, pear juice, Freiburger Vacherin, cantuccini; single lines include salsiz and
smoked ribs (cured or smoked meat, a likely histamine "avoid"), miso, mayonnaise, mango chutney,
paneer and several bakery names (Brötli, Parisettes, Sablé). Two wrong canonical names in a
50-line sample: a shop brand kept in the name ("Fine Food Sablé pur beurre") and adjectives kept
("selbst angesetzte Sauerteigkultur"); brands also hide pesto and stock flakes from the
hidden-ingredient table.

**Flags.** "Eierschwämme" (chanterelles) carry egg and "Conchiglie" (shell pasta) molluscs:
both false. "Lebkuchengewürz" carries gluten (doubtful for a spice mix); "Butterguetzli" carries
milk but misses gluten.

**Roles (first count).** 749 of 1193 lines are garnish, 352 supporting, 92 defining. In a
sample of 25 garnish lines about ten look wrong: 1.5 l chicken stock in a soup, the prawns of a
prawn soup, the smoked salmon of salmon rolls, the escalopes of "Plätzli an Traubensauce", the
cod of a fish pie, cream, wine and yoghurt in sauce amounts. In a sample of 25 defining lines
two or three look doubtful (breadcrumbs, a curry powder). Over the whole sample, 103 garnish
lines weigh 100 g or 1 dl or more; 61 of them are flagged for the default settings, in 45
recipes. A garnish line can be left out, so those recipes are rated too mildly. Two causes in
`structural_role.py`: the relative amount divides raw numbers without units ("7 dl" counts 7,
"300 g" counts 300), and step mentions and the title look only for the full canonical name
("gemüsebouillon" is not found in "die Bouillon dazugiessen", "riesencrevetten" not in
"Crevettensuppe", "geräucherter lachs" not in "Lachsbrötchen").

**Verdicts** with the default settings: 76 Yellow, 29 Red, none Green; black pepper (avoid on
the histamine list) alone sits in 38 recipes, lemon, garlic and stock in many more.

**Left for later** (rows in [ideas.md](../automation/ideas.md)): `role-amount-units`,
`role-name-matching`, `audit2-false-flags`, `kb-audit2-unknowns`, `brand-words-out`,
`bakery-words`, `non-food-lines` (wooden skewers are an unknown line today).

## 2026-12-20: Chefkoch

**Sample.** 32 recipes from chefkoch.de, the most-rated hits on the first result page of ten
searches (tomato sauces, cheese and cream, fish, soups, baking, Asian with soy or fish sauce,
vinegar salads, chocolate and nut desserts, vegetarian, stews). Fetched from the maintainer's
machine (the cloud gets 403), robots.txt respected (`/rs/s0/<term>/Rezepte.html` and plain
recipe pages only), at least 5 s apart, only the JSON-LD ingredient lines kept, nothing stored
in the repository. Parsed and scored with the real ingest and the full histamine list, without
steps (the JSON-LD steps were not kept), so step-based roles are weaker than in an import.

**Parser (fixed here).** Chefkoch nests notes in brackets ("Milch (ca. 250–500 ml (je nach
Sauce))"): the inner bracket left a ")" in 11 canonical names (milk, cheese, tortelloni,
cream cheese, chocolate, stock, seeds, mushrooms) and some of them lost their entry. Size
abbreviations "m.-große" and "kl. Dose" stayed in 4 names, and "kl." in front of the unit hid
the unit. Both fixed in `parse_ingredients.py`; 0 such names after the fix.

**Knowledge base (fixed here).** Stock cubes and powders in a compound ("Gemüsebrühwürfel",
"Hühnerbrühpulver") were a histamine gap: the linking form drops the e of "Brühe". The
compound head now tries it, so they take the stock entry (Avoid). Flavoured ice cream
("Vanilleeis", "Schokoladeneis", "Softeis", "Eiscreme" …) had no milk at all; it now contains
milk with high lactose. Plain "Eis" stays "may contain" (it can be ice cubes).

**Verdicts** with the default settings: 16 Yellow, 16 Red, none Green (black pepper, lemon,
stock and tomato as before). Red recipes checked by hand: 15 are right (tomato, lentils, tuna,
soy, chocolate, vinegar, stock or fish sauce carry the dish, or three supporting lines go
without a swap), 1 is doubtful: an optional "evtl. Senf (oder Salatkräuter)" line is defining
in a potato salad. Two more role errors leave the verdict as it is: 1 EL broth powder is
defining in a lasagne, and 200 g grated cheese and 150 ml cream are garnish there.

**Allergens** checked by hand on all lines: fish sauce, oyster sauce (molluscs), peanuts, egg,
tofu (soy), soy sauce (gluten, soy), Butterkeks (gluten, milk), pistachio, mustard, celery,
beer (gluten), almond aroma: all found. No missed allergen except the ice cream above.

**Roles (fixed afterwards, `audit3-roles-optional`).** A line marked as optional ("evtl.",
"nach Belieben", "(optional)") is at most supporting. The doubtful Red came from the prefix
title match: "salat" of "Salatkräuter" in "Kartoffelsalat". A broth compound's prefix must keep
its broth root, so neither "Gemüsebrühe" nor "Gemüsebrühpulver" matches "Gemüselasagne". A line
weighed or measured at 100 g or 1 dl and more is never garnish, also without steps, unless it
is optional; counts and containers ("1 Zitrone", "1 Kistchen Kresse") keep their place. The cases are in `ingest/tests/fixtures/golden_roles.json`.

**Left for later** (rows in [ideas.md](../automation/ideas.md)): `audit3-display-names`,
`audit3-gaps`.

**Gaps (`audit3-gaps`).** Rated through the list entry whose wording covers them: Rapskernöl
(Rapsöl), Koriandergrün (Küchenkräuter, like "Koriander"), Peperoncini (Scharfe Gewürze, like
"Peperoncino"), Schokostreusel (the listed chocolate sprinkles) and Vanillepuddingpulver (its
vanilla flavouring; the rest is starch). "Eis (Vanille)" and the other flavour brackets the
knowledge base has as ice cream now read as that ice cream. Left open on purpose, because no
entry's wording covers them: Zitronengras and Safran (as in the 2026-12-10 run), Galgant (not
ginger), Kaffir-Limettenblätter (leaves, not the fruit), Sprossen (the sprout is not named),
gemischte Kerne (a mix: sunflower seeds avoid, pumpkin seeds well tolerated), Austernsauce
(the oyster entry is fresh oysters) and Saucenbinder (recipes differ by brand).

## 2026-12-22: everyday names (source C4)

No recipe sample: 483 everyday ingredient lines and 192 regional or ready-made names, written
for this check, plus every name and alias of the histamine list, sent through parser and
rating with the full list.

| | Count |
|---|---|
| Everyday lines | 483 |
| with a histamine gap ("Ungeprüft") | 65 |
| known to no list | 21 |
| Names of the histamine list and its aliases without any allergen or lactose entry | 1,023 |

- **Missed allergens, rated as checked.** Most of the 1,023 names are plain foods, oils and
  additives, but about 45 carry an allergen or meat: "Spätzli" and "Knöpfli" (gluten, egg), "Obers" and
  "Topfen" (milk, lactose), "spanische Nüssli" (peanut), "Humus", "Krevetten", "Mahi Mahi",
  "Coppa". `GapOf` treats a histamine entry as proof that the allergens were looked at, so
  such a line can be Green. Rows `silent-allergens` and `allergen-checked-gap`.
- **False allergens.** "Butternusskürbis" as milk and nuts, "Eiertomaten" as egg, spice mixes
  named after a dish as meat. Row `false-allergens-compounds`.
- **Gaps by spelling.** "Cheddarkäse", "Pancetta", "Cashewkerne" and others miss an entry the
  list has. Rows `everyday-names-histamine`, `unknown-names-allergens`, `everyday-gaps-plain`.

## 2026-12-22 (b): fourth sample

**Sample.** 102 recipes drawn at random (seed 20261222) from the recipe sitemaps of
bettybossi.ch (70, 3 s apart) and fooby.ch (32, 10 s apart as its robots.txt asks), read with
the import's own scraper, parsed and scored with the real ingest and the full histamine list,
without the LLM tie-breaker, nothing stored. Rated twice: on `master`, and with eight open
knowledge PRs (#821, #824, #827, #831, #832, #833, #836, #842) merged in, so a finding is only
entered when none of them fixes it. The names were read through by hand once, the doubtful ones
sent through the rating again together with about 180 similar lines of our own.

| | `master` | with the open PRs |
|---|---|---|
| Unknown lines | 40 | 30 |
| Not on the histamine list | 54 | 63 |
| Allergens not checked (new kind of #821) | – | 24 |
| Verdicts (Green / Yellow / Red, default settings) | 3 / 48 / 51 | 1 / 50 / 51 |

- **Histamine too low.** On "X in Y" the lookup takes the last word: "Thon im Salzwasser" (two
  tins, the defining line) rates as well tolerated, and so do "getrocknete Tomaten in Olivenöl"
  and "Rohschinken in Butter" from the similar lines. Tuna under its Swiss name finds its entry
  only as the bare word. Rows `food-before-in`, `thon-histamine-names`.
- **Missed allergens.** "Vegan" and "pflanzlich" take the milk away and say nothing about soy,
  nuts or gluten: at most a histamine gap, often none. Row `vegan-products-allergens`.
- **False allergens.** Examples in brackets are read as ingredients: the potato variety
  "Granola", the daisy "Gänseblümchen" (goose). Row `bracket-examples-traits`.
- **Not checked, but plain.** All 24 lines of the new gap kind are plain foods (salted water 7,
  coarse sugar, grapes, snack cucumbers, "Basmatireis oder Parfümreis"); two of the three Green
  recipes, both rightly Green, lose their verdict to them. Row `audit4-allergen-free`.
- **Names.** Rare fractions (⅕), "je 1 gelbe und rote", states without a comma ("entgrätet",
  "am Stück") stay in the name. Row `parser-names-audit4`; remaining gaps in `audit4-gaps`.
- **Gaps (`audit4-gaps`).** Swiss cuts ("Rindshuft", "Kalbsbrust", "Entenbrüstli") rate as the
  fresh meat, "-würfeli" and a hyphenated "-Pulver" as the food before them, and the other names
  through the entry that covers them (source GAP). Left open on purpose: peanut and sesame oil
  (the list rates both seeds unfavourably and names several oils apart), ice cream, shirataki, sugar
  eyes, sourdough extract, and baby-leaf salad, which some shops mix with spinach and rocket.
- **Roles.** No garnish line of 100 g or 1 dl and more any more (103 on 2026-12-10); 22 recipes
  have no defining line. Row `role-defining-recall`.

## 2026-12-24: wordings that sound certain (source C4)

No recipe sample: about 400 ingredient lines of our own and the names of all 290 substitutes the
app offers, sent through parser and rating on `master` with the full list.

- **Missed allergens, rated as checked.** A free-from word that introduces a stand-in is taken for
  the food in front: "Butter (vegan: Margarine)" names no milk, "Mehl (glutenfrei: Reismehl)" no
  gluten, "Eier (vegane Variante: Apfelmus)" no egg. Row `free-word-of-the-stand-in`.
- **Histamine too low.** Aged beef rates like fresh beef in every usual spelling, and "od.",
  "evtl." and "optional" between two foods lose one of them. Rows `aged-meat-histamine`,
  `joiner-words-short`; fish of the day before still counts as possibly very fresh
  (`day-before-not-fresh`).
- **Substitutes the app offers but does not know.** 13 of 290 are unknown as an ingredient. Row
  `offered-swaps-known`.
- **Open mixes.** About 15 names such as "TK-Gemüsemischung" or "Salatsauce" are unknown and name
  no possible allergen, their neighbours do. Row `open-mix-names`.

## 2026-12-31: fifth sample, first time Migusto

**Sample.** 102 recipes drawn at random (seed 20261231) from the recipe sitemaps of
migusto.migros.ch (70, 3 s apart) and fooby.ch (32, 10 s apart as its robots.txt asks), read with
the import's own scraper, parsed and scored with the real ingest and the full histamine list,
without the LLM tie-breaker, nothing stored. Rated once on `master` and once with the size behind
"à" taken off the lines, to see what that alone changes.

| | `master` | without "à 200 g" |
|---|---|---|
| Unknown lines | 37 | 27 |
| Not on the histamine list | 87 | 72 |
| Allergens not checked | 7 | 8 |
| Recipes without any gap | 34 | 41 |
| Verdicts (Green / Yellow / Red, default settings) | 0 / 46 / 56 | 0 / 43 / 59 |

- **Sizes behind "à".** "1 Aubergine à ca. 200 g" keeps the size in its name and finds no
  histamine entry: 28 lines in 21 recipes, 26 with a gap, three recipes Yellow instead of Red. Row
  `size-behind-a`.
- **Missed and false allergens.** Two lines of 1,013: "Nuss-Schinkli" (a cut of ham) names nuts and
  no pork, "Bratenfond" no possible celery. Rows `nut-cut-is-meat`, `fond-holds-celery`.
- **Names.** Footnote marks ("Gewürznelken*"), small forms ("Pouletflügeli", "Schinkenwürfeli") and
  harmless words ("Oliven ohne Stein") keep known foods from their entry. Rows
  `footnote-marks-in-names`, `little-forms-of-names`, `plain-words-around-food`, `names-audit5`.
- **Roles.** Every recipe has a defining line now (22 had none on 2026-12-22). One garnish line of
  100 g and more besides water: a salmon fillet with its 600 g in brackets. Fat for frying is
  defining when it shares a word with the title. Rows `piece-weight-in-bracket`,
  `tin-and-topping-not-defining`.
