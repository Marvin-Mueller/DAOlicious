# "How we rate" names everything

Status: built 2026-12-08 · origin: automatic (backlog entry `about-text-all-traits`, UX walkthrough)

## Problem and benefit
The settings section "So bewerten wir" (`About.Text`) listed histamine, lactose, fructose,
sorbitol, allergens and diet only. The person page has offered salicylates, nickel, the other
FODMAP groups, nightshades and legumes for a while, so the one sentence that explains the
rating was incomplete and made those choices look unrated.

## Alternatives
- Build the list from the trait catalogue at runtime: one sentence assembled from many words
  reads badly in five languages and needs grammar per language. Rejected.
- Only add "and more": says nothing. Rejected.

## Fit
Same place, same sentence, same terms as the trait chips (`Trait.*` keys). The section gets a
`data-tour="about-rating"` target so the News item's "Show me" can point at it. Nothing new.

## Design
`About.Text` in de, en, es, gsw-zh, gsw-be names the FODMAP groups, salicylates, nickel,
nightshades and legumes and ends with "everything else set for a person", so a later trait is
still covered. A unit test checks that every language names the trait words as the chips spell
them.

## Architecture
Texts only (Locales, ADR 0008); no code path changes.

## Tests
`TraitTextTests.AboutText_NamesEveryKindOfTrait` for five languages; News fragment format tests.

## Out of scope
The help page and the knowledge article "How we rate" (they already describe each trait).
