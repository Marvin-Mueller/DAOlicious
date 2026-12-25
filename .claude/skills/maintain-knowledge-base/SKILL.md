---
name: maintain-knowledge-base
description: Add or correct ingredients, lactose load or substitutes in the DAOlicious knowledge base (lactose.json, substitutions.json, SIGHI cache). Use for every domain change to histamine or lactose data.
---

# Maintaining the knowledge base

## What lives where

| File | Content | License |
|---|---|---|
| `data/sighi-cache.json` | Histamine profile per ingredient (class, mechanisms, freshness) from the SIGHI list. Gitignored; the source is the private repo `Marvin-Mueller/DAOlicious-data`: change it there and submit a PR (ADR 0016) | **not public domain**, private only |
| `data/sighi-demo.json` | Excerpt for demo and tests (ingredients of the sample recipes, max. 30) | demo only |
| `src/DAOlicious.Knowledge/data/lactose.json` | Lactose load `High`/`Low`/`None` per `canonicalName` | own data |
| `src/DAOlicious.Knowledge/data/substitutions.json` | Substitute per `fromCanonical` with `context`, `quality`, `note`, **`fixes`** (required) | own data |
| `src/DAOlicious.Knowledge/data/traits.json` | Traits per word part: 14 EU allergens, meat, pork, honey, rennet, alcohol; `contains`/`may`, lactose fallback, substitute (ADR 0007) | own data, sources in `docs/knowledge-base/sources.md` |
| `src/DAOlicious.Knowledge/data/nutrition-foods.json` | Ingredient → food in the nutrition table, piece weights and densities, negligible seasonings (ADR 0031); unmatched names stay "not counted", never guessed | own data |
| `src/DAOlicious.Knowledge/data/neutral.json` | Checked foods that carry nothing to rate (water, salt), each with its reason: never a knowledge gap (ADR 0070). A name merely missing from a list does **not** belong here; give it a real entry with a source | own data |
| `src/DAOlicious.Knowledge/data/allergen-free.json` | Foods checked to carry no allergen, lactose or other trait (says nothing about histamine): without a trait entry or a place here a line reads "allergens not checked" (ADR 0070). Own groups and words, never a copy of the histamine list; anything that depends on the product stays out | own data, source `AFR` |
| `src/DAOlicious.Knowledge/data/e-numbers.json` | E number → additive name (`e330` → `citronensäure`); the knowledge base looks a line written as an E number up under its name, so no other list keeps an `e…` entry of its own. Only names, never a judgement | own data, source `ENR` |
| `data/nutrition-demo.json` | Demo excerpt of the food table (rounded typical values, **not** BLS figures); production reads `data/nutrition-cache.json` (BLS 4.0, private data repo) | demo only |
| `ingest/daolicious_ingest/parse_ingredients.py` | Plural→singular table, normalization to `canonicalName` | code |

The JSON files under `src/` are embedded resources and allow `//` comments.
Keep the groups and comment headers in the files.

## Domain rules (from `CLAUDE.md`, never violate)

- **Two axes:** load belongs to the ingredient, structural role to the recipe line.
  Only the load goes into the knowledge base, never "is load-bearing".
- The lactose-free variant of a fermented product (yogurt, kefir, sour cream,
  crème fraîche) solves **only** the lactose. The histamine remains; that belongs in `note`.
- Every dairy product containing lactose gets a substitute if one actually exists
  in stores.
- `canonicalName` lower case, singular, exactly as `parse_ingredients.py`
  produces it. Add new spellings there instead of creating duplicate entries.
- Never copy SIGHI data into code or new files, never publish any of it.
  Derive changes to `sighi-cache.json` only from the list, do not invent them;
  when in doubt, rather do not change it and mention it in the PR.
- No medical promise in `note` texts ("tolerable according to the list").
- A new or changed `note` in `substitutions.json` needs its translations and its plain-language
  versions (`de.Plain`, `en.Plain`, `es.Plain`) in `names.json`; rules in `docs/design/README.md`,
  "Plain language".
- Every substitute states in `fixes` what it solves (`Histamine`, `Lactose`, traits such as
  `Milk`, `Gluten`). What the substitute itself brings along, the knowledge base finds via
  its name or `toCanonical`. `"fixes": ["Cooked"]` (alone) marks the cooked form of the same food:
  it helps only for heat-labile pollen kinds and only people who take them cooked
  (`docs/features/pollen-food-fit.md` point 6); write exact names, compounds do not inherit it.
- Word variants share one swap: a compound inherits the `substitutions.json` swaps of its head
  word part ("Magerquark" → "quark"); a variant that is its own trait entry ("vollei", "jogurt")
  points to its main entry with `"alternativesOf": "<key>"` instead of copying the alternatives
  (it then inherits that entry's `substitutions.json` swaps too). The `substitutions.json` lookup
  folds umlauts and accents, so write each ingredient once ("hüttenkäse", not also "huettenkaese").
- Grain compounds such as "roggenbrot" or "hafermehl" (grain + `alternativesOf` head) carry
  `"bridges": true`, so they also hold with word parts in between ("Roggenvollkornbrot",
  "Roggen-Vollkornmehl") instead of the generic wheat of "brot"/"mehl"; a longer entry
  ("mischbrot") still wins. Only the parts in `BridgeParts` (TraitMatcher.Bridges.cs) may stand
  in between; add one there only if it can never name wheat.
- A new histamine alias or list name needs its allergens checked too: give it a trait entry, or list
  it in `allergen-free.json` when it carries none. Without either it reads "allergens not checked"
  (`EveryHistamineAlias_HasItsAllergensChecked` fails for an alias).
  `"match": "name"` matches only the canonical name, alone or after adjectives ("wild" and
  "frisches wild" for game, not "Brombeeren, wild"); add the adjective endings that agree with
  the new key to `NameEndings` (TraitMatcher.Names.cs). `"cuts"` is for short animal names that
  hide in other words ("Störe", "Störfilet", not "Störung"); `"beforeCut"` for names that alone
  mean something else ("Brosmen Filet" is a fish, "Brosmen" are breadcrumbs).
- Traits: the longest word part wins. Always check a new word part against false matches
  ("wein" in "Schwein"; `"spansBefore"` lists the letters after a key that show it only spans two
  parts of a compound, "senf" in "Brachsenfilet") and add the cases to the golden set
  `tests/DAOlicious.Knowledge.Tests/Golden/traits-golden.txt`.
- "Demo data is rated differently now" (`scripts/check.sh dotnet`, CI): your change reaches a demo
  recipe or product. Run `scripts/demo-data.py`, check that the difference is intended, commit
  `e2e/fixtures/demo-data.json`; CI then runs all browser tests ([e2e/README.md](../../../e2e/README.md)).
- Substitute gaps: every entry with a trait or a high lactose load either has a substitute
  that fixes it or is listed in `tests/DAOlicious.Knowledge.Tests/Golden/substitute-gaps.txt`
  under a `## deliberate:` or `## open:` reason (`SubstituteGapTests`). A new swap that
  closes a gap removes its line there; a new entry without a swap adds one.
- Nutrition mapping (`nutrition-foods.json`): every new entry, piece weight, unit or density
  gets real lines with the expected food and grams in
  `tests/DAOlicious.Knowledge.Tests/Golden/nutrition-golden.txt` (`GoldenSet_CoversEveryCountedFood`);
  when a "gap" line starts counting, move it to the right section with its grams. After
  adding lines run `DAO_UPDATE_GOLDEN=1 pytest tests/test_golden_canonical.py` in `ingest/`.
  `food` is a BLS 4.0 code (look it up in the private `nutrition-cache.json`; never copy names or
  values from it into this repo), `group` the food group for the scores.

## Procedure

1. Search for existing entries (`grep -n '"<name>"'` in all three files), including
   synonyms and plural forms.
2. Add or correct the entry.
3. Add a test: `tests/DAOlicious.Knowledge.Tests/` (the repository loads the entry,
   the substitute is found). If it affects traffic lights, add a case to
   `tests/DAOlicious.Domain.Tests/RecipeScorerTests.cs` or an example to
   `ingest/sample_recipes/`.
4. `scripts/check.sh dotnet python`. A change that moves a traffic light shows up in the
   verdict golden set `tests/DAOlicious.Ingest.Cli.Tests/Golden/verdicts-golden.json`
   (own recipes, rated per audience and per single trait): check every diff by hand, then
   regenerate with `DAO_UPDATE_GOLDEN=1 dotnet test tests/DAOlicious.Ingest.Cli.Tests`.
   A new trait needs a golden recipe it changes (`GoldenSet_CoversEveryTrait`).
5. `scripts/rating-diff.py --foods "<name>,<neighbours>"` rates real wordings with `master` and
   with your change and lists every line that got milder. Fix LOST and GAP GONE before the
   review, or say in the PR why they are right.
6. Mention it in user-friendly words in a new changelog fragment `changelog.d/<slug>.md`
   with `kind: improved` or `fixed` ("Oat milk is now suggested as a substitute for
   milk", plus German and Spanish; format in `changelog.d/README.md`).
7. Existing recipes on the server are re-scored automatically at startup after the
   deploy (ADR 0019). No note to the maintainer needed, nothing to tap.
