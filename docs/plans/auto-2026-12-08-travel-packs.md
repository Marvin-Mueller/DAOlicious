# Travel packs, stage 1: label words under the kitchen card (wish 25b)

Status: built · 2026-12-08 · origin: automatic (developer agent), wish 25b
(`travel-packs`), first stage as split in
[auto-2026-12-08-travel-design.md](auto-2026-12-08-travel-design.md); decision
[ADR 0046](../adr/0046-travel-packs-from-the-card-language.md). Stacked on #276 (design).

## Problem and benefit
Abroad, a person with an intolerance or allergy stands in a shop and cannot read the label.
The kitchen card already speaks the language of the country; the words that packs print for
the same topics ("senza lattosio", "stagionato", "frumento") are missing. This stage adds
them under the card, offline like the card.

## Alternatives considered
- **Two flat groups ("look for" / "means it is in") as in the mock-up**: with six or more
  topics, a flat list of foreign words no longer says which word belongs to which avoidance,
  and every allergen word would need its own gloss. Grouping by the card's topics (heading in
  the UI language) explains allergen words without per-word glosses; only the hand-written
  histamine categories carry one.
- **Glosses per word in every UI language**: about 1,000 extra strings for words whose topic
  heading already says what they mean. Rejected for allergen words, kept for histamine.
- **A destination picker or own page**: rejected in ADR 0046.

## Fit (developer.md 4b)
1. **Flow and navigation:** on `/auswaerts`, directly under the kitchen card and its share
   actions, as a closed `details` block. The card language chips choose the words; no new
   page, tab, button or setting.
2. **Concepts:** the topics are the card's own avoid keys from `AllergyCard.Compose`, so the
   words are exactly as strict as the card for the same party (strict lactose adds butter and
   cheese, a diet alone shows nothing). No destination, trip or pack object.
3. **Design system:** the disclosure pattern, `hint` and `Notice` as elsewhere; one new
   building block, the **word tag** (`.word-tag`), added to the catalogue in
   `docs/design/README.md`. No traffic-light colours.
4. **Code architecture:** `EatingOut/label-words.json` (embedded, next to `allergy-card.json`)
   and `EatingOut/LabelWords.cs` (loader plus the pure topic selection), rendered by
   `Components/UI/CardLabelWords.razor`; the page gets one line. Runtime only reads embedded
   data (ADR 0001).

## Design
- Data: per card language `reviewed`, `may-contain` and `topics` keyed by card avoid keys
  (`avoid.histamine`, `avoid.lactose`, `avoid.lactose-strict`, the EU-14 allergen traits):
  `look-for` (free-from claims) and `watch-for` (words or `{word, gloss}`). Allergen words
  follow the language versions of Regulation (EU) 1169/2011 Annex II plus the usual dairy
  words; histamine words are hand-written categories (aged, cured, smoked, fermented,
  vinegar, wine), never from the SIGHI list (ADR 0016). All languages start as
  `reviewed: false` and say so.
- UI: summary "Auf Etiketten im Laden (Italiano)"; per topic a heading (trait name or
  Histamin/Laktose), "Darauf achten, das passt" with a check icon and "Das steckt drin" with
  an alert icon, both muted; word tags with `lang`; the "may contain" phrase once when an
  allergen topic is shown; `Notice` when unchecked.
- Texts: `LabelWords.*` keys in de, en, es, gsw-zh, gsw-be.

## Test strategy
- Unit (`LabelWordsTests`): every card language has words; every topic is a key the card can
  return, with words; the same topic set in every language; glosses known; topic selection
  follows the card (strict vs. normal lactose, party order, diet only empty, unknown
  language null); page renders the block with `lang`.
- E2E (`label-words.spec.ts`, phone): open the block in Italian, see "stagionato · gereift",
  the unchecked notice, no horizontal scroll, switch to French.

## Risks
- Wrong words on a label: unchecked notice, intro line "still read the whole ingredient
  list", the wording "look for" instead of "safe".

## Acceptance criteria
- Block shown under the card for a party with something to avoid, in the card language,
  closed by default, offline with the page.

## Out of scope
- Typical dishes per cuisine (25b·, needs 14c `menu-photo`).
- Words for single tree nuts, diets and the newer traits (FODMAP groups, salicylates,
  nickel, nightshades); those topics simply show no words yet.
