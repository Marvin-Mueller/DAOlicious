# Plan: legumes as an avoidable trait (wish 10c)

Status: built · Date: 2026-12-08 · Origin: automatic (Marvin's wish 10c, shared scope in
[more-intolerances.md](more-intolerances.md))

## Problem and benefit

People who avoid legumes (legume allergy beyond peanut and soy, some FODMAP or gout diets,
personal intolerance) had no way to say so: beans, lentils, peas and chickpeas were not
flagged at all, so a lentil dal stayed green. One chip under "Allergies and more" now covers
them, including soy, peanut and lupin.

## Alternatives considered

- **Add "Legumes" to every soy, peanut and lupin entry in `traits.json`.** Rejected: about
  40 entries change, every golden line with soy would read "Legumes, Soy", the "why?" text
  would say "contains soy and legumes", and recipes rated before would need new flags.
- **Implication at runtime (chosen).** `TraitFamilies.Expand` widens the avoided traits:
  whoever avoids legumes also avoids soy, peanut and lupin. Pure, a bit mask, no lookup;
  it sits next to `DietRules`, which does the same for diets. The ingredient keeps its most
  specific trait, so the reason names "soy" for tofu.
- **Separate sub-traits per legume (beans, lentils, peas).** Out of scope; the wish asks for
  one trait. Single choices could follow the pattern of wish 10a (single tree nuts).

## Design

- `Domain/Traits.cs`: `FoodTraits.Legumes = 1L << 40` (a high free bit, so the parallel
  trait PRs 8a, 9a, 9b, 10a, 10b that take the next bits after 26 do not collide); new
  static `TraitFamilies.Expand`. `IntoleranceSettings.EffectiveAvoid` runs through it.
- `Knowledge/data/traits.json`: section "Legumes [BOT]": `bohne`, `erbse`, `linse` as word
  parts, `zuckerschote`, `kefe` (Swiss), `cannellini`, `borlotti`, `dal`/`dhal`, `falafel`,
  `bockshornklee`, `methi`; existing neutral entries that swallowed a longer word now carry
  the trait (`butterbohne`, `speckbohne`, `erbsenmehl`, `kichererbsenmehl`, `linsenmehl`,
  `erbsenmilch`, `linsenhack`, `erbsenhack`, `hummus`). "Depends on the product": curry
  (fenugreek), glass noodles (starch source). Counterexamples neutralised: cocoa, coffee,
  vanilla, tonka, jelly and chocolate beans, savory (`bohnenkraut`). `sojabohne` swallows
  `bohne` so soy beans keep only "soy".
- `Web/Components/UI/TraitText.cs`: `Legumes` in "More" and its word; key `Trait.Legumes`
  in all five locales.
- Sources: `docs/knowledge-base/sources.md`, row BOT.

## Architecture

Ingest stores the trait name in `flags_json` as for every trait (ADR 0007); the knowledge
base is part of the re-rating hash (ADR 0019), so existing recipes pick up the new flags on
the next start without a `flags_version` bump. The runtime only compares bit masks: the
family expansion is a constant mask like the diet presets. No new project, store or
dependency.

## Tests

- Golden set: 19 new lines (beans, lentils, peas, chickpeas, snow peas, hummus, falafel,
  fenugreek, counterexamples) plus three changed lines (butter beans, glass noodles, curry
  powder).
- Domain: legumes cover soy/peanut/lupin but not the other way round; soy drink is no
  substitute for a legume avoider; "may contain" asks to check the label.
- Web: the person page offers the `Legumes` chip.

## Risks

- `bohne`, `erbse`, `linse` as word parts could hit non-legumes; covered by the neutral
  entries above and the golden counterexamples.
- Bit 40 vs. the parallel trait PRs: names are what is persisted, bits may move on conflict.

## Acceptance criteria

- A person who picks legumes gets red or yellow for lentil, bean, chickpea and tofu dishes,
  "check the label" for curry powder; nobody else's verdict changes.

## Out of scope

- Carob and guar gum, tamarind, liquorice (Fabaceae, but not what a legume-free diet means).
- Single legume choices; FODMAP GOS (wish 8a covers it as its own trait).
