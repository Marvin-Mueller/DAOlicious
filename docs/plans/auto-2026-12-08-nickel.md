# Nickel as a trait (automatic plan)

- Status: built (PR on `auto/nickel`)
- Date: 2026-12-08
- Origin: automatic, Marvin's wish 9b (`docs/automation/ideas.md`); shared scope, sources and
  limits in [more-intolerances.md](more-intolerances.md)

## Problem and benefit

People with a systemic nickel allergy (diagnosed by a doctor) follow a low-nickel diet. Today
they can only block single ingredients by hand. A `Nickel` trait lets a person tick it once and
see which recipes fit, with the usual "Why?" breakdown.

## Alternatives considered

- **Derive nickel from other traits** (everything with soy, nuts, peanut is nickel): an engine
  rule outside `traits.json`, and wrong for refined oils and lecithin. Rejected: the data stays
  explicit per word part, as for every other trait (ADR 0007).
- **Nickel amounts per food**: values vary with soil, variety and cookware, sources disagree on
  numbers; amounts belong to wish 7b (`trait-dose`) anyway. Out of scope.

## Fit

1. **Flow and navigation:** the person page's existing "More" chip picker (allergies and
   other traits); no new page, section or setting. The fit stage (#203, ADR 0029) plans a
   grouped picker for when the chips grow; this chip moves there with the others.
2. **Concepts:** an ordinary trait like "Alcohol" or "Honey": same `FoodTraits` flag, same
   "Why?" breakdown, same per-person avoid list. No new store, no special rule.
3. **Design system:** the existing chip and `hint` components; no new CSS.
4. **Code architecture:** data in `traits.json` (Knowledge), a trait name in the Domain, the
   runtime unchanged (ADR 0007, ADR 0001). The one matcher change (asides) is a general rule,
   not a nickel special case.

## Design

- Domain: `FoodTraits.Nickel = 1L << 31` (27–29 go to the FODMAP groups of #194, 30 stays
  free for salicylates of #198, so the parallel PRs do not collide; names are persisted, bits
  may move).
- Knowledge base (`traits.json`, source [NI] in `docs/knowledge-base/sources.md`): only foods
  every low-nickel source lists as high: cocoa and chocolate, soy and soy products, legumes
  (beans, lentils, peas, chickpeas, peanuts, lupin, falafel, hummus), tree nuts, oats,
  buckwheat, whole grain, and the products made of them (muesli, granola, soba, hoisin,
  teriyaki, milk chocolate; pralines "depends on the product"). Canned food ("Dose",
  "Dosen…", "Konserve") counts as containing nickel: the sources advise avoiding it, and a
  label never states nickel from the can, so "check the label" would be no action. Plant drinks made from soy, oats or nuts carry nickel too, for consistency with
  their source.
- Counterexamples without nickel: refined oils (walnut, hazelnut, almond, peanut, soy, soybean,
  nut, pistachio, macadamia oil keep only their allergen), soy lecithin, cocoa butter, white
  chocolate and couverture, coconut, nutmeg, summer savory ("Bohnenkraut"), vanilla, tonka,
  coffee and espresso beans; the word "sojafrei" brings no soy part.
- Matcher: an excluded aside ("ohne Nüsse") now settles only what the rest of the line leaves
  open ("may"); a trait the rest carries itself stays, because nickel is shared by many foods
  ("Vollkornbrot ohne Nüsse" keeps the nickel of the whole grain).
- UI: one more chip under "More" (`TraitText.More`), name in all five locales, and one hint
  line under the "More" chips saying the nickel choice is for a diagnosed nickel allergy and
  the content varies with soil and cookware (the "once on the profile page" note of the plan).

## Architecture

Pure data and a trait name: ingest matches the new trait (TraitMatcher, `traits.json`), the
runtime compares stored names with the profile as for every trait. No contract change: trait
names are additive and the automatic re-rating (ADR 0019) adds the flag to stored recipes. A
person who does not tick nickel sees no change.

## Tests

- Golden set: 17 new lines (counterexamples included) and existing lines updated where nickel
  is now found (cocoa, soy, nuts, oats, canned tuna).
- Domain: a tofu dish is Red only for a person avoiding nickel.
- Web: the person page offers the nickel chip; E2E `nickel-chip.spec.ts` opens "More", taps it.

## Risks

- Over-flagging (oats, chocolate, soy sauce appear in many recipes): accepted, the trait only
  matters for who ticks it, and it is the conservative side.
- Under-flagging: foods some lists add (tea, shellfish, licorice, millet, seeds) are left out
  on purpose, as the sources disagree.

## Acceptance criteria

- Ticking "Nickel" turns tofu, lentil, chocolate and oat recipes non-green for that person.
- Nothing changes for people without the trait.
- All suites green.

## Out of scope

Amounts per serving, cookware hints per recipe, a separate "low nickel" diet preset.
