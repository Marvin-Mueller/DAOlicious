# 0032. Products as one-line-per-ingredient recipes

- Status: accepted
- Date: 2026-12-08

## Context

Wish 13 (product scanner, [`big-directions.md`](../plans/big-directions.md#13-product-scanner-in-the-shop)): in the
shop a person scans a barcode and sees per person of "Today for" whether the product fits.
Products come with an ingredient list, not with roles, amounts per serving or substitutes.
The rating must stay the same as for recipes (same knowledge base, same `VerdictRule`, same
"why"), the runtime must stay read-only and offline from the network (ADR 0001), and the answer
must never be better than the data behind it (no medical promise).

## Decision

1. **Source: Open Food Facts, fetched at ingest.** An unknown barcode starts an import job
   (`ImportJobKind.Product`, same queue and worker as link imports, ADR 0011). The Python job
   calls the product endpoint of the Open Food Facts API v2 for exactly this barcode, with a
   User-Agent naming the app and its repository, a 10 s timeout and at most one call per scan
   (well below the published read limit). No search calls, no bulk download, no shop sites
   (rejected.md 2026-12-07 stays).
2. **A product is a recipe whose every line is load-bearing.** The job takes the German
   ingredient text (`ingredients_text_de`), splits it into lines along the label's structure
   (top-level ingredients, sub-ingredients in brackets as their own lines), canonicalises and
   flags each line with the same knowledge base and the same C# scorer as a recipe line, with
   role `Defining` (load-bearing) and no substitute (you cannot take an ingredient out of a product).
   `VerdictRule` then needs no change: a problematic line is Red, everything else Green.
   Yellow appears only through "small amounts are fine" (ADR 0028, stage 13d).
3. **Storage: a `products` table in `recipes.db`**, written only by the ingest, read only by the
   runtime through `IProductQuery` (like `IRecipeQuery`): barcode (GTIN, normalised to 13 or
   14 digits, key), name, brand, quantity, ingredient lines with `flags_json` and
   `flags_version`, `traces` (the "may contain" list as canonical names), `coverage`
   (recognised lines ÷ all lines), `state` (`ok`, `no-ingredients`, `other-language`,
   `not-found`), `source_modified` (the product's last change at Open Food Facts) and
   `fetched_at`. Contract change in stage 13b with the `change-schema` skill (ADR 0026).
   No product images are stored.
4. **Never Green on missing data.** The runtime answer (`ProductAnswer`, pure domain) is
   `Unknown` instead of a traffic light when the state is not `ok` or a line could not be
   recognised; it names what is missing ("Zutatenliste fehlt", "nicht erkannt: …") and says
   "check the label". A Red line wins over unknown lines (one known problem is enough).
5. **Label order decides the amount class (stage 13d).** Only percentages printed on the
   label count. An ingredient with a declared share has that share; an undeclared ingredient
   listed after a declared one has at most the last declared share before it (EU labelling
   lists ingredients in descending order). With the serving size from the product, the upper
   bound gives grams per serving and `TraitDoseRule.Classify` decides `small`/`large`. Open Food
   Facts' estimated percentages are never used ("nothing turns small by guessing", ADR 0028);
   without a declared bound or serving size the class is `unknown`.
6. **Traces change the light only for someone who avoids traces too.** "May contain" is shown
   as its own line above the "why" for every avoided allergen it names. Whether a person avoids
   traces too is a per-trait option inside the trait ([ADR 0029](0029-intolerance-settings-that-scale.md)):
   the mask `IntoleranceSettings.TracesToo`, offered for the EU allergens, the single nuts,
   legumes and the single pulses, wheat, rye, buckwheat and pine nuts, and counting only for avoided traits (a family covers its members, so a "nuts" trace
   counts for someone who avoids hazelnuts traces too). For such a person a named trace makes the
   product Red, also when the list is missing or not recognised, and the trace becomes a "why" row
   instead of its own line (`TraceRule`, pure). A "may contain" statement inside the ingredient text is read the same way and
   never rated as an ingredient; where its end or a word in it is unclear, the text stays in the list
   and counts as contained (`label_traces.py`). A note that the factory also processes an allergen
   ("Hergestellt in einem Betrieb, der auch Nüsse verarbeitet") is such a statement too. Traces of
   gluten are not traces of wheat: for someone who avoids wheat alone the answer says that they can
   be, and the light stays. When the statement names the grain ("Roggen", "Gerste", "Hafer") and leaves no other
   open, `traces` holds `Rye`, `Barley` or `Oats` next to `Gluten`, and that note stays away. Rye is a trait
   of its own, so it is stored in an open statement too ("rye and other cereals"), next to `Open`; the note for
   someone who avoids rye alone works the same way. Recipes have no "may contain" list and never change.
7. **Re-rating and freshness.** A rules update re-rates products and label photos on the next start
   like recipes (ADR 0019), without fetching (`product_rerate.py`). A row keeps the answer it was read
   from (`source_json`, schema 19), so new rules also split the list, read the traces and count the
   amounts anew. An older row has only its lines: its names and flags follow the rules, its traces stay
   as read, and its serving size is worked out from a printed share where it can be, as the most the
   rounded grams can stand for, so never below the real one; otherwise nothing in it counts as a small
   amount until the product is fetched again. An older row whose lines were all heated by name stays
   heated until then too. A scan of a product fetched more than 30 days ago
   shows the stored answer at once and starts one background refresh.
8. **Scanning in the PWA, decoding on the device.** The camera image never leaves the phone.
   `js/pages/scanner.js` uses the native `BarcodeDetector` where present and otherwise the
   `barcode-detector` polyfill (MIT, on `zxing-wasm`, MIT, on ZXing-C++, Apache 2.0), vendored
   under `wwwroot/lib/barcode/` and loaded only when the scan sheet opens. The WebAssembly file
   is served by the app itself, never from a CDN. Formats: EAN-13, EAN-8, UPC-A, UPC-E.
   Typing the number is always possible (camera denied, no camera, accessibility).
9. **Lactose-free products (stage 13b).** A lactose-free milk or yoghurt lists "Milch" (and
   lactase) like the regular one; with every line load-bearing it would be Red, wrong for the
   products lactose-intolerant people buy most. The job therefore recognises a lactose-free
   claim from any of: the Open Food Facts labels `en:no-lactose` or `en:lactose-free`,
   "laktosefrei"/"lactosefrei" in the product name, or "Laktase"/"Lactase" in the ingredient
   list. A recognised claim sets the lactose load of the dairy lines to `None`, exactly like
   the `laktosefrei` qualifier in a recipe line; it changes nothing else: the `Milk` allergen
   trait and every histamine flag of those lines stay (a lactose-free yoghurt is still
   fermented). Without a claim the dairy lines keep their normal load.
10. **Attribution and licence.** Every answer shows "Daten: Open Food Facts" with the data date;
   help and privacy page name the source and its licence (ODbL for the database, DbCL for
   the contents). The `products` table is a derived database: before the app is public
   (wish 17f) it must be offered under the ODbL, which only means publishing the product rows
   on request; noted for 17f.

## Consequences

- One rating path for recipes and products; a knowledge-base fix reaches both.
- Products depend on crowd-sourced data that can be stale or wrong. The answer always shows
  the data date and "check the label"; this is the main limit and stays visible.
- Additives matter more on labels than in recipes (benzoates, glutamate, colourings on the
  SIGHI list). Stage 13b adds the E numbers the list rates to the knowledge base; until an
  additive is known, its line makes the answer `Unknown`, never Green.
- Swiss products often carry German, French and Italian texts; only the German text is rated.
  A product with only French or Italian text is `Unknown` ("Zutaten nur auf Französisch").
- About 1 MB of WebAssembly is downloaded on the first scan; the service worker caches it then
  (ADR 0017), not on install.
- Scanning needs a connection for unknown barcodes; offline the sheet says so and the typed
  number is not queued.
- An architecture test that `DAOlicious.Web` evaluates products only through `VerdictRule` is
  wanted; the automation cannot change `tests/DAOlicious.Architecture.Tests`, so it is listed
  for the maintainer in the 13b PR.

## Rejected alternatives

- **Looking products up from the runtime** (the app calls Open Food Facts while the person
  waits): network on the read path, against ADR 0001; the job adds a few seconds once per
  barcode.
- **Taking Open Food Facts' allergen tags or its own "may contain" analysis as the rating:**
  a second rating path with other rules than ours; we use only its ingredient text and traces.
- **A separate product rule set** (Green/Yellow/Red with its own thresholds): two rule sets
  drift; products fit the recipe model with every line load-bearing.
- **Estimated percentages for the amount class:** turns lines "small" by guessing.
- **A JavaScript-only decoder (QuaggaJS, html5-qrcode):** weaker on small EAN codes in poor
  light, and html5-qrcode is unmaintained; the ZXing WebAssembly reader is the common choice.
- **Camera frames sent to the server for decoding:** needless upload of images from inside
  people's homes and shops.
- **A "Scan" tab:** the tab bar is full and scanning belongs to the shopping trip (plan,
  section "Fit").

## Addendum (2026-12-08, stage 13c)

- **Decoder:** the app vendors `zxing-wasm` (its `reader` build, MIT, on ZXing-C++, Apache
  2.0) directly instead of the `barcode-detector` polyfill on top of it: the same decoder
  without the polyfill layer and its ES-module loading, one small script plus the `.wasm`
  under `wwwroot/lib/barcode/` (versions in its README). The native `BarcodeDetector` still
  comes first. The Content Security Policy allows `'wasm-unsafe-eval'` for it (no JavaScript
  eval) and the Permissions Policy allows the camera for the app's own origin only.
- **Compound ingredients:** a compound line whose bracketed lines are all recognised
  ("Gewürze (Pfeffer, Muskat)") does not make the answer "not sure" by itself; its contents
  are known (`ProductAnswer`).
- **Re-rating after a rules update** (item 7) is not built yet: stored products keep their
  rating until the 30-day refresh fetches and rates them again. Tracked as an idea for later.

## Addendum (2026-12-08, stage 13d)

- **Amount class as recipe amounts:** the ingest turns item 5 into grams per serving and hands
  them to the unchanged scorer as `g` amounts of a one-serving dish, so `TraitDoseRule`
  classes (and sums) product lines exactly like recipe lines. `product_doses.py` holds the
  bound: a printed share counts, also as a bracket holding only a percentage ("Honig (2 %)");
  an unprinted line has at most the smallest share printed before it; a bracketed line has at
  most its compound's share (its own percentage may be a share of the compound). Lines before
  the first printed share and products without a serving size in grams (`serving_quantity`
  with unit `g`, or grams in `serving_size`; never millilitres) stay `unknown`.
- **Yellow, not Green:** a line lifted by "small amounts are fine" makes a product Yellow
  (`ProductAnswer.Lifted`), with the line as the reason. Unlike a recipe, the amount holds for
  the producer's serving, and more than one serving can be too much; the answer says so.
  Problems and unrecognised lines still win, in that order.
- Stored products get the classes with their next fetch (item 7, re-rating not built yet);
  until then their lines have no amount and count in full.

## Addendum (2026-12-09, `scanner-label-photo`)

- **Second source: the household's own label photo.** When Open Food Facts does not know a
  barcode or has no German ingredient list, the answer offers "Photograph the label". The photo
  becomes a draft folder (`kind.txt` = `label`, ADR 0011) and the ingest reads it with one
  Claude request (`label_extract.py`) into name, brand, size, the German ingredient list as
  printed and the "may contain" allergens. The photo is deleted once read. Nothing is rated
  before a person has checked and saved the text in the scan sheet; then `product_import
  --label` rates it exactly like an Open Food Facts list (same splitting, same scorer, same
  lactose-free claim rules) and stores it in `product_labels` (schema 13), one row per
  household and barcode.
- **A label belongs to its household.** `products` is shared by every household of the shared
  DB; a label row is not. Only the household that photographed and checked the label sees its
  answer (`SqliteProductQuery` with the household, ADR 0036); another household still gets the
  Open Food Facts answer and can photograph the label itself. Deleting a household deletes its
  label rows. A checked text (or a typo in it) never becomes another household's traffic light.
- **Never over a German list.** Both routes (`/shopping/label`, `/shopping/label/save`)
  and `product_import --label` refuse a barcode whose Open Food Facts row is rated from a German
  list (`state = ok`), so a stale sheet or a hand-made request cannot replace it.
- **The answer names its source:** a label row says "From your label photo" with the save
  date instead of "Daten: Open Food Facts".
- **Refresh:** the 30-day refresh still asks Open Food Facts and never touches label rows. Once
  Open Food Facts has a German list, the read side shows that list again (it wins over the
  household's label); until then the checked label stays the answer.
- **Serving size from the photo** (`label-serving-size`): the photo is also read for the
  serving as printed ("Portion 30 g", usually the nutrition table's "per serving" column),
  never estimated. It is a field of the check form like the list, because its grams decide
  the amount class of item 5; `product_import --label` reads it with the same
  `serving_grams` rules as Open Food Facts' `serving_size` text. Without a printed serving
  in grams the amount class stays `unknown`, as for Open Food Facts.

## Addendum (2026-12-22, `scan-unchecked-allergens`)

Item 4 also covers a line whose histamine is known but whose allergens and lactose nobody checked (the
stored gap `allergens`, [ADR 0070](0070-knowledge-gaps-as-flags.md)): the answer is "not sure" for the
people that gap counts for (`KnowledgeGapRule`) and names the line apart from the unrecognised ones.
Known problems still win. Two exceptions to the rules above:

- Brackets do not settle such a line. A name nobody recognises ("Gewürze (Pfeffer, Muskat)") counts as
  known once all its contents are, but the brackets of "Aroma (Vanille)" or "Hefeextrakt (Hefe, Salz)"
  do not list everything in it, so the line itself stays unchecked.
- On a product with a lactose-free claim (item 9) the gap counts only for people who avoid a trait, and
  the answer then says that the allergens are not checked, without lactose.

Products rated before flags version 10 get the gap with their next fetch.

## Addendum (2026-12-24, `additives-checked`)

A label has to name every EU allergen wherever it comes from (source LBL), so on a full ingredient list
(`full_label`) two frequent lines no longer leave the allergens open (`LabelKnowledge`, ingest only):

- A flavouring ("Aroma", "natürliches Vanillearoma") or yeast extract without a named allergen gets the gap
  `unlabelled`: it counts only for people who avoid something a label need not name, such as meat, alcohol,
  salicylates or a FODMAP group (`LabelledTraits`), and the answer names it apart (`ProductAnswer.Unlabelled`).
  An allergen in its brackets is a line of its own.
- Yeast extract is not simply checked: the label settles its allergens, but it holds salicylates (source SAL).
  Vegetarians and vegans see it as open too, although it holds nothing of animal origin: a gap has no list
  of traits, and "not sure" is the safe side.
- Only these printed names, word for word. "Nougataroma" names its food and the lists do not know it, so it
  stays unchecked, and so does any line with a word more.

Modified maize, waxy maize and tapioca starch are checked for every line, in recipes too (`allergen-free.json`).

Rejected: "may contain meat, alcohol, …" on every flavouring, which would make most products Red for these
people instead of "not sure". A reader that does not know the gap reads `unknown`. Stored products change
with their next fetch.

## Addendum (2026-12-22, `native-scanner`)

The native app scans with the system's own camera functions (AVFoundation on Apple devices, Google's
code scanner on Android) instead of the web's barcode reader. Everything behind the number stays as
decided here: the server looks the product up at ingest and stores it with flags, the app gets them
through `/api/app/v1/products/{barcode}` and rates them on the device with the same `VerdictRule`.
The picture never leaves the phone; on Android, Google Play services read the barcode on the device.

## Addendum (2026-12-23, `scan-our-product`)

When a scanned product is Red, the web answer names the household's own product of the same kind
(kept from an earlier scan, wish 11c), and a tap opens that product's full answer. The bar is that of
item 4: the own product is rated from its stored label for the same people and is named only when it is
Green without a "may contain" note that concerns them. A product typed by hand has no label, so the app
says nothing about it. "Same kind" compares main words (`OwnProductMatch`): "laktosefreie Milch" for a
scanned "Vollmilch", not for "Milchschokolade", "Alpenmilch Schokolade" or "Keks mit Milch". A word
behind the main word counts against a match unless it is known to only describe it ("Vollmilch UHT"),
so an unknown brand or variety behind it names nothing. Two limits stay: a food outside the short list
of those that name their flavour behind them ("Croissant Vollmilch") and a compound of another kind
("Erdnussbutter" for "Butter") still match; the row shows the product by name. Products of other households or
from Open Food Facts at large are not suggested.
