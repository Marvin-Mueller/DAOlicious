# Baked milk and egg ("baked is fine" for a diagnosed allergy)

Status: plan, 2026-12-24, nothing built. Origin: automatic, backlog entry `baked-milk-egg-fit` (core
source C2). Extends [ADR 0071](../adr/0071-heat-state-per-flag.md) (heat state per flag) and
[ADR 0029](../adr/0029-intolerance-settings-that-scale.md) (options inside a trait).

## Problem and benefit

Many people with a milk or egg allergy tolerate the allergen once it is baked into a wheat dough:
69 to 83 % for milk and 63 to 84 % for egg in the cohorts reviewed in [BMED]. Someone whose allergy
practice has allowed that still sees every cake as Red or "with a swap" here. The rest react to
baked food too, some with anaphylaxis, and no test predicts who does [DRACMA]. So the feature is
only right if it never says "baked" too early and never suggests trying it.

## Answer in short

- **Yes, as a strictness of `Milk` and `Egg`**, off by default, for people who already have the go-ahead.
- **Not on the heat state of ADR 0071.** "Heated" is true for food these people must avoid. The ingest
  decides a separate, stricter fact per line: baked into a wheat dough.
- **No ladder, no steps, no test at home.** The app records a permission, it never leads anyone to it.

## What the sources say

| Topic | Source | What we take |
|---|---|---|
| What was tested | [DRACMA], [BMED] | the usual milk challenge is a muffin with 1.33 g milk protein in a wheat matrix, about 180 °C for 30 to 35 min; egg muffins held about 2.2 g egg protein in one study, over 1 g in another |
| Flour in the egg muffins | [OHSU], [ASCIA] | [OHSU]: 2 eggs, 1 cup of flour, 6 muffins, 30 to 35 min at 350 °F, about 60 g of flour per egg; [ASCIA]: 2 eggs and 220 g of flour for 12 muffins. A UK recipe has about 33 g per egg but bakes for only 20 min [EVE], so it is no measure here |
| Without wheat | [WAO15] | 9 of 15 children reacted to an egg muffin with a wheat replacer, 27 of 89 to the one with wheat (odds ratio 5.3) |
| Dough and crumb | [DRACMA] | at most 1 cup of milk to 1¼ cups of flour; dry crumb, never wet or gummy in the middle; whether a shorter bake of small items changes the allergen is unknown |
| Not baked, though heated | [DRACMA], [HIL], [IMP] | custard, pudding, heated milk, macaroni cheese, pancakes, quiche, homemade Yorkshire pudding, boiled, fried or scrambled egg |
| Never, even in a bake | [DRACMA], [HIL] | cheese, chocolate pieces, frosting, icing and fillings |
| Shorter times | [IMP], [HIL] | leaflets accept 180 °C for 15 to 20 min (egg) and 20 to 30 min (milk): we take the longer time of [DRACMA] for both |
| Where they disagree | [CUH], [IMP] | [CUH] lists bought pancakes and waffles among the later foods of its baked stage, [IMP] rules pancakes out: disagreement counts as not baked |
| Who decides | [DRACMA], [BMED] | a challenge under medical supervision is usually advised; starting at home only in selected cases |
| Milk ladder | [iMAP] | for children with mild to moderate **non-IgE** milk allergy only, supervised; its muffin and pancake steps are no measure for an IgE allergy |
| German-speaking area | [S2k] | many people with an egg allergy tolerate baked egg; casein is stable in processing and goes with reactions to processed milk products |

## Why the heat state does not carry it

`detect_heat` on master, tried on 2026-12-24 with short sample recipes:

| Line | `heat` today | Baked into a dough? |
|---|---|---|
| milk in a stovetop custard | `heated` | no |
| eggs in a quiche filling | `heated` | no |
| eggs creamed with sugar, flour folded in, baked for 45 min | `unknown` | yes |

It is wrong in both directions, because it answers another question ("is it still raw?"). Pollen
allergens go with cooking alone; milk and egg need oven, time and wheat flour together. Loosening
`heat` for the cake would also loosen it for pollen. So `heat` stays as it is and `HeatLabile` never
gets `Milk` or `Egg`.

## Fit

1. **Flow:** the person page, sheet "Allergien", in the block under the chips that already holds
   small amounts, traces and "Gekocht". The switch shows only while its chip is on. No new page or
   settings section, no first-run question.
2. **Concepts:** a fourth strictness in the same pattern (mask, form field, switch), with its own word
   "Verbacken" next to "Gekocht", because the two mean different things. Not part of the guided
   reintroduction: that never offers a food with an allergen the person avoids, and this stays so.
3. **Design system:** `toggle--sub` switches as in `CookedFineFields`; "Why?" lists lifted lines as it
   does for cooked ones. No new component.
4. **Architecture:** ingest decides, runtime compares (ADR 0001). The recipe line gets one new stored
   fact, so stage 1 writes a short ADR (data contract) that names this plan.

## Design

### 1. When a line counts as baked (ingest)

A line is baked only when **every** rule holds; anything missing or unclear means "not baked". Two
places decide, because the facts live in two places:

| Where | Decides | Why there |
|---|---|---|
| Python, new pure module `ingest/daolicious_ingest/bake_evidence.py` | rules 2, 4 and 6; passes on `bake: { minutes, celsius }` once per recipe, or nothing, and `dough: in / out / unclear` for **every** line, flour, starch and nuts included | it reads steps and title; may reuse the step helpers of `heat_state.py` |
| Ingest CLI (C#), new pure `BakedRule`, called from `IngestProcessor.Process` after the nutrition step | rules 1, 3 and 5; writes `baked` | food matching and grams and protein per line exist only there |

A line the nutrition table does not know, or an ingest run without the table, means "not baked" for
every line of that allergen: a total with a gap in it is not a total.

**One dough per recipe.** The flour, milk and egg that are compared have to sit in the same dough, so the
simplest safe rule applies: a recipe with more than one is not baked **as a whole**, no line of it.
Otherwise the 250 g of flour in a shortcrust would vouch for the 3 eggs of the custard poured over it.
- **Python** places each line: `in` (goes into the one dough before the oven), `out` (clearly elsewhere:
  icing, topping, for the tin) or `unclear` (not named in the steps, or used in more than one place).
  Naming a line again for the same dough ("mix flour and baking powder", then "fold in the flour") is one
  place. It passes on no `bake` when it finds a second dough or batter, or a mixture with milk or egg but
  without flour that goes into the oven too (custard, "Guss", cheese filling).
- **The CLI** knows the foods and checks again: if any line with flour (wheat or not), starch, nuts, milk
  or egg is `unclear`, or a wheat flour line is `out`, the whole recipe is not baked. That catches the
  spoon of flour in the custard as a line of its own (`out`) and as part of the crust's line (`unclear`).
  Rule 3 then adds up only lines that are `in`.

1. **Food:** milk, buttermilk, yoghurt, quark, cream, butter, or whole egg, egg white or egg yolk.
   Never cheese, chocolate, or a bought product that contains milk or egg. A line of several foods
   only when all of them qualify.
2. **Into the dough:** the steps mix it into the same dough or batter as the flour, before the oven.
   No other place uses it (`dough: in`, see "One dough per recipe"). Glaze, filling, frosting, topping,
   "for the tin" and "the rest" do not count.
3. **Wheat flour:** the dough holds wheat or spelt flour in grams, enough for each allergen it is to
   carry:
   - **Milk:** at least 1 g of flour per 1.5 g of all milk lines together. That is the cup rule of
     [DRACMA] at about 240 g milk to 150 g flour (our conversion, slightly stricter).
   - **Egg:** at least 10 g of flour per 1 g of egg protein, whole egg, white and yolk together, so
     about 60 g per egg. That is the muffin of [OHSU] (our conversion: 1 cup = 120 g as for milk,
     2 eggs = 12.6 g protein, rounded up). A gâteau au chocolat with 3 eggs and 1 tbsp of flour is far below it.
   - **Milk and egg in one dough:** the two amounts of flour add up. The tested recipes do not show that
     the same flour is enough for both: [OHSU] uses 2 tbsp of rice milk, cow's milk only as an option,
     [ASCIA] 125 ml of any milk the child tolerates. Stage 1 looks for a recipe tested with both; only
     with one may the same flour count twice.
   - **Any other flour, starch or ground nuts in the dough: not baked**, however much wheat there is.
     No source tested a mix, and without wheat clearly more children react [WAO15]. That costs cakes
     with cornflour or almonds; it is loosened only with a source.
   - **Borderline ingredients** that count as "other" and rule the dough out: custard powder (mostly
     starch), semolina (wheat too, it is not flour), oats, polenta, breadcrumbs, desiccated coconut and,
     until stage 1 has a source, cocoa. Baking powder does not, although it holds a little starch: it is
     a few grams and belongs to every muffin.
4. **Oven:** a step names at least 180 °C top and bottom heat and at least 30 minutes; with a range the
   lower number counts. A recipe that names only fan heat is not baked until stage 1 has a source for
   the conversion. **A bare "180 °C" without a heating mode is not baked either**: it may mean fan heat.
   Many recipes are written that way, so the gate counts how many cakes fail on this point alone.
5. **Amount:** per portion no more than what was tested: 1.3 g milk protein and 2.2 g egg protein, all
   lines of the allergen together, from the stored nutrition data (roughly 40 ml of milk or a third of
   an egg). No portion count or no amount: not baked.
6. **Kind of dish:** never pancakes, waffles, crêpes, Yorkshire pudding, quiche, gratin, soufflé,
   clafoutis, cheesecake, custard tart, brownies, or anything with a soft or liquid centre, whatever
   the other rules say.

Biscuits baked for 12 minutes fail rule 4 on purpose.

**Stored** in the flag (absent = not baked), all of it in stage 1, so stage 2 needs no second
`flags_version` bump and the runtime never reads the steps (ADR 0001):

```json
"baked": { "minutes": 45, "celsius": 180, "protein": { "Milk": 0.9 } }
```

The keys of `protein` are the allergens of the line that count as baked; the value is what **one
portion** of the recipe holds of it in grams, all lines together. `flags_version` goes up by one, no
schema change, re-rating as in ADR 0019. A key that is neither `Milk` nor `Egg` is ignored when read; a
missing or impossible number drops the whole mark.

**Homemade ingredients (ADR 0073):** as soon as a homemade recipe replaces a line, the merged flags hold
**no `baked` at all**, neither on the carried flags nor on the host's own lines.
- A carried mark was decided for the homemade recipe's own portions: a sponge for 12 used whole in a
  dessert for 4 is three times the amount, and without a scale nobody knows the amount.
- The host's own marks were decided with the replaced line: it may have been the flour, and what comes
  in its place may bring more milk or egg into the same dough.
- Both places that build the merged flags have to drop the mark, `HomemadeMerge.Trace` (domain records) and
  `HomemadeOverlay.Apply` (stored output, which copies the homemade flag's fields). The homemade
  recipe's own page keeps its marks.

### 2. Per person (runtime)

- `IntoleranceSettings.BakedFine`, a mask, only `Milk` and `Egg`. New pure `TraitBakeRule` next to
  `TraitHeatRule`; `VerdictRule.LoadFor` drops the allergen where the line stores it as baked.
- **Only the allergy is lifted.** Lactose, histamine and every other trait of the line stay. A trait the
  person's diet excludes stays too: for a vegan with a milk allergy, baked milk is still milk.
- **Everyone in the party** needs the switch, as with cooked food. Guests never get it.
- **Who eats more gets a lower limit.** A portion is one adult serving; a person set to "eats rather
  more" is planned 1.25 of it (`PortionFactors`). The stored protein times that factor must stay within
  the limit of rule 5, otherwise nothing is lifted for this person. Smaller portions (children, "eats
  rather less") never raise the limit, and the age band is not multiplied in. The factor reaches the
  pure rule as a plain number. This is the one place where the appetite touches a verdict; stage 2 says
  so in `docs/features/kids.md`, the comment on `Appetite` and the help.
- **The wheat has to stay.** If a wheat line is a problem for anyone in the party, or the household's
  version swaps it, the cake is baked with another flour and the rule no longer holds. Then nobody's
  `BakedFine` counts for that recipe. This is decided once per recipe and party, from stored flags,
  before the lines are rated.
- **Swaps:** a substitute that still holds the allergen (lactose-free milk for milk) keeps the mark only
  as the same kind of food in the same amount; every other substitute counts as not baked.
- **Unchanged and strict:** scanned products, traces, eating out, the plate photo, the allergy card and
  the guest form. A restaurant cannot be asked for 30 minutes at 180 °C.

### 3. What people read

German first; the other languages follow with stage 2.

| Place | Text |
|---|---|
| Block title | Verbacken |
| Hint | Nur, wenn deine Allergiepraxis es dir erlaubt hat. Gilt für durchgebackenen Teig mit Weizenmehl, nicht für Käse, Pfannkuchen, Füllung oder Glasur. |
| Switch | Milch: Verbackenes geht / Ei: Verbackenes geht |
| Verdict line | Passt: Milch und Ei nur verbacken. |
| "Why?" | Allergen, hier aber in Weizenteig verbacken: für euch ok. |

- The verdict line names the allergen on every lifted recipe, so Green never hides milk or egg.
- **Cooked pollen food in the same recipe:** pollen has its own line ("Passt: Heikles nur gekocht oder
  gebacken.", `Verdict.Green.Cooked`). When both lifts apply, the milk and egg line wins, because these
  allergens have to be named; "Why?" lists the lines of both.
- "Why?" shows what the ingest relied on, from the stored field: time, temperature and amount per portion.
- **Glossary** (`docs/design/README.md`, stage 2): "Verbacken" = milk or egg baked through in a wheat
  dough, set apart from "Gekocht" (pollen food, any heating).
- Never "try", "test", "ladder", "step", "probably" or a share of people who tolerate it.
- Help gets one question: what "baked" means here, that the app cannot tell who tolerates it, and that
  a reaction means switching it off and calling the practice.

## Stages

| Stage | Slug | What | State |
|---|---|---|---|
| 1 | `baked-milk-egg-detect` | `bake_evidence.py`, `BakedRule`, stored field, ADR, golden cases, and the measurement below; nothing visible, no verdict changes | open |
| 2 | `baked-milk-egg-fine` | setting, rule, switches, verdict line, "Why?", help, tour spot, all languages, app API | open, only after stage 1 passes |
| 3 | `baked-milk-egg-bought` | bought sponge fingers, biscuits and rusks as recipe lines: check whether label order (milk third or later, [DRACMA]) can be used at all | open, may end as rejected |

**Gate between 1 and 2:** at least 100 real baking recipes from the allowed portals plus 50
counter-examples, each `baked` mark read by hand. **Not one wrong mark** is allowed; a missed cake is fine.
The counter-examples are dishes from rule 6 and, at least 15 of them, cakes with little or no wheat
whose title and steps do not give it away (gâteau au chocolat, nut and almond cakes, sponges with
starch), and at least 10 with two mixtures: crust plus egg custard with a spoon of flour (apple cake
with "Guss"), crust plus sponge, cake with a baked cheese or cream filling. Portal recipes have no homemade links, so the tests below cover those. The share of cakes
found is reported as well, with the rule each missed cake failed on: if it is so low that the switch would hardly ever do anything, stage 2 is not built and the idea goes to `rejected.md`.

## Tests

- **Ingest:** one failing case per rule, each differing from a passing cake in that one point (25 min,
  170 °C, fan only, rye flour, 3 eggs with 1 tbsp of wheat flour, a nut cake with 2 tbsp of wheat flour,
  enough wheat flour plus cornflour, plus each borderline ingredient of rule 3, "180 °C" without a
  heating mode, flour enough for the egg or the milk but not for both, a line without nutrition values, no nutrition table, icing
  from the same butter, 6 portions instead of 12, no amount), and every dish of rule 6.
- **One dough:** shortcrust from 250 g wheat flour plus a custard of 3 eggs, cream and 1 tbsp of flour,
  45 min at 180 °C, 12 pieces, once with one flour line and once with two: no line is baked, the butter
  of the crust neither. The same custard without flour. A flour line the steps never name. As the passing
  counterpart a sponge whose steps name the flour twice for the same dough, with icing on top.
- **Homemade:** a marked sponge used in a dessert, with a scale above 1, below 1 and without one; a
  homemade recipe in place of the flour, and of the butter, in the host's own dough. No `baked` in the
  merged domain flags nor in the stored output.
- **Domain:** off by default; an amount that fits one portion but not 1.25; milk and pollen lifted in one
  recipe; lactose stays; vegan stays; one strict person in the party; a coeliac
  person in the party; swaps with and without the allergen; unknown stored values ignored. Mutation
  score not below the floor.
- **Old rows:** a flag without `baked` rates exactly as before.
- **E2E (phone):** switch appears with the chip, survives saving, a cake turns Green with the verdict
  line, pancakes stay as they were.

## Risks

- **A false "baked" can cause a severe reaction.** Hence all rules at once, the gate, and off by default.
- **Real ovens differ:** a cake taken out early is not covered by what the recipe says. The hint says
  "durchgebacken", and "Why?" shows the time so it can be followed.
- **Two portions** hold twice the tested amount. The planned portion is covered (Design 2, "Who eats
  more"), a second helping is not: a known limit. The amount in "Why?" is per portion and says so, and
  the help names it.
- **Read as advice to try it.** The hint starts with the condition, and nothing in the app promotes the
  switch (no tip, no suggestion after a filter with few hits).

## Rejected alternatives

- **`Milk` and `Egg` as heat-labile traits with "Gekocht geht":** custard and quiche would turn Green.
- **Ladder steps as levels** (biscuit, muffin, pancake, cheese): a treatment plan that belongs to the
  practice, and [iMAP] is not made for an IgE allergy.
- **A third heat state `baked`:** one value per line cannot say "raw for pollen, baked for milk" when a
  line has several foods, and every reader of `heated` would have to learn it.
- **Listing foods under "Tolerated":** that lifts histamine and lactose for a food everywhere, and by
  design never an allergy.
- **A confirmation dialog:** the condition in the hint is read each time, a dialog is clicked away once.

## Out of scope

Other allergens, baked goods judged by scan, reminders to eat baked food regularly, amounts per week,
any way of finding out whether someone tolerates it.

## Acceptance

Stage 1: the gate passes and no verdict changes. Stage 2: with the switches off every verdict is the
same as before; with them on only recipes with one dough that meet all six rules change, each says so in its verdict
line, and no strict person, guest or diet is affected.

## Sources

Read on 2026-12-24, through summaries of the pages; stage 1 checks the numbers against the full texts
before they go into code.

- [DRACMA] World Allergy Organization, "DRACMA guidelines update XVI: Nutritional management of cow's
  milk allergy", World Allergy Organ J 2024;17(8):100931, PMC11369454.
- [BMED] Leonard S. A., "Debates in allergy medicine: baked milk and egg ingestion accelerates resolution
  of milk and egg allergy", 2016, doi 10.1186/s40413-015-0089-5, PMC4727383.
- [OHSU] Oregon Health & Science University, "Baked egg recipe" (for the food challenge).
- [ASCIA] Australasian Society of Clinical Immunology and Allergy, "Baked egg muffin recipe", 2023. It bakes
  for 20 min, so only its flour is used.
- [EVE] Evelina London, "Sponge muffins to use in baked egg challenges".
- [WAO15] "Baked egg goods without wheat flour carry an increased risk of reaction", World Allergy
  Organization symposium 2015, abstract 1011.
- [S2k] Worm M. et al., "Update of the S2k guideline on the management of IgE-mediated food allergies",
  Allergologie Select 2021;5:195-243, PMC8276640.
- [IMP] Imperial College Healthcare NHS, "Dietary advice for egg allergic children who tolerate baked egg".
- [HIL] The Hillingdon Hospitals NHS, "Dietary advice for cow's milk allergic children: baked milk".
- [CUH] Cambridge University Hospitals NHS, "Introducing egg into your child's diet at home".
- [iMAP] iMAP milk ladder and recipes, Gloucestershire Hospitals NHS copy.
