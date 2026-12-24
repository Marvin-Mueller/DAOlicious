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

New pure module `ingest/daolicious_ingest/baked_state.py`; it may reuse the step helpers of
`heat_state.py`. A line is baked only when **every** rule holds; anything missing or unclear means
"not baked":

1. **Food:** milk, buttermilk, yoghurt, quark, cream, butter, or whole egg, egg white or egg yolk.
   Never cheese, chocolate, or a bought product that contains milk or egg. A line of several foods
   only when all of them qualify.
2. **Into the dough:** the steps mix it into the same dough or batter as the flour, before the oven.
   No other step uses it. Glaze, filling, frosting, topping, "for the tin" and "the rest" do not count.
3. **Wheat flour:** the dough holds wheat or spelt flour in grams, with at least 1 g of flour per
   1.5 g of all milk lines together. That is the cup rule of [DRACMA] at about 240 g milk to 150 g
   flour (our conversion, slightly stricter). Gluten-free, rye, oat, nut and starch doughs: not baked.
4. **Oven:** a step names at least 180 °C top and bottom heat and at least 30 minutes; with a range the
   lower number counts. A recipe that names only fan heat is not baked until stage 1 has a source for
   the conversion.
5. **Amount:** per portion no more than what was tested: 1.3 g milk protein and 2.2 g egg protein, all
   lines of the allergen together, from the stored nutrition data (roughly 40 ml of milk or a third of
   an egg). No portion count or no amount: not baked.
6. **Kind of dish:** never pancakes, waffles, crêpes, Yorkshire pudding, quiche, gratin, soufflé,
   clafoutis, cheesecake, custard tart, brownies, or anything with a soft or liquid centre, whatever
   the other rules say.

Biscuits baked for 12 minutes fail rule 4 on purpose.

**Stored:** `"baked": ["Milk"]` in the flag (absent = none), the allergens of the line that count as
baked. `flags_version` goes up by one, no schema change, re-rating as in ADR 0019. A value that is
neither `Milk` nor `Egg` is ignored when read.

### 2. Per person (runtime)

- `IntoleranceSettings.BakedFine`, a mask, only `Milk` and `Egg`. New pure `TraitBakeRule` next to
  `TraitHeatRule`; `VerdictRule.LoadFor` drops the allergen where the line stores it as baked.
- **Only the allergy is lifted.** Lactose, histamine and every other trait of the line stay. A trait the
  person's diet excludes stays too: for a vegan with a milk allergy, baked milk is still milk.
- **Everyone in the party** needs the switch, as with cooked food. Guests never get it.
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
- "Why?" shows what the ingest relied on: time, temperature and amount per portion.
- Never "try", "test", "ladder", "step", "probably" or a share of people who tolerate it.
- Help gets one question: what "baked" means here, that the app cannot tell who tolerates it, and that
  a reaction means switching it off and calling the practice.

## Stages

| Stage | Slug | What | State |
|---|---|---|---|
| 1 | `baked-milk-egg-detect` | `baked_state.py`, stored field, ADR, golden cases, and the measurement below; nothing visible, no verdict changes | open |
| 2 | `baked-milk-egg-fine` | setting, rule, switches, verdict line, "Why?", help, tour spot, all languages, app API | open, only after stage 1 passes |
| 3 | `baked-milk-egg-bought` | bought sponge fingers, biscuits and rusks as recipe lines: check whether label order (milk third or later, [DRACMA]) can be used at all | open, may end as rejected |

**Gate between 1 and 2:** at least 100 real baking recipes from the allowed portals plus 50 dishes from
rule 6, each `baked` mark read by hand. **Not one wrong mark** is allowed; a missed cake is fine. The
share of cakes found is reported as well: if it is so low that the switch would hardly ever do
anything, stage 2 is not built and the idea goes to `rejected.md`.

## Tests

- **Ingest:** one failing case per rule, each differing from a passing cake in that one point (25 min,
  170 °C, fan only, rye flour, icing from the same butter, 6 portions instead of 12, no amount), and
  every dish of rule 6.
- **Domain:** off by default; lactose stays; vegan stays; one strict person in the party; a coeliac
  person in the party; swaps with and without the allergen; unknown stored values ignored. Mutation
  score not below the floor.
- **Old rows:** a flag without `baked` rates exactly as before.
- **E2E (phone):** switch appears with the chip, survives saving, a cake turns Green with the verdict
  line, pancakes stay as they were.

## Risks

- **A false "baked" can cause a severe reaction.** Hence all rules at once, the gate, and off by default.
- **Real ovens differ:** a cake taken out early is not covered by what the recipe says. The hint says
  "durchgebacken", and "Why?" shows the time so it can be followed.
- **Two portions** hold twice the tested amount. The amount in "Why?" is per portion and says so.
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
same as before; with them on only recipes that meet all six rules change, each says so in its verdict
line, and no strict person, guest or diet is affected.

## Sources

Read on 2026-12-24, through summaries of the pages; stage 1 checks the numbers against the full texts
before they go into code.

- [DRACMA] World Allergy Organization, "DRACMA guidelines update XVI: Nutritional management of cow's
  milk allergy", World Allergy Organ J 2024;17(8):100931, PMC11369454.
- [BMED] Leonard S. A., "Debates in allergy medicine: baked milk and egg ingestion accelerates resolution
  of milk and egg allergy", 2016, doi 10.1186/s40413-015-0089-5, PMC4727383.
- [S2k] Worm M. et al., "Update of the S2k guideline on the management of IgE-mediated food allergies",
  Allergologie Select 2021;5:195-243, PMC8276640.
- [IMP] Imperial College Healthcare NHS, "Dietary advice for egg allergic children who tolerate baked egg".
- [HIL] The Hillingdon Hospitals NHS, "Dietary advice for cow's milk allergic children: baked milk".
- [CUH] Cambridge University Hospitals NHS, "Introducing egg into your child's diet at home".
- [iMAP] iMAP milk ladder and recipes, Gloucestershire Hospitals NHS copy.
