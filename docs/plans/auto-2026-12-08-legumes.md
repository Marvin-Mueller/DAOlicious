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

## Fit

1. **Flow and navigation:** legumes are one more thing a person avoids, so they live where
   every avoided trait lives: the "Allergies and more" chips on the person page and the
   guest sheet (both `TraitFields`), in "More". No new page, tab or settings section; the
   recipe page explains the verdict as for every trait.
2. **Concepts:** no new list or store: one `FoodTraits` value. The only new idea is a
   family ("avoiding legumes also avoids soy, peanut and lupin"). It lives in
   `TraitFamilies.Expand`, next to `DietRules`, which already widens avoided traits for
   diets, and is documented as **the one place** for "avoiding X also avoids Y".
   Why at runtime: the members (soy, peanut, lupin) are existing allergens whose flags are
   already stored; expanding the *avoided* set is a constant bit mask, needs no new flags for
   old recipes and keeps the "why?" text specific ("contains soy"). Single tree nuts (#200)
   solve a different job at ingest (`TreeNutKinds.Normalize` keeps an *ingredient's*
   parent and child traits consistent, e.g. generic "Nüsse" makes each nut "depends on the
   product"); that is ingredient data, not a hierarchy of choices. If an avoid-side rule
   for nuts is ever needed ("nuts" covers each single nut), it goes into `TraitFamilies`,
   so the app keeps one concept for "this trait covers those".
3. **Design system:** the existing chip component; nothing styled by hand.
4. **Code architecture:** fits `docs/architecture.md`: data in the knowledge base
   (ingest), the runtime compares stored trait names with a pure mask in the domain; no
   page logic, no new store.

Nothing had to be restructured.

## Design

- `Domain/Traits.cs`: `FoodTraits.Legumes = 1L << 48` (a bit no open trait PR uses: FODMAP
  27–29, salicylates 30, nickel 31, single tree nuts 40–47; a domain test now fails CI on
  any duplicate or multi-bit trait value); new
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
- Bits vs. the parallel trait PRs: names are what is persisted, bits may move on conflict;
  `FoodTraitsTests.EveryNamedTrait_IsADistinctSingleBit` catches a collision in CI.

## Acceptance criteria

- A person who picks legumes gets red or yellow for lentil, bean, chickpea and tofu dishes,
  "check the label" for curry powder; nobody else's verdict changes.

## Out of scope

- Carob and guar gum, tamarind, liquorice (Fabaceae, but not what a legume-free diet means).
- Single legume choices; FODMAP GOS (wish 8a covers it as its own trait).
