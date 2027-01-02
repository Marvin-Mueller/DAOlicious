# 0080. Recipes are stored in German and metric; US measures are a display choice

- Status: accepted
- Date: 2026-12-12

## Context
The maintainer imported an English Instagram recipe from screenshots (2026-12-12). It stayed in
English with cups and tablespoons: the draft reading kept the source's language (ADR 0011),
and recipe pages in other languages were stored as they are. The knowledge base, the
ingredient parser and the role detection read German, so such a recipe is barely rated
(most lines end up as gaps), and the existing translation (ADR 0008 step 4) assumed a German
source. The maintainer also wants to choose metric or US measures in the settings, with cups shown
as a European amount.

## Decision
How it looks and works for people: [features/recipe-language-and-units.md](../features/recipe-language-and-units.md).

1. **German and metric is the stored form of every recipe.** A source in another language
   is turned into German with metric measures at ingest, before it is rated:
   - photo, PDF, text and social drafts in the same Claude request that reads them (no
     extra call); the draft records `translated_from`, and the review page says so;
   - recipe pages whose `lang` is not German through the existing recipe translator with
     German as target (`translate_recipes.to_german`): same cache, time budget and model,
     line by line, so step pictures still line up. A failed or missing answer stores the
     page as before.
   The rules for the conversion (cups of solids to grams by the food's weight, liquids to ml,
   oz, lb, °F, sticks of butter; spoons stay spoons) live in one place,
   `llm_translate.GERMAN_METRIC_RULES`. The other languages are translated from that German
   text as before; "Show original" shows the stored German text.
2. **US measures are a display preference per device** (cookie `dao-masse`, like text size,
   features/display-settings.md): `Measures.Convert` turns the amount column into ounces, pounds, cups,
   tablespoons or teaspoons, and `Measures.ConvertStep` amounts and oven temperatures in the
   steps.
   This is plain arithmetic on the text as shown, deterministic and without knowledge base,
   so it respects ADR 0001; the stored lines, flags, roles and amounts never change. With
   the default "Metric", US amounts in older rows (cups, oz, lb) are shown in g and ml.

## Consequences
- Ingredient matching, roles and the verdict work for every imported recipe, whatever its
  language; recipes already stored in English stay as they are until imported again.
- One more Claude answer per foreign recipe page (cached; pages are rare); drafts cost
  nothing extra.
- Volume to weight needs the food's density, which only the ingest knows: US display shows
  weights in oz/lb, not cups of flour. The printed recipe page follows the device's
  measures; shopping list and week plan stay metric, because packs in the shops are metric.

## Rejected alternatives
- Storing the source language and rating it: the knowledge base, parser and substitutes
  would need every language; one canonical language keeps one rule set.
- Converting cups to grams at runtime: needs a density per food, i.e. knowledge base
  lookups in the read path.
- A per-person or per-household setting: measures follow the screen in the hand, like
  text size; two people of one household can read in different units.

## Addendum 2026-12-12: correcting the measuring convention of a draft
Reading a draft guesses the source's convention (US, UK, Australia/New Zealand/Canada,
India, Japan). The draft keeps that guess (`unit_origin`) and the source's own ingredient
lines (`source_ingredients`), so the check page offers "Maße aus" when something was
converted. Changing it writes `units.txt` into the draft folder and queues the reading job
again; `draft_units` then converts the kept source lines in one small text-only request
(the uploads are gone by then). Indian recipes use the 240 ml cup and 15 ml tablespoon, as
the large Indian recipe sites state. Still ingest only: the runtime reads the result.
