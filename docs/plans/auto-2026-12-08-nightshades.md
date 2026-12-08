# Plan: nightshades as a trait

Status: in review · Date: 2026-12-08 · Origin: automatic (Marvin's wish 10b, shared scope in
[more-intolerances.md](more-intolerances.md))

## Problem and benefit

Some people avoid nightshades (Solanaceae) because of a diagnosed intolerance or an
elimination diet. Until now they could only block tomato, potato and peppers one by one as
"not tolerated", and spice mixes or chorizo slipped through. One trait "nightshades" under
"More" covers the whole family with the usual traffic-light logic: a tomato that carries the
dish is Red, a curry powder is "check the label".

## Alternatives considered

- **Own blocked ingredients per person** (#70): already possible, but every person would
  have to know and list the whole family including paprika powder, cayenne, goji, physalis.
- **Substitutes** (e.g. pumpkin purée for tomato sauce): rejected for this stage. Nightshades
  usually carry the dish and a swap changes it a lot; Red stays honest. Can come later as a
  knowledge-base entry per substitute.
- **Next free bit after the highest on master** (more-intolerances.md): four trait stages
  run in parallel (FODMAP 27–29, salicylates, nickel, single nuts). The trait takes bit 49
  instead, so parallel PRs do not fight over the same bit; names are persisted, bits are not.

## Design (knowledge base, one trait, texts)

- `FoodTraits.Nightshades = 1L << 49` (Domain, plant families).
- `traits.json`, new section "Nightshades [SOL]":
  - contains: tomato (incl. passata, pelati, pomodoro, ketchup, tomatillo), potato (Kartoffel,
    Erdapfel, Härdöpfel, Rösti, Pommes, potato flour and purée), bell pepper and chili
    (Paprika, Peperoni, Peperoncino, Pfefferoni, Pfefferschote, Chili/Chilli, Cayenne,
    Jalapeño, Habanero, Chipotle, Espelette, Pimentón, Pimiento), chili pastes (Sambal,
    Harissa, Ajvar, Sriracha, Tabasco, Gochujang, Gochugaru), aubergine (Melanzani,
    Eierfrucht), goji, physalis, chorizo.
  - depends on the product: curry, curry paste, spice mixes, grill and cajun spice, ras el
    hanout, salsa, sugo, kimchi, gnocchi, croquettes, Schupfnudeln.
  - counterexamples: sweet potato (neutralizing entry), black pepper, allspice ("Piment"),
    nutmeg.
  - Existing variety entries that swallow fruit words (Kirschtomate, Datteltomate,
    Pflaumentomate, Fleischtomate, Ochsenherz, Kirschpaprika, Erdapfel, Kartoffelmehl,
    Kartoffelpüree) now carry the trait themselves (longest match wins).
- `TraitText.More` gets the chip, `Trait.Nightshades` in all five locales.
- Source `SOL` in `docs/knowledge-base/sources.md`.

## Architecture

Fits ADR 0007 unchanged: load decided at ingest, persisted by name in the flags, the runtime
only compares names with the profile. No contract change, no `flags_version` bump; the
automatic re-rating (ADR 0019) picks the knowledge-base change up through the rules stamp.
A person who does not pick the trait sees no change.

## Tests

- Golden set: 22 existing lines now expect the trait, 29 new lines (contains, depends on
  the product, counterexamples); canonical names regenerated through the Python parser.
- Domain: tomato carrying the dish is Red only for who avoids nightshades, curry is Yellow.
- Web: the person page offers the chip; every trait has a word in every language
  (existing test).

## Risks

- "Peperoni" means pepper in CH/DE, salami in US English; German recipe text only, fine.
- Gnocchi and croquettes turn Yellow for people avoiding nightshades even when made from
  flour only; conservative by design.

## Acceptance criteria

- A person with "nightshades" sees shakshuka Red, a dish with curry powder Yellow.
- Sweet potato and black pepper stay unflagged.
- All suites green.

## Out of scope

Substitutes for nightshades, grouping the picker (10d), legumes (10c).
