# Plan: small amounts are fine (trait dose)

Status: built · Date: 2026-12-08 · Origin: automatic (Marvin's wish 7b, `trait-dose`;
shared scope in [more-intolerances.md](more-intolerances.md)) · Decision: [ADR 0028](../adr/0028-dose-class-per-flag.md)

## Problem and benefit
Fructose and sorbitol are flagged for every clearly high source, whatever the amount. People
with fructose malabsorption often take small amounts: a teaspoon of honey in a dressing for
four should not turn a recipe red for them. Today they can only switch the whole trait off,
which hides real problems too.

## Alternatives considered
- Per-person "tolerated" words (#70): lift an ingredient whatever the amount; too coarse.
- A slider for a personal threshold: needs content data per food the app does not have yet,
  and invites false precision. Start with the published cut-off; a personal factor can follow.
- Runtime computation from amounts: would move knowledge base and unit conversion into the
  runtime path (ADR 0001).

## Fit
- **Flow:** the switch lives where the trait is chosen: on the person page, right under the
  allergy chips, and appears only once fructose or sorbitol is ticked (the same CSS `:has`
  pattern as the rennet switch under the diets). No new page, tab or section of its own.
- **Concepts:** it is the counterpart of "also avoid low lactose": a threshold switch on the
  person's settings, stored as one more field of `IntoleranceSettings` (traits, like
  `Avoid`), not a second list. A lifted line is shown like a line lifted by own experience
  (`why__item--ok` under "Why?"), with its own reason text.
- **Design system:** existing `toggle toggle--sub` switch, `hint`, `why` list; only a hairline
  and a small title in `small-amounts.css`, with tokens.
- **Architecture:** the amount is classed at ingest, the runtime only compares (ADR 0001,
  ADR 0028); the rule is pure domain code, the data sits in the knowledge base.

## Design
- **Domain** (`TraitDose.cs`): `DoseClass` (unknown, small, large), `DoseContent`,
  `ITraitDoseLookup`, pure `TraitDoseRule.Classify`, `ClassifyRecipe` (sums the small lines
  of one trait per serving of the dish, review round 1) and `GramsPerServing`.
  `FlaggedIngredient.Doses`, `SmallDose`; `IntoleranceSettings.SmallAmountsFine`;
  `VerdictRule.LoadFor`, `IsLiftedBySmallAmount`, per-person `ConcernsFor`.
- **Knowledge**: `data/trait-doses.json` + `TraitDoseRepository` (fail-fast parsing):
  thresholds fructose 0.15 g, sorbitol 0.2 g per serving [VA]; content for honey, apple,
  pear [FDC]. Sorbitol has no content values yet, so its lines stay unknown.
- **Ingest**: scorer gets `servings` (import, draft import, re-rating), writes `doses` into
  each flag, `flags_version` 5 (contract, both constants).
- **Data**: reads `doses` leniently (unknown class reads as unknown, unknown trait dropped);
  `RecipeDetail.SmallAmountFlags`.
- **Web**: person page section "Small amounts" with one switch per dosable trait, shown only
  while that trait's chip is ticked (CSS `:has`); stored only for an avoided trait. Recipe
  page names lifted lines under "Why?" (`RecipeSmallAmounts`), green text says so.

## Architecture
Ingest computes, runtime compares (ADR 0001). New code sits in Domain (pure rule),
Knowledge (data file), Ingest.Cli (DTO), Data (read), Web (UI); no new dependencies.

## Tests
Domain (classes, units, servings, cut-off edge, lifting, groups, other traits untouched,
older flags), Knowledge (embedded data, bad files), Ingest.Cli (JSON `doses`), Data (lenient
read), Web (form saves only for avoided traits, recipe page green with reason, red without
switch), Python (servings reach the scorer on re-rating and draft import), E2E phone
(`small-amounts.spec.ts`: chip shows the switch, saved, comes back checked).

## Risks
- Wrong content value: only citable sources, rounded up; spoon and piece weights heavy.
- All rows read as older ratings until the automatic re-rating after the deploy (ADR 0019).

## Acceptance criteria
- A person avoiding fructose with the switch on sees a recipe with 1 tsp honey for four as
  green, with the honey named under "Why?"; without the switch it stays as before.
- A line without amount or servings never turns green by the switch.
- Nothing changes for people who did not tick the switch.

## Out of scope
FODMAP thresholds (wish 8c), more content data (needs sources per food), a personal factor.
