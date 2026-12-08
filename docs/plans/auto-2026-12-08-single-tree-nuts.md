# Single tree nuts

Status: built · Date: 2026-12-08 · Origin: automatic (Marvin's wish 10a,
[more-intolerances.md](more-intolerances.md))

## Problem and benefit

Many people with a nut allergy react to one or two nuts only (often hazelnut or cashew).
Until now "nuts" was one trait: ticking it hides almond cakes for someone who only must
avoid walnuts. With single nuts a person picks exactly what they react to, and the
traffic light stays green for the rest.

## Alternatives considered

- **Own "not tolerated" ingredients** (#70): already possible, but it compares names only,
  knows no compound words ("Haselnusskrokant") and no "depends on the product" for nut mixes.
- **Nuts as a free-text list per person**: no knowledge base behind it, no golden set; rejected.
- **Expanding generic nuts at runtime**: would work for old rows too, but puts knowledge
  into the runtime path (ADR 0001). The automatic re-rating (ADR 0019) re-rates old rows
  anyway, since traits.json and the scorer assemblies are part of the rules stamp.

## Design

- **Domain** (`Traits.cs`): eight sub-traits `Almond`, `Hazelnut`, `Walnut`, `Cashew`,
  `Pecan`, `BrazilNut`, `Pistachio`, `Macadamia` on bits 40–47 (clear of the bits from 27 up
  that the other wishes of the same day take). `TreeNutKinds.All` and the pure
  `TreeNutKinds.Normalize`: a named nut always carries `TreeNuts` too ("no nuts" still
  catches it); nuts that name no kind ("Nüsse", "Nussmischung", "Krokant", "Pesto" may)
  make every single nut "depends on the product".
- **Knowledge base** (`traits.json`): the single-nut entries name their nut; new keys for
  compounds that would otherwise split into "pekan" + "nüsse" (Pekannüsse, Macadamianüsse,
  Cashewnüsse), plural forms (Paranüsse, Baumnüsse = Swiss walnuts), Gianduja; counterexamples
  Kokosnüsse, Muskatnüsse. Normalisation runs when the file is loaded and once more after
  qualifiers and "ohne …" in `TraitMatcher`: "nussfrei" removes every nut, "ohne Mandeln"
  only almonds. A nut word right after a named nut ("Cashew-Nüsse", "Macadamia Nüsse",
  "Haselnuss-Krokant") is that nut and adds no other kinds. A substitute that fixes "nuts"
  fixes every single nut.
- **Runtime**: only the existing mask expansion grows (`TraitFamilies.Expand`: avoiding
  nuts avoids every single nut). `VerdictRule` compares stored trait bits with the
  person's avoid mask; a person who avoids `Hazelnut` only is hit by hazelnut flags and by
  "may contain" on generic nuts.
- **UI**: under "More" (person page and guest sheet share `TraitFields`) a hint "Only some
  nuts? Pick just those:" and eight chips. "Why?" says "contains almonds", not "tree nuts and
  almonds"; when nuts as such are certain or uncertain, single nuts that may be in it are
  not listed again. Texts in de, en, es, gsw-zh, gsw-be; de-CH says "Baumnüsse".

## Fit

- **Flow and navigation:** no new page, tab or button. The nuts live inside the existing
  "More" of "Allergies and more" on the person page and in the guest sheet (both use
  `TraitFields`), right where a person already picks "nuts".
- **Concepts:** reuses the trait model of ADR 0007 as sub-traits, the same way pork sits under
  meat; "check the label" for generic nuts is the existing "depends on the product".
- **Design system:** the existing chip component and `hint` style; one spacing rule in
  `wwwroot/css/single-nuts.css`, tokens only. The grouped picker (10d) later brings the
  nuts next to the "Nüsse" chip.
- **Code architecture:** the hierarchy rule is pure Domain (`TreeNutKinds`), applied at
  ingest by the Knowledge matcher; the data contract is unchanged. "Avoiding nuts also
  avoids every single nut" sits in the one place for such rules, `TraitFamilies.Expand`
  (from legumes, #202), next to "legumes cover soy, peanut, lupin"; `TreeNutKinds` keeps only
  the ingest side (a named nut carries "nuts", generic nuts may be any nut).

## Architecture

Domain gets the trait names and the pure normalisation; Knowledge (ingest) applies it;
Web only names and offers the traits. No new project, store or contract: trait names are
persisted by name and are additive (ADR 0007), the re-rating picks them up (ADR 0019).

## Tests

- Domain: `TreeNutKindsTests` (normalisation, verdict for "no hazelnut" vs. "no nuts").
- Knowledge: `TreeNutMatcherTests` (every single-nut entry carries nuts, mixed line,
  "ohne Nüsse", counterexamples) and 27 golden lines (15 new; `AllNutKinds` shorthand), incl. hyphenated names,
  "nussfrei" and "ohne Mandeln".
- Web: `FlagTextTests` for the wording; E2E `single-nuts.spec.ts` taps a nut chip.

## Risks

- Old rows show only "nuts" until the re-rating on the next start; a person who picked
  only one nut may see an old green for a few minutes after the deploy.
- Bit collisions with parallel trait PRs: avoided by using bits 40–47.

## Acceptance criteria

- A person avoiding only hazelnut: almond cake green, hazelnut cake red (when defining),
  "Nüsse" in a recipe "check the label".
- A person avoiding "nuts" sees exactly what they saw before.

## Out of scope

Grouped picker with search (10d), pine nuts (not a tree nut under EU law), nut oils'
refined/cold-pressed difference.
