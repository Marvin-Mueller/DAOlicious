# Intolerance settings that scale (fit stage)

Status: decided (docs and design only) · Date: 2026-12-08 · Origin: automatic, Marvin's wish 7·
Decision record: [ADR 0029](../adr/0029-intolerance-settings-that-scale.md) ·
Shared scope of all stages: [more-intolerances.md](more-intolerances.md)

## Problem and benefit
Wishes 7a to 10d roughly double the traits a person can pick (21 to about 40) and add options
per trait (small amounts, reintroduction results). Each stage on its own would add a section, a
switch list or a phase model; the person page would become a long form and the "why?" panel a
list of trait names. This stage decides once how settings grow, so the later stages slot in
and the page stays short for most people.

## Alternatives considered
- **A section per topic** (FODMAP, nuts, plant families): triples the page, same trait twice.
- **A dedicated allergies page or full-screen sheet**: one level deeper for the most important
  setting, and a sheet inside the guest sheet.
- **"Low FODMAP" as a fourth diet**: diets are exclusive, FODMAP combines with any diet, and a
  stored preset drifts once a group is unticked.
- **Separate switch lists for options** (as `SmallAmountFields` in #192 today): every option
  repeats the trait name in a second place; the person has to match them up.

## Fit (developer.md 4b)
1. **Flow and navigation:** settings stay on the person page (`/profile/person/<id>`), in the
   existing section "Allergies and more" (`TraitFields`), which the guest sheet shares. No new
   page, tab, header button or settings section. FODMAP phases start in the diary like every
   phase.
2. **Concepts:** one set of chosen traits (`Avoid`); options are a strictness of the chosen
   trait, stored in the existing `SmallAmountsFine` mask (ADR 0028); reintroduction results
   write into the same state; presets work like diets (ADR 0007); phases reuse the diary
   phases (ADR 0025). No new store, no second kind of phase, no second per-person switch list.
3. **Design system:** chips, `details.more`, the search field of the recipe list, segmented
   radio control and hairline rows already exist. New: the search inside a disclosure, group
   headings inside a chip set, indented sub-chips for families. Stage 10d adds these three to
   `docs/design/README.md` and `/design`.
4. **Code architecture:** families are domain knowledge (they change flagging), so a small
   pure `TraitFamily` next to `FoodTraits`; grouping, order and presets are presentation and
   live in one Web catalogue (`TraitText` grown). Runtime stays a bit comparison (ADR 0001).
   Restructured: the order of the person page (own experience moves below the picker) and the
   separate small-amounts section folds into the picker. Both happen in 10d and are named in
   its PR and changelog.

## Design
Mock-ups (phone, 390 px, light and dark), rendered on the live page with the real tokens by
[`docs/design/mockups/intolerance-settings.js`](../design/mockups/intolerance-settings.js):

- **Person page, picker closed:** "Intolerances" (histamine, lactose with their options) →
  "Allergies and more": chosen traits as ticked chips (Fructose, Sorbitol, Hazelnut) → "Common"
  six → "Search all 41" → "How strict?" rows for Fructose and Sorbitol
  (`Avoid | Small amounts ok`, one-line example) → "Own experience" → diet → dislikes.
- **Picker open:** search field ("e.g. celery, nightshades"), groups "Allergens (EU)" with
  "Nuts (all)" and the eight single nuts indented under it, "Sugars and FODMAP" with the
  preset chip "Low FODMAP: all six" and its one-line note (for diagnosed IBS), "Plant
  families", "Other" (pork, alcohol, salicylates, nickel).
- **Guest sheet:** the same picker without "How strict?" rows (guests are rated strictly).
- **Recipe "why?":** unchanged shape, one row per ingredient; trait words limited to the
  party's traits, most specific family member, at most two then "and N more".

Data model: no change in this stage. Later: `TraitFamily` (10a), catalogue groups (10d),
diary phase kind (8b). All additive; existing `profiles.json` stays readable.

## Architecture
Fits `docs/architecture.md` as it is: domain gets only the family relation (pure), Web gets the
catalogue and the component; ingest untouched by this stage; runtime unchanged. ADR 0029
records the settings model and the navigation decision.

## How each stage builds into it
| Stage | Builds |
|---|---|
| 7b `trait-dose` | strictness `SmallAmountsFine`; its switches move into "How strict?" in 10d |
| 8a `fodmap-groups` | three traits in group "Sugars and FODMAP", preset chip "Low FODMAP" |
| 8b `fodmap-phases` | diary phase kind "FODMAP", result written per group as strictness |
| 8c `fodmap-dose` | thresholds for FODMAP traits; their "How strict?" row appears on its own |
| 9a, 9b | traits in group "Other" |
| 10a `single-tree-nuts` | `TraitFamily` TreeNuts → eight nuts, sub-chips in "Allergens (EU)" |
| 10b, 10c | traits in group "Plant families" |
| 10d `traits-picker-groups` | the picker itself: catalogue groups, search, chosen-first, strictness rows, section order, design-system entries |

## Test strategy (for the building stages)
- Unit: catalogue covers every selectable trait exactly once; family covers children; preset
  ticks exactly the six; strictness ignored for traits not avoided.
- E2E (phone): tick a trait deep in the picker, save, see it on top as chosen; search filters;
  preset ticks six and unticking one unticks the preset chip; strictness segmented saves.
- a11y: the picker and the strictness rows in `a11y.spec.ts`.

## Risks
- Parallel stages ship interim shapes (#192 separate switch set, #194 preset chip above
  "More"); 10d must fold them in, which touches the same component. Mitigation: 10d depends
  on them and comes last.
- Search with JS only: without JS every group shows; the disclosure keeps the page short.

## Acceptance criteria
- ADR 0029 accepted, plan and mock-ups in the repo, more-intolerances.md links them.
- Every later stage can name where its trait or option lives without a new section.

## Out of scope
Code, texts in `Locales/`, the changelog (docs only, no user-visible change), building the
picker (10d), the FODMAP phase flow (8b).
