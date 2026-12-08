# Grouped allergy picker

Status: built · Date: 2026-12-08 · Origin: automatic (wish 10d, ADR 0029)

## Problem and benefit
"Allergies and more" on the person page and in the guest sheet showed eight common chips and
a flat "More" with every other trait plus the eight single nuts. With the traits of wishes
7 to 10 it grows to about 40 chips nobody scans. ADR 0029 designed one picker: chosen first,
common next, all traits by group behind a disclosure with a search field.

## Alternatives
- Keep "More" flat and only add the search: still one unsorted wall of chips.
- Separate page or sheet: rejected in ADR 0029 (hides the most important setting, a sheet
  inside the guest sheet).

## Fit
1. Flow: the existing section "Allergies and more" (`TraitFields`), shared by the person page
   and the guest sheet. No new page, tab or section.
2. Concepts: one set of chosen traits (`Avoid`), unchanged form field `avoid`. The catalogue
   (`TraitText.Groups`, `TraitText.Members`) replaces the separate `More` and single-nut
   lists; no page keeps its own list.
3. Design system: reuses `.chip-choices`, `details.more` and `.search`; new pattern "grouped
   picker" (search inside the disclosure, group headings, indented family) is documented in
   `docs/design/README.md` and shown on `/design`.
4. Architecture: presentation only (Web catalogue, component, one small script). Domain,
   ingest, runtime and the stored profile are unchanged.
Restructured: "Own experience" moves below the picker on the person page (ADR 0029, 6); the
changelog says so.

## Design
- Chosen traits as ticked chips under "Selected", then "Common" (the six common chips of ADR 0029 not chosen yet; fructose and sorbitol move to "Sugars"),
  then "All N" (N = every selectable trait). Inside: search field (shown only with JS), groups
  "Allergens (EU)", "Sugars", "Plant families", "Other" with the remaining chips; single nuts indented under
  their family hint. Empty groups are not rendered.
- Every trait renders exactly once, so one checkbox per trait reaches the form (ticking a
  chip never leaves a second, stale copy).
- `js/trait-picker.js`: filters chips by name (accents folded) while typing, hides empty
  rows, labelled parts ("Selected", "Common"), families and groups, shows "Nothing found."; Enter does not submit the form.

## Tests
- Unit (`TraitTextTests`): catalogue offers every non-diet trait once, family members only
  under their parent, group titles in every language.
- E2E (`trait-picker.spec.ts`, phone and desktop): search filters and hides groups, Enter
  does not submit, no-match note; a trait ticked deep in the picker leads it after saving.
  `single-nuts.spec.ts` follows the new structure. a11y gate covers the person page.

## Risks
- Parallel trait PRs (#194, #198, #199, #201, #202) add their traits to `TraitText.More`,
  which no longer exists: whichever merges second gets a compile error and moves the trait
  into a group of `TraitText.Groups` (one line). The catalogue unit test fails for any trait
  that is not offered.

## Out of scope (later)
- "How strict?" rows per chosen trait (ADR 0029, 6): need `SmallAmountsFine` from #192
  (trait-dose), not on master yet; that PR or a follow-up moves its switches here.
- "Low FODMAP" preset chip at the top of "Sugars and FODMAP" (#194) and the group
  "Plant families" (#201, #202): they arrive with their traits.
