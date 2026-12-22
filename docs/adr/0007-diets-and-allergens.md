# 0007. Diets and allergens as traits of the ingredient

- Status: accepted
- Date: 2026-12-07

## Context
So far the rating only knows histamine and lactose. People should additionally be able
to have a diet (vegetarian, vegan, pescetarian) and allergies or
intolerances (gluten, nuts, egg, soy … the 14 EU allergens, plus
pork and alcohol), each with filter, "Why?" and substitute.
Accuracy is the unique selling point: a forgotten "Hühnerbrühepulver"
is a mistake for a vegetarian, an overlooked wheat flour for celiac disease a
health one.

Two findings from real Chefkoch recipes:
- The ingredient names are compounds ("Schweinehackfleisch", "Mandelblättchen",
  "Gemüsebrühepulver"). Exact lookup tables like the one for lactose miss them.
- A substitute does not solve everything: lactose-free cream helps with lactose, not with
  milk protein allergy or vegan; oat drink brings gluten along.

## Decision
- **Traits (`FoodTraits`) belong to the ingredient**, like the histamine load. A flag
  carries `Contains` (definitely contained) and `MayContain` ("depends on the product", e.g.
  gluten in broth). The structural role stays with the recipe line; the two axes
  stay separate.
- **A diet is a preset**, not an axis of its own:
  pescetarian avoids meat, animal rennet and insects (also carmine, E 120, and shellac, E 904), vegetarian
  additionally fish and seafood, vegan additionally milk, egg, honey and other bee products (also beeswax, E 901; `DietRules`). Together
  with the individually chosen traits this gives `IntoleranceSettings.EffectiveAvoid`.
- **Detection in the ingest** via a curated word-part knowledge base
  (`traits.json`, `TraitMatcher`): an entry matches as a whole word, word start,
  word end or word part; the longest match wins (so "Buchweizenmehl" is
  gluten-free, "Fleischtomate" is not meat). "glutenfrei", "laktosefrei", "vegan"
  in the ingredient text lift the affected traits. Name and
  original line are read, so parser errors swallow nothing. Lactose uses the
  word parts as a fallback when `lactose.json` has no exact entry.
- **A substitute carries its residual load.** Every substitute says what it solves (`fixes`).
  From that the ingest computes the load the substitute still has (the rest of the
  original ingredient plus a lookup of the substitute itself) and stores all
  candidates on the flag. The runtime picks the first candidate that is unproblematic for all
  selected people; if there is none, a load-bearing ingredient is red.
  For "depends on the product" the candidate "check the label" is created automatically.
- **Histamine in compounds:** if the exact SIGHI entry is missing, the head of the
  compound counts ("Gemüsebrühe" → Brühe, "Kirschtomaten" → Tomate); drinks with the
  trait alcohol take the SIGHI entry "Alkohol". Same finding as with the
  traits: exact names missed real Chefkoch ingredients.
- **Runtime stays a comparison** (ADR 0001): flag bits against profile bits,
  candidate list in order. No lookup, no scoring.
- `flags_version` 4 (3 was already taken by `canonical_name`). Older rows know no traits; anyone who avoids traits
  sees the notice "Re-rate" (`RecipeEvaluation.NeedsFullFlags`).

## Consequences
- Traffic light, filters, "Today for" and API work for all traits without extra work.
- New traits cost one enum bit, entries in `traits.json`, texts in the UI.
- The knowledge base needs care and tests: every gap is a wrong green.
  Hence a golden set of real ingredient lines in the tests.
- Existing substitute entries are more precise: lactose-free crème fraîche no longer counts
  as a solution for histamine (previously wrongly yellow).

## Rejected alternatives
- **Exact lookup table per ingredient** as with lactose: misses compounds.
- **LLM classification per ingredient:** not deterministic, hard to check; at most
  later as a source of suggestions for new entries in the ingest.
- **Diet as a traffic light axis of its own:** duplicates the traits, without benefit.
- **Fructose now with trait bits:** fructose and sorbitol are questions of quantity
  (free fructose, ratio to glucose), not yes/no traits. Comes as a
  load of its own like lactose in stage 2.
