# Pollen allergy and raw fruit

- Status: plan (stage `pollen-food-fit`), 2026-12-09, automatic (core track, core source C2)
- Decision: [ADR 0071](../adr/0071-heat-state-per-flag.md)
- Extends: [ADR 0029](../adr/0029-intolerance-settings-that-scale.md) (one picker, options
  inside the trait), [ADR 0028](../adr/0028-dose-class-per-flag.md) (a per-flag class decided
  at ingest), [ADR 0019](../adr/0019-re-rating-after-updates.md) (re-rating)

## Stages

| Stage | Slug | What | State |
|---|---|---|---|
| 0 | `pollen-food-fit` | This plan and ADR 0071 | merged |
| 1 | `pollen-traits` | Four traits (family "Pollen allergy" with birch, grass, mugwort), knowledge-base entries with sources, picker entries, golden lines, article `pollen`. Always "avoid": cooked lines count too. | built (see "Stage 1 as built") |
| 2 | `pollen-cooked-ok` | Heat state per flag at ingest (flags version bump), strictness "Cooked is fine" in the picker, `VerdictRule` lifts heated lines, "Why?" text, re-rating | built (see "Stage 2 as built") |
| 3 | `pollen-cooked-swaps` | Substitutes that turn a raw line into a cooked one (stewed apple for raw apple in a muesli, blanched carrot in a salad), marked as noticeable | idea, after stage 2 |

## Stage 1 as built

Where stage 1 differs from the design below, this section wins:

- **Foods:** only foods every source lists for that pollen (GGA and DAK checked online,
  2026-12-09; GGA names no mugwort foods, so mugwort follows EAACI, AWMF and DAK). Birch: apple,
  pear, cherry, peach, nectarine, apricot, plum (also dried), hazelnut, carrot, celery, soy drink
  and soy protein (tofu, soy mince; not soy sauce, miso, tempeh, oil or lecithin). Grass: tomato
  and its products, peanut. Mugwort: celery, carrot, mango, anise, fennel, coriander, caraway,
  cumin, dill, parsley. Left out because a source does not list them: almond, walnut, kiwi,
  melon, orange. Boiled-down syrups (Apfeldicksaft, Birnel) and vinegar carry no kind; juice does.
- **Derived kinds:** celery (birch and mugwort), hazelnut (birch) and peanut (grass) bring their
  kind from their allergen trait at ingest (`PollenKinds.Normalize`), so every entry carrying
  them (stock, curry, nut flour) is covered once, and "Nüsse" may cross-react.
- **Heat data:** traits.json stores `heatLabile` (the kinds cooking removes) instead of
  `heatStable`, so a missing value means heat stable, the conservative default. Labile in stage
  1: the Rosaceae fruit (birch) and tomato (grass); everything else stays stable.
- **Substitutes:** a substitute that is another food takes the original's pollen kinds away
  and brings only its own (`SubstitutionFixes.RemovedTraits`), so no `fixes` list names pollen kinds.
- **Picker:** the hint sits on the parent chip only; chips name the pollen ("Birkenpollen"),
  reasons name the cross-allergens ("enthält Birkenpollen-Kreuzallergene").
- The knowledge article came forward from stage 2 (every trait needs one).

## Stage 2 as built

Where stage 2 differs from the design below, this section wins:

- **Heat state:** `ingest/daolicious_ingest/heat_state.py` decides `heated`, `raw` or `unknown`
  for every line (rules as designed: raw signs first, then `raw_topping`, then `baking` and
  `searing`, else every step naming the food must heat it). A step that only prepares the food
  ("Äpfel schälen und in Spalten schneiden") counts neither way, so an apple cake whose first
  step peels the apples still reads as heated; "reiben und unterheben" is a use, not preparation.
  Steps match the name, its head word, the umlaut plural ("Äpfel") and compounds starting with
  it ("Apfelspalten"), which only ever add steps that must heat it.
- **Flag fields:** besides `heat`, a flag stores `heat_labile` (the pollen kinds of the line
  cooking removes), so the runtime never reads the knowledge base. A kind is labile for a line
  only when every matched entry that brings it marks it labile (apple next to hazelnut stays
  stable). Flags version 8.
- **Strictness:** switches "<pollen>: Gekocht geht" under the allergy chips, the same pattern
  as "small amounts" and "traces" (one row per chosen pollen chip), instead of a segmented
  control: a third pattern for the same kind of per-trait option would be a bolt-on. The parent
  chip's switch covers its kinds. Guests get no switch (rated strictly).
- **"Why?":** a lifted line is listed under its own heading "Gekocht" with "Laut Liste zu meiden,
  hier aber gekocht: für euch ok.", the sibling of the small-amount list.
- **Products:** recipe lines naming a food heated when it is made (apple and other fruit sauce,
  compote, passata, tomato paste, canned tomatoes; `ingest/daolicious_ingest/heated_products.json`,
  source HTP) are `heated` whatever the steps say. Jam stays out (cold-stirred jams exist).
  Scanned product lines (ADR 0032) stay `unknown`.

## Problem and benefit

Pollen food syndrome (oral allergy syndrome) is the most common food allergy of adults in
Switzerland, Germany and Austria: people with a birch, grass or mugwort pollen allergy react to
foods whose proteins look like the pollen allergen ([EAACI] Werfel et al. 2015, [AWMF] S2k
guideline 061-031, [GGA] gesundheit.gv.at "Kreuzallergie"). The typical household: an apple
in a muesli itches, apple cake is fine. Today such a person can only tick nothing (and get
Green for a raw apple salad) or build a dislike list by hand (and lose every cake). Both are
wrong, and the app's promise is precise detection per person.

The key fact is that the main birch allergen family (PR-10, Bet v 1 homologues) and the
profilins are **heat labile**: cooking, baking or canning usually removes the reaction, while
a few foods keep it (celery, roasted nuts partly, soy drink with a risk of strong reactions).
So the rating needs two things the app does not have yet: pollen traits, and per line whether
the food reaches the plate raw or heated.

## Alternatives considered

- **One trait "pollen allergy" without kinds**: the food lists differ a lot (grass: melon,
  tomato; mugwort: celery, spices; birch: apple, stone fruit, hazelnut). A birch-only person
  would lose every tomato. Rejected; the parent stays as "not sure which" (family, below).
- **A trait per food (apple, cherry, ...)**: that is what "dislikes" and "own experience"
  already do. The value of the trait is the cross-reaction knowledge; people rarely know all
  their trigger foods.
- **Raw-only as a separate setting outside the picker**: a second switch list, against
  ADR 0029 decision 2. It is a strictness of the trait like "small amounts are fine".
- **Decide raw or cooked at runtime from the steps**: a lookup at runtime (ADR 0001).
- **Season-aware ratings (stricter during pollen season)**: makes the verdict depend on the
  date and the region; out of scope, noted under "Ideas for later".

## Fit

1. **Flow and navigation:** no new place. The traits sit in the person picker ("Allergies and
   more") and the guest sheet; the option sits in the existing "How strict?" rows; reasons
   in the existing "Why?" panel.
2. **Concepts:** reuses `FoodTraits` (four bits), the family relation (`TraitFamilies`, as
   `TreeNuts` covers the single nuts), the strictness rows of ADR 0029 (a new mask
   `CookedFine` next to `SmallAmountsFine`) and the per-flag class of ADR 0028 (a new flag
   key `heat` next to `doses`). The stored cooking context (`cooking_context.py`,
   `CookingContext`) is the first input for the heat state, not a second concept.
3. **Design system:** existing chips, sub-chips and the segmented control. No new pattern.
4. **Code architecture:** ingest decides the heat state (pure Python heuristic plus a pure C#
   rule for the trait), runtime compares bits. Fits ADR 0001; the data contract change gets
   ADR 0071.

## Design

### Traits (stage 1)

| Trait | Picker text (de) | Starter foods (only with a source row) |
|---|---|---|
| `PollenFoods` (parent) | Pollenallergie (Art unklar) | covers the three below |
| `BirchPollenFoods` | Birkenpollen | apple, pear, cherry, peach, apricot, plum, nectarine, kiwi, hazelnut, almond, walnut, carrot, celery, soy drink and soy protein |
| `GrassPollenFoods` | Gräserpollen | melon, watermelon, tomato, orange, peanut (profilin) |
| `MugwortPollenFoods` | Beifusspollen | celery, carrot, mango, and the umbellifer spices (anise, fennel seed, coriander, caraway, cumin, dill, parsley) |

- Bits after `PineNuts` (`1L << 51` to `1L << 54`), persisted by name.
- Picker group "Other" (`TraitText.Groups`), parent chip with the three kinds as sub-chips,
  like tree nuts. No new group: four chips do not justify one.
- Entries in `traits.json` with source abbreviations EAACI, AWMF, GGA in `sources.md`.
  Conservative as everywhere: only foods all three sources list for that pollen; the list in
  the table is the candidate set, stage 1 cuts it to what the sources share.
- **Heat stable** is a property of the food entry for that trait (`heatStable: true` in
  `traits.json`): celery (mugwort and birch; Api g 5 and celery in general keep reactions when
  cooked), soy drink and soy protein (Gly m 4, risk of strong reactions), roasted hazelnut.
  For mugwort, the celery-mugwort-spice syndrome involves allergens that survive heat and
  drying, so the umbellifer spices and carrot under mugwort are **heat stable by default**:
  stage 1 marks a mugwort food heat labile only where the three sources clearly say so.
  The same conservative default holds for every food: no clear "heat labile" in the
  sources means `heatStable: true`. Stage 2 needs it; stage 1 already stores it so the data
  is written once.
- Overlap with EU allergens: celery, soy, peanut and nuts are allergens already. A person who
  ticks birch pollen gets celery flagged under birch, not under the EU allergen "Celery";
  "Why?" names the most specific chosen trait (ADR 0029 decision 8).

### Heat state per line (stage 2)

Ingest stores, for every flag that carries a pollen trait, `heat`: `heated`, `raw` or
`unknown` (ADR 0071). The ingest decides it in `cooking_context.py` next to the context:
- **Garnish first, for every context:** a line that a step names together with "roh",
  "zum Schluss darüber", "garnieren", "nach dem Backen" or "vor dem Servieren" is `raw`,
  whatever its context (fresh fruit on a baked tart, parsley over a seared dish). This check
  runs before any context is trusted.
- `Baking`, `Searing` context: `heated`, once the garnish check found nothing.
- `Sauce` context does **not** mean heated: in `cooking_context.py` it also matches
  dressing, dip and marinade, which are usually raw (apple or celery in a dressing, dill in a
  dip, carrot in a cold marinade). A sauce line is decided by the steps like `Any`.
- `RawTopping` context: `raw`.
- `Any` and `Sauce`: the steps decide. `heated` only when every step that names the
  ingredient (same matching as the cooking mode's step lines) has a heat verb (backen,
  kochen, köcheln, dünsten, braten, schmoren, einkochen, rösten, ablöschen) and none of the
  garnish words above. Otherwise `unknown`.
- `unknown` counts as `raw`. Nothing turns heated by guessing (same rule as ADR 0028).
- Products (ADR 0032) are `unknown`, except a product category known to be heated (canned
  fruit, compote, jam), listed in the knowledge base with the same source rule.

### Strictness (stage 2)

- `IntoleranceSettings.CookedFine` (traits mask), only for the pollen traits
  (`TraitHeatRule.HeatLabile`). The "How strict?" row of a chosen pollen trait shows the
  segmented control "Meiden | Gekocht geht" with the example "Apfelkuchen ja, Apfel im
  Müesli nein".
- `VerdictRule.LoadFor` drops the pollen trait from a flag's load when the flag is `heated`,
  the food is not heat stable and the person has `CookedFine` for it. Every other trait of the
  line still counts. In a group the line counts as soon as one person has no `CookedFine`. A
  lifted line stays a reason under "Why?" ("gekocht, darum kein Problem"), never silently
  dropped (as `IsLiftedBySmallAmount`).
- The guest sheet shows no strictness rows: a guest is rated strictly (ADR 0029).

### Texts and limits

- One line under the chip group, once (not on every recipe): "Für Kreuzreaktionen bei
  diagnostizierter Pollenallergie. Reagierst du auch auf Gekochtes, wähle «Meiden»."
- No medical promise: Green means "fits according to the list". Lipid transfer protein
  allergy (heat stable, often stronger reactions) is a different allergy and not covered by
  these traits; the knowledge article and the help say so.
- A knowledge article "Pollen und Lebensmittel" (ADR 0041) in stage 2.

## Architecture

| Part | Where | Stage |
|---|---|---|
| Four `FoodTraits` bits, `TraitFamilies` parent, `TraitHeatRule.HeatLabile` | `DAOlicious.Domain` | 1, 2 |
| `traits.json` entries with `heatStable`, sources | `DAOlicious.Knowledge/data`, `docs/knowledge-base/sources.md` | 1 |
| Picker entries and texts | `TraitText.Groups`, `Locales/*.json` | 1 |
| Heat state heuristic | `ingest/daolicious_ingest/cooking_context.py` | 2 |
| `heat` key in `flags_json`, flags version bump, contract file | scorer, `data/recipes-db-contract.json`, `docs/data-contract.md` | 2 |
| `CookedFine` mask, `VerdictRule.LoadFor` | `DAOlicious.Domain` | 2 |
| Strictness row | `TraitFields` | 2 |

The flags version in stage 2 is the next free one when it is built (the unknown-lines stage
plans version 7; check open PRs right before handing over).

## Test strategy

- Stage 1: `TraitMatcher` tests per food with counterexamples ("Apfelsaft" and "Apfelessig"
  are processed: stage 1 decides with the sources whether they carry the trait;
  "Karottenkuchen" carries birch), golden lines for each
  kind, picker test that the family covers its kinds, a person without pollen traits gets the
  same verdicts as before (snapshot over the golden set).
- Stage 2: Python tests for the heat heuristic (apple in "Apfelkuchen" with "backen" is
  heated, apple in a muesli is unknown, apple "zum Garnieren" on a baked cake is raw,
  fresh fruit "nach dem Backen" on a tart in a baking-context recipe is raw, apple in a salad
  dressing and dill in a dip stay unknown although their context is `Sauce`, celery in a
  "köcheln" sauce is heated), C#
  `VerdictRule` tests (heated + labile + `CookedFine` lifts, heat stable never lifts, group
  rule, reason stays), contract test for `heat`, re-rating path, E2E for the segmented
  control on the phone profile.

## Risks

- **False green from a wrong "heated"**: the heuristic is conservative (`unknown` counts as
  raw, every step must heat it). The golden set gets counterexamples (garnish on a baked dish, fruit in a dressing).
- **Strong reactions**: soy drink and celery are heat stable; the option never lifts them.
  The texts point people with strong or cooked-food reactions to "Meiden".
- **Overlap with EU allergens** could confuse "Why?": the most specific chosen trait wins.

## Acceptance criteria

- A person can choose birch, grass or mugwort pollen (or "not sure which") in the picker and
  the guest sheet; recipes with the listed foods are flagged with a reason.
- With "Gekocht geht", apple cake is Green for a birch person and an apple muesli is Yellow
  or Red as before; celery soup stays flagged.
- A person without pollen traits sees no change.

## Out of scope

- Pollen season or region, pollen counts.
- Lipid transfer protein allergy and other heat-stable cross-reactions as traits.
- Latex-fruit syndrome (banana, avocado, kiwi): a possible later trait with the same heat
  rule, noted as an idea.
- Amounts: a raw apple slice and a whole apple count the same.

## Sources

- [EAACI] Werfel T. et al. (2015): Position paper of the EAACI: food allergy due to
  immunological cross-reactions with common inhalant allergens. Allergy 70(9):1079-1090,
  PMID 26095197.
- [AWMF] S2k guideline "Management IgE-vermittelter Nahrungsmittelallergien", AWMF register
  061-031, 2022.
- [GGA] Österreichisches Gesundheitsportal, "Kreuzallergie" (gesundheit.gv.at).
