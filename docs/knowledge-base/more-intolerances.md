# More intolerances beyond histamine and lactose: scope, sources and limits

Reference for every intolerance beyond histamine and lactose (wishes 7a to 10d, live); read it
before adding or changing one. Former plan, kept for its sources and limits. Date: 2026-12-08 · Origin: The maintainer (asked why only histamine and lactose get
special treatment; answered "all of them" to the four proposals below)

The backlog rows are wishes 7a–10d in [`docs/automation/ideas.md`](../automation/ideas.md).
This file holds what they share: scope, order, sources and the limits every stage must keep.

## Where we start

- **Fructose and sorbitol are already live** (#28) as two food traits under "Allergies and
  more", sources [FM] in `docs/knowledge-base/sources.md`. Only clearly high sources are
  flagged; amounts are not looked at yet.
- **Own blocked ingredients are already live**: "not tolerated" per person (#70, chips #106)
  and dislikes (#18). The intolerance work therefore only needed single nuts,
  nightshades and legumes.
- The trait model of [ADR 0007](../adr/0007-diets-and-allergens.md) carries every new
  intolerance below: the load belongs to the ingredient (`traits.json`, decided at ingest),
  the role belongs to the recipe line, the runtime only compares stored trait names with the
  profile. New traits are additive names, so old flags keep working and the automatic
  re-rating (ADR 0019) picks them up. `FoodTraits` is a `long` with free bits 14–19 and 27–63.

## The four topics and their stages

| # | Slug | What | Depends on |
|---|---|---|---|
| 7· | `intolerance-settings-fit` | Fit stage: how the settings scale (plan, ADR, mock-ups) | |
| 7a | `fructose-hidden-sugars` | Fructose and sorbitol in processed ingredients | |
| 7b | `trait-dose` | Amount per serving at ingest; "small amounts are fine" per person and trait | |
| 8a | `fodmap-groups` | FODMAP groups as traits, choice "low FODMAP" | |
| 8b | `fodmap-phases` | Elimination, reintroduction per group, personal result | 8a |
| 8c | `fodmap-dose` | FODMAP thresholds per serving | 7b, 8a |
| 9a | `salicylates` | Salicylate-rich foods as a trait | |
| 9b | `nickel` | Nickel-rich foods as a trait | |
| 10a | `single-tree-nuts` | Single tree nuts under "nuts" | |
| 10b | `nightshades` | Nightshades as a trait | |
| 10c | `legumes` | Legumes as a trait | |
| 10d | `traits-picker-groups` | Grouped picker with search once the list is long | 10a |

Everything without a dependency can run in parallel. 7b, 8a, 8b, 10a and 10d also depend on
the fit stage 7·, because they add per-person options or sub-choices; 7a, 9a, 9b, 10b and
10c only add knowledge base and a trait name to "More" and can start right away.

### Fit stage first (decided 2026-12-08)

Together these stages roughly triple what a person can set, so they must not each add their
own switch, section or kind of phase. Stage 7· (docs and design only, no code) decides once:
- **One picker** for every trait (allergens, sugars, FODMAP groups, plant families, other)
  with groups, a search field and the common choices on top; 10d then builds it.
- **Per-trait options inside the trait:** "small amounts are fine" (7b) and a personal
  reintroduction result (8b) are states of the chosen trait (e.g. avoid / small amounts
  fine / tested fine), not separate switch lists.
- **Presets, not new concepts:** "low FODMAP" ticks the six FODMAP traits and stays
  editable; it is not a diet of its own.
- **One kind of phase:** FODMAP elimination and reintroduction reuse the diary phases of
  ADR 0025 with the test-food marker; no second phase model.
- **Recipe page:** how the verdict panel stays one row per problematic ingredient when a
  person has many traits.
Output: [ADR 0029](../adr/0029-intolerance-settings-that-scale.md)
(settings model and navigation) and phone mock-ups light and dark of the person page and the picker
([`docs/design/mockups/intolerance-settings.js`](../design/mockups/intolerance-settings.js)). 7b is the only engine change (flag
contract); everything else is knowledge base, a trait name, texts and chips.

### Parallel work

- New traits take the **next free bit after the highest one on `master`** when the PR is
  built; a conflict in `Traits.cs` or `traits.json` is resolved by moving to the next bit and
  merging both entries. Trait names never change once merged.
- Chips: new traits go into "More" (`TraitText`), not into the six common chips, unless the
  stage says otherwise. 10d regroups the picker afterwards.
- Texts in all locales, a changelog fragment per stage (ADR 0023), golden-set lines per new
  word part (real lines, counterexamples included).

## Stage details

**7a Fructose hidden in processed ingredients.** "Fruktose-Glukose-Sirup" (more than 50 %
fructose by EU labelling) contains fructose; "Glukose-Fruktose-Sirup" depends on the
product; apple and pear juice and their concentrates, "Apfeldicksaft", "Birnendicksaft"
contain fructose and sorbitol; invert sugar and plain glucose syrup carry no excess
fructose. Sugar alcohols on labels (E 420 already done): mannitol E 421 goes to 8a, not here.

**7b Amount per serving (engine).** Ingest already parses quantities and the servings
(portions, #33). It stores per flag an amount class (`small`, `large`, `unknown`) computed at
ingest from a per-trait threshold in the knowledge base and the amount per serving. A person
can tick "small amounts are fine" per trait where a threshold exists (first: fructose,
sorbitol); the runtime then skips `small` flags. `unknown` (no amount, "eine Prise" without
a class, unparsable) always counts, so nothing turns green by guessing. This is a flag
contract change: use the `change-schema` skill, ADR for the amount class, bump
`flags_version`, re-rating per ADR 0019. Thresholds are only taken from a published source;
without one the trait gets no threshold and stays as it is.

**8a FODMAP groups.** Traits for the groups that are not covered yet: `Fructans` (wheat, rye,
barley, onion, garlic, leek white, shallot, inulin/chicory root, cashew, pistachio), `Gos`
(legumes, cashew, pistachio), `Mannitol` (mushrooms, cauliflower, celery stalk, E 421). Excess fructose,
sorbitol and lactose already exist. A diet-like choice "low FODMAP" on the person avoids all
six groups at once; each group can also be picked alone. Substitutes where cooking allows:
garlic-infused oil for garlic, the green of spring onion or leek for onion, lactose-free
dairy as today. Onion or garlic carrying a dish stays Red, as for every trait. Wheat as a
fructan source reuses the gluten word parts but is a separate trait (spelt sourdough is a
known exception: "depends on the product").

**8b FODMAP phases.** Reuses the diary's elimination phases (ADR 0025, stage 4): phase 1
avoid all groups (2–6 weeks), phase 2 reintroduce one group at a time over three days with
the diary's "test food" marker, phase 3 personal diet: the person marks per group "tolerated"
or "not tolerated" and the profile follows. Guidance text only, with the line that this is
meant to be done with a dietitian and after a doctor has ruled out other causes. No
diagnosis, no score.

**8c FODMAP per serving.** Once 7b exists, FODMAP groups get thresholds where a published
source gives one (many foods are low FODMAP in small servings: a few almonds, a little
avocado). Until then they flag every clearly high source.

**9a Salicylates.** One trait `Salicylates`, flagged only for foods in the "high" and "very
high" classes. Sources are thin: the classic measurements (Swain et al. 1985) and the RPAH
elimination diet lists disagree with later studies, values depend on variety and ripeness.
So: only foods that are high in every source; everything else unflagged; the "why?" text
and `sources.md` say the list is less certain than SIGHI. Typical: most dried herbs and
spices (curry, paprika powder, cinnamon, black pepper, ginger), dried fruit, berries, tomato paste, honey, mint,
tea, wine. Aspirin and medicines are not food and out of scope.

**9b Nickel.** One trait `Nickel` for foods that low-nickel diets in dermatology agree on:
cocoa and chocolate, soy, legumes, nuts, oats and whole grain, buckwheat, millet, canned foods
("depends on the product"). Content varies with soil and cookware (stainless steel
releases nickel with acid food), so the "why?" text says so and the trait helps only
people with systemic nickel allergy diagnosed by a doctor. Same source rule as 9a.

**10a Single tree nuts.** Eight sub-traits under `TreeNuts` (almond, hazelnut, walnut,
cashew, pecan, Brazil nut, pistachio, macadamia), like `Pork` under `Meat`: "nuts" still
covers all; a single nut flags only that nut and generic "Nüsse", "Nussmischung" or
"Studentenfutter" as "depends on the product". Coconut, nutmeg and chestnut are no tree nuts
under EU law (counterexamples).

**10b Nightshades.** One trait: tomato, potato (not sweet potato), bell pepper, chili,
paprika and cayenne powder, aubergine, goji, tomatillo, physalis. Spice mixes with paprika
or chili (curry, "Gewürzmischung") "depend on the product". Black pepper is no nightshade.
Swaps where cooking allows, all noticeable: pumpkin purée or cooked beetroot for tomato in
a sauce, sweet potato or celeriac for potato, zucchini for aubergine. None for paprika (the
entry also covers the powder) or chili (usually omittable). The tomato and aubergine swaps
fix the histamine too (tomato and aubergine are SIGHI class 2, the swaps class 0 or not
listed; "Eierfrucht" and "Melanzane" get the same zucchini swap). What the swaps carry
themselves in the knowledge base (#433): sweet potato, pumpkin, beetroot and zucchini have no
fructose, sorbitol, FODMAP or pollen entry (public sources list no high source at small
servings; larger servings, as when a swap replaces a main ingredient, are not checked);
celeriac carries celery and with it the birch and mugwort cross-reaction. The scorer adds a
swap's own load to what stays, so the first swap that suits every problem of the person wins.

**What the milk, gluten and egg swaps carry.** Checked the same way against fructose,
sorbitol, the FODMAP groups and the pollen kinds (swap-families-fodmap, sources [FOD],
[MON-D], [FM], [EAACI]); pinned in `SwapFamilyLoadTests`.
- Milk: lactose-free dairy only keeps milk (low FODMAP). Soy drink, soy yoghurt and soy
  cream carry soy, nickel and birch pollen; soy drink and soy yoghurt also "depend on the
  product" for GOS (whole soybeans are high, soy protein is low), so "Sojadrink" now rates
  like "Sojamilch". Oat drink and oat cream carry gluten and nickel; Monash rates oat milk
  high at 250 ml but publishes no group, so no FODMAP trait (a known dose limit). Almond
  drink carries the tree nut and nickel, no FODMAP (Monash: almond milk low, unlike whole
  almonds). Coconut milk, rice drink and oil carry nothing; margarine "depends on the
  product" for soy, plant butter, quark, cream cheese and cheese for soy, gluten or nuts.
- Gluten: quinoa, polenta, corn starch, rice flour and the gluten-free flour mix carry
  nothing; millet and gluten-free oats carry nickel; gluten-free bread and rolls "depend on the product"
  for soy and milk. Gluten-free bread can also hold inulin, chicory fibre or legume flour
  (fructans, GOS) [FOD]. Not flagged, as a "depends" would block the only bread swap for low
  FODMAP people; instead the swap's note for bread and rolls says to check the label for these.
- Egg: flaxseed carries nothing; aquafaba carries GOS and legumes (chickpea); apple sauce
  carries fructose, sorbitol and the birch kind. A swap takes the heat state of its line, so in a
  baked cake its birch kind does not count for someone who tolerates cooked apple; on a raw or
  unknown line it still counts ([pollen-food-fit.md](../features/pollen-food-fit.md) point 8).

**10c Legumes.** One trait: beans, lentils, peas, chickpeas, soy, peanut, lupin, fenugreek.
Peanut, soy and lupin keep their own allergen traits; legumes add on top.

**10d Grouped picker.** When "More" passes about 25 choices, group it (allergens, sugars and
FODMAP, plant families, other) with a search field. Common
six stay on top.

## Sources and accuracy

- Only published, citable sources go into `docs/knowledge-base/sources.md`, one abbreviation
  per source, as for SIGHI and [FM]. **Monash app data is licensed**: use only the food
  groups Monash and FODMAP research papers publish and public patient leaflets (clinics,
  national health services), never copy the app's per-food values.
- If a source's per-food list is not free to republish (like SIGHI), the full list goes into
  the private data repo (ADR 0016) and this repo only gets a demo excerpt.
- Conservative as today: "contains" only if the product practically always has it,
  otherwise "depends on the product"; rather a check-the-label hint than a wrong green.
- Every stage adds real lines with counterexamples to the golden set.

## Limits (all stages)

- No medical promise and no diagnosis (`docs/product/rejected.md`): "fits" means "fits
  according to the list, test your own threshold". FODMAP is for diagnosed IBS, nickel for
  diagnosed nickel allergy; the texts say so once on the profile page, not on every recipe.
- Runtime stays as it is: no lookups, no amounts computed at runtime (7b computes at ingest).
- A new trait never changes the verdict of a person who did not pick it.
