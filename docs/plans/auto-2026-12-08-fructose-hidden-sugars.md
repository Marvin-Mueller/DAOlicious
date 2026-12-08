# Plan: hidden fructose in processed ingredients

Status: in review · Date: 2026-12-08 · Origin: automatic (Marvin's wish 7a, shared scope in
[more-intolerances.md](more-intolerances.md))

## Problem and benefit

Fructose and sorbitol are live as traits since #28, but only for fruit, honey, agave and
the pure sugars. Processed ingredients hide them: a recipe with "Glukose-Fruktose-Sirup" was
flagged as certainly containing fructose (the word part "fruktose" matched), although by EU
labelling that syrup has at most half fructose; generic fruit juice, "Fruchtsüsse",
isoglucose and Swiss "Süssmost" were not flagged at all. People with fructose malabsorption
get a more honest traffic light and a substitute for the syrups.

## Alternatives considered

- **Amount-based decision** (small amounts are fine): that is wish 7b (`trait-dose`), an
  engine change. This stage stays knowledge base only.
- **Flag ketchup, soft drinks and sweets as "depends on the product"**: rejected for now.
  In Switzerland and Germany they are mostly sweetened with sugar; a label hint on every
  ketchup would make many savoury dishes yellow for little gain. The syrup itself is caught
  when a recipe names it.
- **Grape juice as fructose**: not flagged; grapes are not in the "excess fructose" group
  of the published sources [FM].

## Design (knowledge base only)

`src/DAOlicious.Knowledge/data/traits.json`, section "Fructose and sorbitol":

| Word part | Result | Why |
|---|---|---|
| `fruktose glukose`, `fructose glucose`, `fruktoseglukose` | contains Fructose | more than 50 % fructose by EU naming [EUZ] |
| `glukose fruktose`, `glucose fructose`, `glukosefruktose` | depends on the product | up to 50 % fructose [EUZ]; longer than `fruktose`, so it wins |
| `isoglukose`, `isoglucose` | depends on the product | umbrella term for both syrups |
| `dicksaft`, `fruchtsaft`, `obstsaft`, `fruchtsuesse` | depends on the product (fructose, sorbitol) | usually apple or pear, but depends on the fruit |
| `suessmost` | contains Fructose, Sorbitol | Swiss for unfermented apple or pear juice |

Apple and pear juice, concentrates, "Apfeldicksaft", "Birnendicksaft" and "Birnel" were
already caught by `apfel` and `birne` and are now pinned in the golden set. Glucose syrup,
invert sugar syrup, dextrose, "Rübenkraut", orange juice and elderflower syrup stay
unflagged (counterexamples in the golden set). Substitute for the fructose syrups: glucose
syrup (same amount, `fixes: Fructose`). Source `EUZ` added to `docs/knowledge-base/sources.md`.

## Architecture

Fits ADR 0007 unchanged: the load is decided at ingest from `traits.json` and persisted in
the flags; the runtime only compares trait names. No new trait, no new bit, no contract
change, no `flags_version` bump; the automatic re-rating (ADR 0019) picks the change up
because the knowledge base is part of the rules stamp.

## Tests

- Golden set: 19 real lines (syrups both ways round, isoglucose, HFCS, concentrates,
  "Süssmost", "Birnel", fruit juice, and counterexamples), canonical names regenerated
  through the Python parser.
- Knowledge: both syrups get glucose syrup as a substitute that brings back no trait.

## Risks

- "Depends on the product" on generic fruit juice can turn a few dishes yellow for people
  who avoid fructose; that is the conservative choice of the knowledge base rules.
- Bare "Most" stays unflagged: in Switzerland it is apple juice, in Germany and Austria
  cider; too ambiguous.

## Acceptance criteria

- "Glukose-Fruktose-Sirup" no longer counts as certain fructose, "Fruktose-Glukose-Sirup" does.
- Fruit juice, "Fruchtsüsse", isoglucose say "check the label"; "Süssmost" counts like apple.
- Golden set and all suites green.

## Out of scope

Amounts per serving (7b), FODMAP groups including mannitol (8a), ketchup and soft drinks.
