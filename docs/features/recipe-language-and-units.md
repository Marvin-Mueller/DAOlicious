# Recipe language and units

Decision: [ADR 0080](../adr/0080-german-metric-recipes-and-display-measures.md). Languages of the UI and the
translated recipe texts: [ADR 0008](../adr/0008-multilingual-ui.md).

## What people see
- **Import in any language.** A recipe read from photos, screenshots, a PDF, pasted text, a
  post or a recipe page in English (or any other language) arrives in German with metric
  measures: "1 cup mushrooms" becomes about "70 g Champignons", "1 tbsp" becomes "1 EL",
  "350 °F" becomes "180 °C". The draft review says "Übersetzt und umgerechnet" above the
  fields, so the person checks the amounts. Cups and imperial measures are read by the
  source's convention (address such as .co.uk, .com.au or .jp, language, wording), US when
  nothing says otherwise: US cup 240 ml; UK pint 570 ml and fl oz 28 ml; metric cup
  (Australia, New Zealand, Canada) 250 ml with the Australian tablespoon of 20 ml; Japanese
  cup 200 ml and rice cup (gō) 180 ml. The rules live in `llm_translate.GERMAN_METRIC_RULES`;
  changing them means bumping `GERMAN_RULES_VERSION`. After saving, the recipe is rated like any
  other and shown in the app language through the normal recipe translation.
- **Settings → "Sprache und Masse"**: the language list and below it a segmented control
  *Metrisch (g, ml, °C)* | *US (Cups, oz, °F)*, per device (cookie `dao-masse`, default metric). The row shows both
  ("Deutsch · Metrisch").
- **US**: the amount column of the recipe page and the cooking mode shows ounces and
  pounds for weights (pounds from 2 lb, so 500 g reads "18 oz", not "1 lb"), teaspoons, tablespoons or cups for volumes
  (by size: below 15 ml, below 60 ml, else cups), in quarters and thirds below 10, whole
  numbers above. Oven pairs ("200/180 °C" for conventional and fan) convert both numbers;
  negative temperatures (freezer) stay. In the steps, amounts with a weight or volume unit ("200 g Mehl") and oven
  temperatures (°F, to 25 from 300 °F) follow too. Spoons,
  pinches and pieces stay; so does anything the converter cannot read.
- **Metric**: stored amounts as they are; US amounts left in older rows ("1 cup", "8 oz")
  show in ml and g, °F in steps in °C.

## Rules and limits
- Stored text, flags, roles and amounts are always German and metric; conversion is display
  only (`Measures`, `AmountLine`, `RecipeSteps`, cooking mode).
- Steps convert only a number directly followed by a unit (g, kg, ml, l, dl, cl, oz, lb,
  cups); "10 Gramm" or "3 mm" stay.
- No cups for solids in US mode: that needs a density per food (ingest knowledge).
- Printing a recipe prints the recipe page, so it follows the device's measures too.
  Shopping list, week plan, pantry and shared recipe texts stay metric on purpose: packs in
  the shops are metric, and the list adds amounts up across recipes.
- Recipes stored in another language before 2026-12-12 stay as they are; importing them
  again brings them into German.

## Rejected
- An "Imperial" display option (2026-12-12): UK recipes and shops are metric today; imperial
  measures matter only when reading old or British sources, which the import converts.
