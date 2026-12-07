# Plan: vegan stays vegan when "rennet is OK" was ticked before

Status: in review (PR #31) · Date: 2026-12-07 · Origin: automatic (backlog `diet-rennet-fix`,
review findings of the diet settings stage)

## Problem and benefit

The switch "cheese with animal rennet is OK" is only shown for pescetarian and vegetarian
(CSS `:has`), but a hidden checkbox is still posted. A person who switches from vegetarian
to vegan keeps `AllowAnimalRennet = true`, and `EffectiveAvoid` then drops animal rennet
from the vegan block: an ingredient with only animal rennet (e.g. "Lab") shows as fitting.
A wrong green is the worst error for this app. The save endpoint also accepted every trait
name, including diet-only ones (meat, honey, rennet) that are never offered as chips.

## Alternatives considered

- **Fix only the form (JS/CSS)**: rejected, the rule belongs in the domain; old
  `profiles.json` files already hold the bad combination.
- **Clear the flag when loading profiles**: rejected, a migration for a derived value; the
  domain rule covers old files without touching them.

## Design

- Domain: `IntoleranceSettings.RennetAllowed` = switch on **and** diet pescetarian or
  vegetarian; `EffectiveAvoid` uses it.
- Endpoint `/profile/speichern`: stores the switch only for those two diets; `ParseTraits`
  keeps only traits offered as chips (`TraitText.Selectable`).

## Architecture

Pure domain rule plus input validation at the endpoint; runtime stays a comparison.

## Tests

- Domain: vegan with the switch on keeps avoiding rennet, "Lab" is Red; pescetarian with
  the switch still allows it.
- Web: saving vegan with `allowRennet=true` and `avoid=Meat`/`AnimalRennet` stores neither.

## Risks

None known: omnivores never avoid rennet, pescetarians and vegetarians behave as before.

## Out of scope

Merging `FlagText.Trait` and `TraitText.TraitName` (backlog `merge-trait-texts`).
