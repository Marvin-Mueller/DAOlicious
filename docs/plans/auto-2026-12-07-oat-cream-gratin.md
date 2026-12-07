# Vegan gratins not red

Status: done · Date: 2026-12-07 · Origin: automatic (developer agent, backlog `oat-cream-gratin`, idea from #69)

## Problem and benefit

The plant alternatives for cream (`Hafer-Kochcreme`, `Soja-Kochcreme`) were only listed
for the cooking context `Sauce`. Cream in a gratin is detected as `Baking`, so a vegan
person (or a party with one) saw the gratin as red ("no substitute"), although plant
cooking creams bake fine. On top, the Swiss word `Rahm` had no plant alternative at all,
in any context.

## Alternatives considered

- Set the alternatives to context `Any`: whipped cream (`RawTopping`) would then suggest a
  cooking cream that does not whip. Rejected.
- Several contexts per alternative in the data model: a contract change for two lines.
  Rejected; one extra line per context is clear and the lookup already de-duplicates by
  display name.

## Design

Knowledge base only (`src/DAOlicious.Knowledge/data/traits.json`):
- `sahne`: oat and soy cooking cream also for `Baking`, with their own oven notes.
- `rahm`: the same alternatives as `sahne` (it had none).

No code change. Existing recipes are re-rated at startup after the deploy (ADR 0019).

## Architecture

Ingest-time data only; the runtime keeps comparing stored flags.

## Tests

- `CreamSubstitutionTests`: cream and `Rahm` get oat cooking cream in the oven and in
  sauces, soy cooking cream is offered in the oven (for people who avoid gluten),
  whipped cream gets no cooking cream.
- Golden set (`verdicts-golden.json`): the potato gratin turns from red to yellow for
  `vegan` and `default+vegan` (Sahne → Hafer-Kochcreme); all other audiences unchanged.

## Risks

Compounds whose head is `rahm` (`Sauerrahm`, `Kaffeerahm`, `Schlagrahm`) now also get the
cooking creams in sauces and the oven, like `saure Sahne` already did via `sahne`.
Acceptable for sauces and the oven; raw use gets none.

## Out of scope

A plant alternative for whipped cream (`RawTopping`).
