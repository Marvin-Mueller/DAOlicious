# Plan: Salicylates as a trait (wish 9a)

Status: in review · Date: 2026-12-08 · Origin: automatic (developer agent), Marvin's wish 9a
in `docs/automation/ideas.md`; shared scope in [more-intolerances.md](more-intolerances.md)

## Problem and benefit

Salicylate sensitivity is often named together with histamine intolerance: the same people
react to spices, berries, tomato paste or wine and are told to try a low-salicylate diet.
Today they cannot mark it, so a recipe with a lot of curry and cinnamon shows "fits". A
trait `Salicylates` per person makes the traffic light and "Why this rating?" cover it,
with the same honesty rules as every other trait.

## Alternatives considered

- **A load axis of its own with classes (low/moderate/high/very high) like histamine**:
  rejected. The sources disagree too much for four classes (Swain 1985 measured much
  higher values than later studies for many foods), and values depend on variety, ripeness
  and drying. A class axis would suggest a precision the data does not have and touch every
  layer. One trait for the foods that are high in *every* source reuses ADR 0007 (word
  parts, "contains" vs. "depends on the product", substitutes with `fixes`, persistence by
  name, chips, "why?" texts, golden set) without an engine change.
- **Flag every food any list calls moderate or higher** (most fruit and vegetables,
  almonds, olive oil): rejected. Most recipes would turn yellow and the light would stop
  helping; the plan asks for the conservative set.
- **Hold the list in the private data repo like SIGHI**: not needed. The entries are our
  own selection of food groups that published papers and public hospital leaflets name;
  no per-food value table is copied (same as [FM]).

## Fit

1. **Flow and navigation:** salicylates are one more thing a person avoids, so they live
   where every other avoided trait lives: the "Allergies and more" chips on the person page
   and the guest sheet (both use `TraitFields`), in "More". No new page, tab or setting
   section. The verdict and "Why this rating?" on the recipe page explain it like every
   other trait.
2. **Concepts:** no new concept. It is a `FoodTraits` value like fructose and sorbitol
   (ADR 0007): same word-part matching, same "contains" / "depends on the product", same
   substitute `fixes` and remaining load, same per-person avoid list. The lower certainty is
   one clause in the existing "why?" sentence, not a second rating scale. No parent/child
   hierarchy is needed (unlike tree nuts or legumes).
3. **Design system:** the existing chip component; nothing styled by hand.
4. **Code architecture:** fits `docs/architecture.md` as is: data in the knowledge base
   (ingest), the runtime only compares stored trait names; wording stays in `FlagText` and
   `TraitText`, the single places for trait texts. Bit 30 avoids the bits the parallel
   trait PRs use (FODMAP 27–29, tree nuts 40–47, legumes, nightshades); names are what is
   persisted.

Nothing had to be restructured. Once "More" grows past about 25 choices, wish 10d groups the
picker.

## Design

- Domain: `FoodTraits.Salicylates` (bit 30; the open FODMAP PR takes 27–29, the
  bit position may change, names are persisted). No change to `VerdictRule`.
- Knowledge base (`traits.json`, ingest only), source [SAL] in
  `docs/knowledge-base/sources.md`:
  - **Contains**: cinnamon, turmeric, cumin, garam masala, curry powder, paprika powder
    (incl. the grades "edelsüß", "rosenscharf"), cayenne, chili powder and flakes,
    allspice, anise and star anise, fenugreek, oregano, herbes de Provence, mint (incl.
    apple mint), tomato paste, raspberries, strawberries, blueberries, currants,
    lingonberries, cranberries, blackberries, dried fruit (mixes, raisins, sultanas,
    currants, dried apricots, dates), honey, wine (word and suffix, port), black and green
    tea, matcha, Worcestershire sauce.
  - **Depends on the product**: thyme, rosemary, tarragon, dill (high when dried, much
    lower fresh), plain "Tee" (black, green and most herbal teas are high), curry paste.
  - Counterexamples in the golden set: fresh peppers, passata, grapes, lemon balm,
    "Teelöffel".
  - Substitute: maple syrup for honey also solves salicylates (low in the RPAH lists).
    Grape juice for wine does not (grapes are high too): the remaining load says so.
    Spices and berries get no substitute; they carry their dish, so Red/Yellow stays honest.
- Web: chip in "More" (`TraitText.More`), `Trait.Salicylates` in all five locales. When the
  trait matters for the chosen people, "Why this rating?" adds one clause
  `Why.Salicylates` ("salicylate levels vary with variety and ripeness"), so the lower
  certainty is visible where the verdict is explained.
- Existing recipes pick the trait up through the automatic re-rating (ADR 0019): the
  knowledge base is an embedded resource, so the rules stamp changes with this deploy.

## Architecture

Fits ADR 0007 unchanged: intrinsic load decided at ingest from `traits.json`, persisted in
`flags_json`; the runtime only compares stored trait names with the profile. No lookup, no
network, no new dependency or file, no `flags_version` bump (trait names are additive).

## Tests

- Golden set: 25 new real lines (spices, herbs fresh vs. dried, berries, tea) with
  counterexamples; 13 existing lines updated (wine, honey, curry, dried fruit, tomato paste,
  cinnamon, apple mint, Worcestershire sauce). Canonical names regenerated via the parser.
- Knowledge: tomato paste carries only salicylates; maple syrup clears honey, fructose and
  salicylates; grape juice keeps salicylates as remaining load.
- Domain: cinnamon as garnish is Yellow only for who avoids salicylates.
- Web: the person page offers the chip; "why?" adds the certainty clause for certain and
  uncertain salicylates and not for other traits.

## Risks

- Over-flagging where a spice is a pinch: shows Yellow (leave out or sparingly), not Red,
  unless the spice carries the dish. Amount classes come with `trait-dose` (7b).
- Under-flagging of fruit and vegetables that some lists call high (apricot, pineapple,
  peppers, olive): deliberate, the sources disagree.
- No medical promise: as with all traits, "fits" means "according to the list".

## Acceptance criteria

- A person with "salicylates" sees a curry with cinnamon as "with adjustment" or "doesn't
  fit" depending on the role; "why?" names salicylates and the certainty note; a person
  without the trait sees no change.
- Chip visible and saved on the phone, light and dark.
- `scripts/check.sh` green.

## Out of scope

- Amounts per serving (7b), a grouped picker (10d), medicines and cosmetics.
