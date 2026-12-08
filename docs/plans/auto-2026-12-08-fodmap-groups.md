# Plan: FODMAP groups (wish 8a)

Status: in review · Date: 2026-12-08 · Origin: automatic (Marvin's wish 8a; shared scope,
sources and limits in [more-intolerances.md](more-intolerances.md))

## Problem and benefit

People with diagnosed IBS often follow a low-FODMAP diet. Fructose, sorbitol and lactose are
already covered; fructans (wheat, onion, garlic), GOS (legumes) and mannitol (mushrooms,
cauliflower) are not, so a garlic-heavy pasta looks "fits" for them. With three more traits
and one "Low FODMAP" shortcut, the traffic light and "why?" cover all six FODMAP groups, with
the substitutes that low-FODMAP cooking really uses (garlic oil, spring onion greens, leek
greens, gluten-free grain products).

## Alternatives considered

- **A stored "low FODMAP" choice like a diet** (`IntoleranceSettings.LowFodmap` expanding in
  `EffectiveAvoid`): rejected. Lactose is its own axis, so the flag would also have to reach
  into `VerdictRule`; a person could not drop one group (common after reintroduction, wish
  8b) without a second "except" list. The shortcut writes the five traits plus the lactose
  switch, so every group stays a visible chip that can be unticked on its own, and nothing in
  the runtime changes.
- **One trait "FODMAP"**: rejected. The groups are tolerated very differently per person;
  8b reintroduces them one at a time, which needs separate traits.
- **Per-food values from the Monash app**: not allowed (licensed data, more-intolerances.md).
  Only published group membership of clearly high sources.

## Design

- Domain (`Traits.cs`): `FoodTraits.Fructans` (bit 27), `Gos` (28), `Mannitol` (29), persisted
  by name. `Fodmap.Traits` = the five trait groups; `Fodmap.IsLowFodmap(settings)` = all five
  plus lactose. No change to `VerdictRule`.
- Knowledge base (`traits.json`, ingest only, source [FOD] in `docs/knowledge-base/sources.md`):
  - Fructans on every wheat/rye/barley entry that already carries gluten (flour, bread,
    couscous, bulgur, semolina, crumbs ...), "may" on stock and bouillon (usually onion);
    onion, shallot, leek, garlic, artichoke, Jerusalem artichoke, inulin, chicory root.
    Counterexamples: chives, onion/leek greens, garlic oil, wheat starch; spring onion,
    wild garlic and spelt sourdough "depend on the product". The qualifier "glutenfrei"
    removes fructans too; gluten-free substitutes now fix gluten and fructans.
  - GOS on beans, lentils, chickpeas, peas, soybeans, falafel, hummus, legume flours,
    lentil mince, cashew, pistachio; soy milk "depends". Counterexamples: green beans,
    bean sprouts, coffee/cocoa/vanilla/tonka beans, savory (Bohnenkraut).
  - Mannitol on mushrooms (oyster mushrooms stay unflagged), cauliflower, celery stalk,
    snow peas, mannitol.
  - Substitutes: garlic → garlic oil, onion/shallot → spring onion greens, leek → leek greens.
    Meat substitutes lentils and chickpeas now carry GOS through their own lookup, so they
    no longer solve a dish for someone avoiding GOS.
- Web: three chips under "More" (`TraitText.More`), texts in all five locales; a "Low FODMAP"
  chip under the common chips (`TraitFields.razor`, also in the guest sheet) with one hint
  line (for diagnosed IBS, with a dietitian). The server expands `lowFodmap` to the five traits
  and switches lactose on (`ProfileEndpoints`), so it works without script;
  `wwwroot/js/low-fodmap.js` keeps chip and group chips in step and opens "More".
- Existing recipes pick the traits up through the automatic re-rating (ADR 0019).

## Architecture

Fits ADR 0007 unchanged: intrinsic load decided at ingest from `traits.json`, persisted by
name in `flags_json`; the runtime compares stored names with the profile. No new dependency,
store or contract, no `flags_version` bump (additive trait names). No ADR needed.

## Tests

- Golden set: 20 new real lines with counterexamples; existing wheat, stock, cashew,
  pistachio, butter bean, onion and celery lines updated.
- Knowledge: garlic oil, spring onion greens, gluten-free flour mix solve fructans; lentils
  as a substitute bring GOS along.
- Domain: `Fodmap.Traits`, `IsLowFodmap`; garlic with oil Yellow, defining onion Red, lentils
  only for GOS.
- Web: shortcut expands on the server and turns lactose on, single group alone, chip shown
  ticked; Playwright (phone): tapping the chip ticks the five groups and lactose, opens "More",
  unticking a group unticks the shortcut.

## Risks

- Many dishes turn Yellow or Red for someone on full low FODMAP (wheat, onion, garlic are
  everywhere). That is honest for elimination; 8b (phases) and 8c (amounts) refine it.
- Over-flagging where amounts are tiny (a pinch of garlic powder): no amounts yet (8c).
- No medical promise: one hint line on the profile, "fits" means "according to the list".

## Acceptance criteria

- A person can pick fructans, GOS, mannitol each alone, or "Low FODMAP" for all six.
- Garlic in a sauce is Yellow with garlic oil for that person and unchanged for everyone else.
- CI green, golden set exact.

## Out of scope

Phases and reintroduction (8b), amounts per serving (8c), regrouping the picker (10d),
legumes as a family trait (10c).
