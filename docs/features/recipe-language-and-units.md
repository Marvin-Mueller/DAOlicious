# Recipe language and units

Decision: [ADR 0080](../adr/0080-german-metric-recipes-and-display-measures.md). Languages of the UI and the
translated recipe texts: [ADR 0008](../adr/0008-multilingual-ui.md).

## What people see
- **Import in any language.** A recipe read from photos, screenshots, a PDF, pasted text, a
  post or a recipe page in English (or any other language) arrives in German with metric
  measures: "1 cup mushrooms" becomes about "70 g Champignons", "1 tbsp" becomes "1 EL",
  "350 °F" becomes "180 °C". The draft review says "Übersetzt und umgerechnet" above the
  fields, so the person checks the amounts. After saving, the recipe is rated like any
  other and shown in the app language through the normal recipe translation.
- **Settings → "Sprache und Masse"**: the language list and below it a segmented control
  *Metrisch* | *US*, per device (cookie `dao-masse`, default metric). The row shows both
  ("Deutsch · Metrisch").
- **US**: the amount column of the recipe page and the cooking mode shows ounces and
  pounds for weights (pounds from 16 oz), teaspoons, tablespoons or cups for volumes
  (by size: below 15 ml, below 60 ml, else cups), in quarters and thirds below 10, whole
  numbers above. Oven temperatures in the steps show in °F (to 25 from 300 °F). Spoons,
  pinches and pieces stay; so does anything the converter cannot read.
- **Metric**: stored amounts as they are; US amounts left in older rows ("1 cup", "8 oz")
  show in ml and g, °F in steps in °C.

## Rules and limits
- Stored text, flags, roles and amounts are always German and metric; conversion is display
  only (`Measures`, `AmountLine`, `RecipeSteps`, cooking mode).
- No cups for solids in US mode: that needs a density per food (ingest knowledge).
- Shopping list, week plan, print and share stay metric (shop packs are metric).
- Amounts written inside step text ("add 200 g flour") are not converted, only oven
  temperatures.
- Recipes stored in another language before 2026-12-12 stay as they are; importing them
  again brings them into German.
