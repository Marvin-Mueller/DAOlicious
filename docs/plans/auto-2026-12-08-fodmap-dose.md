# FODMAP per serving (wish 8c)

Status: built · Date: 2026-12-08 · Origin: automatic (developer agent, Marvin's wish 8c)

Builds on `trait-dose` (#192, "small amounts are fine", ADR 0028) and `fodmap-groups`
(#194, fructans, GOS and mannitol as traits).

## Problem and benefit
Low FODMAP is about amounts: the published cut-offs are per serving, and many dishes use a
tablespoon of flour to thicken a sauce or half a garlic clove for four. Since #194 every such
line flags fructans, so a person on low FODMAP sees nearly every savoury recipe red or
yellow. With this change a person can tick "a little fructans per serving is fine", like
fructose and sorbitol since #192.

## Alternatives considered
- **Per-food "low FODMAP serving" values** (Monash app): licensed, excluded by the wish and
  by ADR 0028.
- **Thresholds for all three new groups at once**: GOS and mannitol have published group
  cut-offs too, but no citable per-food content was found for the foods that matter in
  recipes (legumes depend on canned vs. dried; mushrooms, cauliflower, celery need a
  composition table). A switch without any food data would do nothing, so they wait.
- **Treat "low FODMAP" as implying small amounts are fine**: hides a choice the person
  should make, and the reintroduction phase (#210) tests groups one by one.

## Fit
- Lives where the existing switches live: the "Small amounts" block under the allergy chips
  on the person page, one more switch that shows only while the fructans chip is ticked
  (also when "low FODMAP" ticks it). No new page, store, setting or concept.
- Reuses the whole ADR 0028 engine: amount class per flag at ingest, sum per dish,
  `SmallAmountsFine` per person, the "why?" line for lifted ingredients. Only data and the
  list of dosable traits grow.
- Nothing restructured; the automatic re-rating (ADR 0019) picks up the new data because the
  knowledge base is part of the rules stamp. No `flags_version` change: the `doses` key
  just gains `Fructans` entries.

## Design
- `TraitDoseRule.Dosable` and `TraitText.Dosable` gain `Fructans`; `small-amounts.css`
  shows its switch.
- `trait-doses.json`: threshold `Fructans` 0.15 g per serving: half the published cut-off
  for total oligosaccharides (0.3 g, Varney et al. 2017), because GOS may come on top; the
  same conservative split as sorbitol in #192.
- Content data (`docs/knowledge-base/sources.md`): garlic 17.4 g/100 g (top of the range
  Muir et al. 2007 report for high-fructan vegetables; clove 3 g after USDA, rounded up to
  4 g), wheat flour 1.3 g/100 g (Liljebo et al. 2020; tablespoon 10 g, teaspoon 3 g, rounded
  up). Keys: `knoblauch` (unit `zehe` only: a bare "1 Knoblauch" may be a bulb),
  `knoblauchzehe(n)` (bare count = cloves), `mehl`, `weizenmehl`, `weissmehl`. Everything
  else (onion, leek, wholemeal or spelt flour, bread) stays `unknown` and always counts.

- Side effect: the diary's threshold offers (ADR 0035, `ThresholdSuggestions`) loop over
  `TraitDoseRule.Dosable`, so the diary can now also offer "small amounts of fructans are
  fine" after enough tolerated meals; the help answer `Help.Threshold.A` names fructans.

## Architecture
Knowledge (data, ingest only), Domain (one constant), Web (switch list and CSS). Runtime
still only compares stored classes with the profile (ADR 0001, ADR 0028).

## Tests
- Knowledge: thresholds, lookups, per-serving classes for flour and garlic (small, large,
  unknown for a bare bulb or a pinch).
- Domain: dish sum of flour and garlic, the fructans switch never lifts gluten, the fructose
  switch does not lift fructans.
- Web: the switch is saved only for an avoided trait; E2E (phone) ticks "low FODMAP", taps the
  fructans switch, saves and reloads.

## Risks
- The values are conservative but single numbers; garlic and flour vary. The hint already
  asks the person to test their own limit; no medical promise.

## Acceptance criteria
- A person avoiding fructans with the switch on sees a sauce with 1 EL flour for four as not
  limited by fructans; with 250 g flour for four it still counts.
- Gluten and every other trait of the line still count.

## Out of scope
GOS and mannitol thresholds (need citable content values), onion and leek, bread.
