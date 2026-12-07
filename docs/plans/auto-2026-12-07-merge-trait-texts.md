# Plan: one place for trait names

Status: done · Date: 2026-12-07 · Origin: automatic (backlog `merge-trait-texts`, review note #65)

## Problem and benefit
The names of food traits (allergens, diet traits) lived in two places: `FlagText.Trait`
(sentence form, "egg") and `TraitText.TraitName` (chip form, "Egg"). A new trait had to be
wired up in two files, and it was unclear which one a page should call.

## Alternatives considered
- **Separate locale keys for chip and sentence form** (`Trait.Egg` and `TraitName.Egg`):
  rejected. It doubles 21 keys in six languages, while the chip form follows a fixed rule
  (first letter upper case for the reader's culture, German nouns unchanged) that is
  already tested. If a language ever needs a different standalone word, a key can be added
  for that case only.
- Leave it as it is: rejected, the split is a trap for every new trait (fructose and sorbitol
  just went through it).

## Design
- `TraitText.TraitWord` (moved from `FlagText.Trait`, renamed): sentence form, used inside
  reasons ("contains egg").
- `TraitText.TraitName` / `TraitNames`: standalone form for chips and lists, built from
  `TraitWord`.
- `FlagText` keeps only the reason sentences and calls `TraitWord`.
- No locale, UI or data change.

## Architecture
Web project only (`Components/UI`), presentation text helpers. Nothing in ingest or domain.

## Tests
- Existing `TraitTextTests` updated to the new name.
- New: every single `FoodTraits` value has a word in every UI language that comes from its
  `Trait.<Name>` key, so a trait missing from the switch fails the build.

## Risks
None for users: pure move and rename, all texts identical.

## Acceptance criteria
- One file defines trait names; `FlagText` has no trait switch any more.
- All suites green.

## Out of scope
Diet names (already only in `TraitText`), `IngestProcessor.TraitNames` (data keys, not UI).
