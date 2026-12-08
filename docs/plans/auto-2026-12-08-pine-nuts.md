# Pine nuts on their own

Status: built · Date: 2026-12-08 · Origin: automatic (backlog "Ready", idea from #200)

## Problem and benefit

Pine nuts are a frequent allergy of their own, but they are seeds of pine trees and not one
of the tree nuts of the EU list (Regulation (EU) No 1169/2011, Annex II). Until now the
knowledge base gave them no trait at all ("50 g Pinienkerne => -"), so nobody could avoid
them: ticking "nuts" did not catch them, and rightly so. A person with a pine-nut allergy now
picks pine nuts, and pesto, pine-nut oil, pinoli and stone-pine nuts turn Red or "check the
label" for them; everyone else is unaffected.

## Alternatives considered

- **Pine nuts as a ninth single nut under "nuts"**: wrong botanically and by the EU list;
  people who avoid nuts would suddenly lose pine-nut recipes they tolerate. Rejected.
- **Own "not tolerated" ingredient** (#70): compares names only, does not know pesto,
  pinoli or "Zirbelnüsse", no "depends on the product". Rejected.

## Fit

- **Flow and navigation:** no new page or control. One more chip in the existing picker
  (ADR 0029), group "Other", where the other non-EU traits live; the search field finds it.
  The person page and the guest sheet share `TraitFields`, so both get it.
- **Concepts:** a plain trait of ADR 0007, no family: `TraitFamilies.Expand` does not
  change, "nuts" and pine nuts never cover each other. The caution under the chip reuses the
  existing per-trait hint slot (`TraitText.Hint`, so far only nickel), now a small table.
- **Design system:** existing chip and `hint`; nothing new.
- **Code architecture:** Domain gets the trait name, Knowledge the entries (ingest), Web
  the label and hint; the kitchen card gets the template line in its six languages and
  counts pine nuts for the sauce and "prepare separately" questions. No new store or
  contract; trait names are persisted by name and the automatic re-rating (ADR 0019) picks
  up the changed traits.json.

## Design

- `FoodTraits.PineNuts` on bit 50 (no open PR adds a trait bit; 27–31 and 40–49 are taken).
- `traits.json`: `pinienkern` (part: Pinienkerne, Pinienkernöl), `pinoli`, `pignoli`,
  Zedern-/Zirbelnüsse, Zirbennüsse, Piniennüsse (also hyphenated "Pinien-Nüsse"), Pignolen,
  Pignolien (all longer than `nuss`/`nuesse`, so they are not tree nuts); pesto may
  contain pine nuts. Substitute sunflower seeds (any context, noticeable), fixes only pine
  nuts.
- Picker: chip "Pinienkerne" first in "Other", hint "Pine nuts are seeds, not tree nuts:
  'Tree nuts' does not cover them." The common "Nüsse" chip gets the counterpart hint
  ("Pine nuts are not included: tick them under 'All', 'Other'"), because a person with a
  pine-nut allergy most likely ticks that chip and never opens the panel. Texts in de, en, es, gsw-zh, gsw-be; card line in de,
  en, es, fr, it, pt.

## Tests

- Domain `PineNutsTests`: not a nut kind, not covered by "nuts", Red for the person,
  Green for "no nuts", pesto uncertain, kitchen card line and questions.
- Knowledge: golden lines (Pinienkerne, Pinoli, Zirbelnüsse, Zedernüsse, Pinienkernöl,
  pesto) and the sunflower-seed substitute.
- Web: `FlagTextTests` (named next to nuts), `TraitTextTests` (not a nut member, hint).
- E2E `single-nuts.spec.ts`: tap the pine-nut chip on the phone, nuts stay unticked.

## Risks

- Old rows show pine nuts without a flag until the re-rating on the next start.
- Nickel: pine nuts carry no nickel trait; the low-nickel sources do not agree on them. This
  is on purpose and includes "Zedernnüsse"/"Zirbelnüsse", which used to fall through to the
  generic `nuss` entry and carried nickel; after the re-rating a nickel-only profile sees them
  Green.
- The substitute sunflower seeds carries no own traits: only Sharma 2013 names sunflower seeds
  among foods with "considerable" nickel, and `traits.json` flags nickel only where every [NI]
  source agrees. A person avoiding pine nuts and nickel is offered them as a fix.
- "nussfrei" now also drops the nickel the generic `nuss` match brings ("nussfreies Pesto");
  nickel from other words in the line (chocolate, whole grain) stays.

## Acceptance criteria

- A person who avoids only pine nuts sees recipes with pine nuts Yellow (sunflower seeds)
  or Red when load-bearing, pesto as "check the label", almonds Green.
- "Nuts" alone never hides a pine-nut recipe.

## Out of scope

- Other seeds as own traits (sunflower, pumpkin, poppy).
- Pine-nut hints in the menu rating's hidden-ingredient table (#241 is still open).
