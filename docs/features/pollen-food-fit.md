# Pollen allergy and raw fruit

Live since 2026-12-10 (stages 1 to 3 of the former plan `pollen-food-fit`), ragweed added 2026-12-24. Decision:
[ADR 0071](../adr/0071-heat-state-per-flag.md). Builds on [ADR 0029](../adr/0029-intolerance-settings-that-scale.md)
(one picker, options inside the trait) and [ADR 0028](../adr/0028-dose-class-per-flag.md) (a per-flag class
decided at ingest).

## What it does

People with a birch, grass, mugwort or ragweed pollen allergy often react to foods whose proteins look
like the pollen allergen (pollen food syndrome): the apple in a muesli itches, apple cake is fine.
The app rates these cross-reactions per person, lets a person say that cooked food is fine, and
offers the cooked form of raw fruit as a substitute.

1. **Traits:** family "Pollenallergie (Art unklar)" with four kinds (`BirchPollenFoods`,
   `GrassPollenFoods`, `MugwortPollenFoods`, `RagweedPollenFoods`) in the picker group "Other"; the parent covers its kinds
   (`PollenKinds`). Chips name the pollen, reasons name the cross-allergens.
2. **Foods:** only foods every source lists for that pollen (GGA, DAK, EAACI, AWMF; checked
   2026-12-09). Birch: apple, pear, cherry, peach, nectarine, apricot, plum (also dried), hazelnut,
   carrot, celery, soy drink and soy protein. Grass: tomato and its products, peanut. Mugwort:
   celery, carrot, mango, anise, fennel, coriander, caraway, cumin, dill, parsley. Ragweed
   (Ambrosia; GGA, DAK, MUW, DermNet, checked 2026-12-24): melon, watermelon, cucumber (gherkins and tzatziki too),
   courgette, banana (cooking banana too). Mixes that often hold one of these (mixed vegetables, fruit salad, muesli,
   sushi, remoulade) "may" carry it. Left out because a source does not list them for that pollen: almond, walnut,
   kiwi, orange, melon for grass, apple and celery for ragweed; no source names pumpkin. Celery, hazelnut and peanut bring
   their kind from their allergen trait at ingest (`PollenKinds.Normalize`).
3. **Heat labile kinds:** `traits.json` stores `heatLabile` (the kinds cooking removes); missing means
   heat stable, the conservative default. Labile: the Rosaceae fruit (birch), tomato (grass) and the ragweed foods.
   Carrot, celery, soy, nuts and the mugwort spices stay stable.
4. **Heat state per line (ingest):** `ingest/daolicious_ingest/heat_state.py` decides `heated`, `raw`
   or `unknown` (a food heated when it is made comes first: apple and other fruit sauce, compote,
   passata, tomato paste, canned tomatoes, `ingest/daolicious_ingest/heated_products.json`, source
   HTP; jam stays out because cold-stirred jams exist; then raw signs, then `raw_topping`, then `baking` and `searing`, else every step
   naming the food must heat it; a step that only prepares the food counts neither way). Unknown
   counts as raw. A flag stores `heat` and `heat_labile` (kinds of the line cooking removes; labile
   only when every matched entry that brings the kind marks it labile, so apple next to hazelnut stays
   stable). Flags version 8. Scanned product lines (ADR 0032) are `heated` when the product's
   Open Food Facts category is heated when made (`categories` in the same file: compotes, canned
   tomato products; tomato sauces stay out because the category holds raw grated tomato) or the line
   names such a food ("Tomatenmark" in a ketchup); everything else stays `unknown`. The state is
   stored in the product's `lines_json`.
5. **"Cooked is fine":** switches "<pollen>: Gekocht geht" under the allergy chips (the same pattern as
   "small amounts" and "traces"); the parent chip's switch covers its kinds. `VerdictRule.LoadFor`
   drops a heated, labile kind for that person. Guests get no switch (rated strictly). "Why?" lists a
   lifted line under "Gekocht".
6. **Cooked instead of raw (substitute):** `substitutions.json` entries with `"fixes": ["Cooked"]`
   name the cooked form of the same food ("Gedünsteter Apfel" for a raw apple), quality noticeable.
   The substitute keeps the whole load of the line (fructose, sorbitol stay) and stores `cooks: true`;
   at runtime `TraitHeatRule.RemainingFor` lifts the line's heat-labile kinds only for a person with
   "cooked is fine" for them. So a raw apple muesli is Yellow with the swap for such a person and
   stays Red for a strict one; in a group the swap is chosen only when it fits everyone, otherwise it
   helps as a partial substitute. The ingest drops the swap on a heated line and on a line without a
   labile kind. Exact names only (the singular and the plurals the parser keeps): compounds such as
   "Apfelmus" do not inherit it. The shopping list keeps the food itself (the cooking is part of the
   recipe).
7. **Substitute that is another food:** takes the original's pollen kinds away and brings only its own
   (`SubstitutionFixes.RemovedTraits`), so no `fixes` list names pollen kinds. In a line with several
   foods ("Sellerie und Haselnüsse") the kinds of the others stay (`SubstitutionFixes.KeptPollen`).
8. **A substitute takes the heat state of its line:** on a `heated` line the scorer stores the heat-labile
   pollen kinds of a substitute's remaining load (its own and the ones of the original it keeps) as
   `cooked_away`, and `TraitHeatRule.RemainingFor` lifts them for a person with "cooked is fine" for
   them, in the choice of the substitute, the partial substitute and the substitute sheet. So apple
   sauce instead of egg in a baked cake fits someone who takes birch foods cooked. A substitute on a raw
   or unknown line counts as raw, even a food heated when it is made (apple sauce in a raw dessert).

## Limits

- No medical promise: Green means "fits according to the list". Lipid transfer protein allergy
  (heat stable, often stronger) is a trait of its own (`LtpFoods`, article `ltp-allergy`). Latex-fruit syndrome is a trait of its own
  (`LatexFruits`, article `latex-fruits`) and not heat labile: the loss of effect by heat is shown for the avocado
  allergen only, one of 20 children with a kiwi allergy still reacted to steamed kiwi, and reactions
  to chestnut, which is eaten cooked, are published (sources LFS).
- Pollen season or region and amounts (one slice or a whole apple) do not count.
- A scanned product or a saved menu is not re-rated by itself, so one from before 2026-12-24 shows no ragweed food
  until it is fetched again (as with the latex fruits).
- No swap yet for cucumber, courgette and melon, only the berries for banana. No cooked swap for tomato (a cooked tomato is no swap in a salad), carrot and celery (heat stable)
  or dried fruit.
- The adapted view writes the swap in place of the line's food name ("2 Gedünsteter Apfel").

## Rejected alternatives

- One trait without kinds (a birch-only person would lose every tomato), a trait per food (that is
  what dislikes do), raw-only as a setting outside the picker (a second switch list, against ADR 0029),
  deciding raw or cooked at runtime (a lookup at runtime, ADR 0001), season-aware ratings.

## Sources

- [EAACI] Werfel T. et al. (2015), Allergy 70(9):1079-1090, PMID 26095197.
- [AWMF] S2k guideline "Management IgE-vermittelter Nahrungsmittelallergien", register 061-031, 2022.
- [GGA] gesundheit.gv.at, "Kreuzallergie"; [DAK] DAK Gesundheit, "Kreuzallergie".
- [MUW] Medical University of Vienna, leaflet "Kreuzallergie"; [DRN] DermNet, "Oral allergy syndrome" (ragweed).
