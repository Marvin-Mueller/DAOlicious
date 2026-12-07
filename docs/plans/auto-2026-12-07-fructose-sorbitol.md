# Plan: fructose and sorbitol per person

Status: in review (PR #28) · Date: 2026-12-07 · Origin: automatic (Marvin's wishes, #4 in
`docs/automation/ideas.md`; stage 3 in `docs/plans/diets-allergens.md`)

## Problem and benefit

Fructose malabsorption and sorbitol intolerance often come together with histamine
intolerance, and both are common. Today a person with them gets "fits" for an apple cake or
a honey dressing. Picking "fructose" or "sorbitol" per person makes the traffic light and the
"why?" view cover them, with a substitute where one exists (honey, agave syrup → maple syrup).

## Alternatives considered

- **A load axis of its own like lactose (None/Low/High) with two switches next to
  histamine and lactose** (the wording of the wish): rejected for this stage. It would touch
  every layer twice (domain record, `IngredientLoad`, `SubstitutionFixes`, flag and
  substitute DTOs, read models, a new curated table and lookup, profile switches, guest
  sheet) for no difference at runtime: as with lactose, only "High" would count by default,
  and the clinical sources do not give reliable Low/High per food anyway (portion size
  decides). Two food traits reuse everything ADR 0007 built: word-part matching with
  counterexamples, "contains" vs. "depends on the product" (dried fruit mixes), substitutes
  with `fixes` and remaining load (apple sauce as an egg substitute now brings fructose
  along), persistence by name, the chips per person, "why?" texts and the golden set.
  If a "Low" level (small amounts tolerated) is wanted later, it can become a switch like
  "avoid residual lactose" with a third trait, without a schema change.
- **One combined trait "fructose/sorbitol"**: rejected. They are different intolerances
  (stone fruit is sorbitol, mango is fructose); one trait would over-flag both groups.
- **Flag every fruit with some fructose**: rejected. Monash classes balanced fruit (banana,
  berries, citrus) as fine; flagging it would make most desserts yellow and the light
  useless. Only clearly high sources are flagged.

## Design

- Domain: `FoodTraits.Fructose`, `FoodTraits.Sorbitol` (persisted by name, so old flags and
  profiles keep working). No change to `VerdictRule`: an avoided trait is problematic,
  role and substitute decide Yellow vs Red as for every trait.
- Knowledge base (`traits.json`, ingest only), source [FM] in `docs/knowledge-base/sources.md`:
  - Fructose: apple, pear, mango, watermelon, cherries, figs, dates, raisins/sultanas/
    currants, asparagus, honey, agave, fructose/"Fruchtzucker".
  - Sorbitol: apple, pear, cherries, plums/damsons, apricots (incl. dried), peaches,
    nectarines, blackberries, avocado, sorbitol (E 420).
  - Dried fruit mixes and trail mix: "contains" (no label shows a sugar-free dried fruit
    mix); muesli "depends on the product" for fructose.
  - Counterexamples without traits: Apfelessig, Apfelsine, Granatapfel, Erdapfel, Mangold,
    Kirschtomate, Datteltomate, Pflaumentomate, Kirschpaprika, fruit oils, Apfelminze,
    Apfelbalsamessig; fruit spirits (Kirschwasser, bare "Kirsch", Zwetschgenwasser, Birnenbrand ...)
    are alcohol only, distillates carry no sugar.
  - Qualifiers "fructosefrei", "fruktosefrei", "fruchtzuckerfrei" and "sorbitfrei" remove the trait.
  - Substitutes: honey and agave → maple syrup, fructose → dextrose. Fruit gets none: it
    carries the dish, so a Defining apple stays Red (honest).
- Web: both chips in the first row of "Allergies and more" (`TraitText.Common`), texts
  `Trait.Fructose`/`Trait.Sorbitol` in all five locales; `FlagText.Trait` names them in "why?".
- Existing recipes pick the new traits up through the automatic re-rating (ADR 0019): the
  knowledge base is an embedded resource, so the rules stamp changes with this deploy.

## Architecture

Fits ADR 0007 unchanged: intrinsic load is decided at ingest from `traits.json`, persisted
in `flags_json`; the runtime only compares the stored trait names with the profile
(`VerdictRule`), no lookup, no network. No new dependency, no new file next to the DB, no
`flags_version` bump (trait names are additive; ADR 0019 re-rates old rows).

## Tests

- Golden set: 19 new real lines (apple, juice, vinegar, chard, cherries vs. Kirschwasser,
  dates vs. Datteltomaten, raisins with sulphites, asparagus, plums, avocado, banana …),
  canonical names regenerated through the Python parser.
- Knowledge: honey → maple syrup clears honey and fructose; apple sauce as a substitute
  carries fructose and sorbitol.
- Domain: apple as Defining is Red only for who avoids fructose or sorbitol; honey with maple
  syrup is Yellow and "why?" names fructose.
- Web: profile page offers both chips, saving stores `Fructose`.

## Risks

- Over-flagging in recipes where fruit is a small garnish: shows as Yellow (omit), not Red.
- Under-flagging of processed foods with glucose-fructose syrup (ketchup, soft drinks):
  not covered in this stage (see "Ideas for later").
- No medical promise: as with all traits, "fits" means "according to the list".

## Acceptance criteria

- A person with "fructose" sees an apple cake as "doesn't fit" and a honey dressing as
  "with adjustment" (maple syrup); a person without it sees no change.
- Chips visible and saved on the phone, light and dark.
- `scripts/check.sh` green.

## Out of scope

- Low/High levels and portion sizes; glucose-fructose syrup in processed foods; fructans
  (wheat, onion: FODMAP, a different intolerance).
