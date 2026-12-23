# 0029. Intolerance settings that scale: one picker, options inside the trait

- Status: accepted
- Date: 2026-12-08

## Context
Wishes 7a to 10d ([more-intolerances.md](../knowledge-base/more-intolerances.md)) take a person's
avoidable traits from 21 (EU allergens, pork, alcohol, fructose, sorbitol) to about 40:
FODMAP groups, salicylates, nickel, eight single tree nuts, nightshades, legumes. Some traits
also get options: "small amounts are fine" (7b, ADR 0028 in #192) and a
personal result from a FODMAP reintroduction (8b). Built one by one, each stage would add its
own switch list, section or kind of phase, and the person page (today: intolerances, own
experience, "Allergies and more" with six common chips and "More", diet, dislikes) would turn
into a long form that nobody scans. The maintainer's rule (principles item 3): the app adapts, features
are not bolted on.

## Decision
1. **One set of chosen traits.** `IntoleranceSettings.Avoid` stays the only place where a
   person's traits live: one bit per trait, persisted by name (bit positions may move, names
   never). No second list per topic (no "FODMAP settings", no "nut settings").
2. **Options belong to the trait, as a strictness.** A chosen trait that has options gets a
   strictness: `Avoid` (default) or `SmallAmountsFine`. It is stored as the mask
   `SmallAmountsFine` of ADR 0028 and only counts for traits in `Avoid`. Only traits with a
   published threshold (`TraitDoseRule.Dosable`) offer it. A FODMAP reintroduction result
   (8b) writes into the same state, it is not a third store: "tolerated" removes the trait
   from `Avoid`, "small amounts" sets `SmallAmountsFine`, "not tolerated" keeps `Avoid`. The
   date and the history of the test stay in the diary phase (ADR 0025).
   "Avoid traces too" for scanned products is the second such option (mask `TracesToo`,
   ADR 0032 item 6), offered for the allergens a label can name under "may contain". The
   allergy card names it too (ADR 0033).
3. **Presets, not concepts.** "Low FODMAP" is a shortcut chip that ticks the five FODMAP traits
   and turns lactose on, like a diet expands to traits (ADR 0007). It is never stored; its chip
   shows as ticked while all six are chosen. Each group stays selectable alone.
4. **Families.** A parent trait covers its children (`TreeNuts` covers the eight single nuts,
   as `Meat` covers `Pork`). The relation is domain knowledge (`FoodTraits` plus a small pure
   `TraitFamily` in the domain), because it changes what is flagged; the runtime compares bits
   as today.
5. **One catalogue for the UI.** `TraitText` grows into the single catalogue of the picker:
   groups ("Allergens (EU)", "Sugars and FODMAP", "Plant families", "Other"), order within a
   group, the common six, families and presets. Pages and the guest sheet read it; no page
   keeps its own trait list.
6. **One picker on the person page, no new page.** The section "Allergies and more"
   (`TraitFields`) becomes the picker, shared by the person page and the guest sheet:
   - chosen traits first, as ticked chips, wherever they live in the catalogue;
   - then the common six;
   - then a disclosure "Search all N" with a search field (filters while typing with JS,
     without JS all groups simply show), group headings, families as indented sub-chips and
     the preset chip at the top of its group;
   - under it "How strict?": one row per chosen trait that has options, a segmented control
     "Avoid | Small amounts ok" with a one-line example, and the reintroduction result once 8b
     exists. These rows replace a separate switch section (the `SmallAmountFields` set of
     #192 moves here in 10d). The guest sheet shows the picker without strictness rows:
     a guest is rated strictly.
   - Histamine and lactose stay their own section above: they are axes with their own loads,
     not traits, and they are the app's core.
   - "Own experience" (tolerated / not tolerated ingredients) moves below the picker, since it
     refines everything above it. Diet and dislikes stay where they are.
7. **FODMAP phases reuse the diary phases.** A diary phase (ADR 0025) gets a kind: general
   elimination or FODMAP. The FODMAP kind walks elimination, then one group at a time with the
   diary's test-food marker, and ends by writing the result per group (decision 2). No second
   phase model, no own page: it starts from the diary like every phase.
8. **"Why?" stays one row per ingredient.** Reasons name only traits the current party avoids
   (as today); families name the most specific chosen trait ("hazelnut", not "nuts and
   hazelnut"); one row names at most two traits and then "and N more", the full list in the
   row's detail. A line lifted by "small amounts are fine" stays visible as a reason (ADR 0028).

## Consequences
- New traits cost an enum bit, knowledge-base entries, texts and one catalogue entry; no new
  section, switch list or page. `FoodTraits` is a `long`: about 40 traits fit with room to spare;
  should it ever run out, only the in-memory type changes, storage is by name.
- Parallel stages (#192, #194, #198 to #202) can ship their traits into "More" and their
  option or preset as built; 10d (`traits-picker-groups`) then moves them into the picker
  shape above. Any later stage builds directly into it.
- The person page gets shorter for most people (chosen traits plus six chips), longer only
  for someone with many options, and only by one row per optioned trait.
- A search field and nested sub-chips are new patterns: 10d adds them to the design system
  (`docs/design/README.md`, `/design`).

## Rejected alternatives
- **One section per topic** (FODMAP, nuts, plant families): the person page would triple and
  the same trait could appear twice.
- **A separate page or full-screen sheet for allergies**: hides the most important setting one
  level deeper and would need a sheet inside the guest sheet. The inline disclosure keeps one
  form and works without JS.
- **Low FODMAP as a diet next to vegan**: diets are exclusive, FODMAP groups combine with any
  diet; a stored preset would also drift from the six traits once one is unticked.
- **A third store for reintroduction results**: two sources of truth for the same answer
  ("does this person avoid fructans?").
