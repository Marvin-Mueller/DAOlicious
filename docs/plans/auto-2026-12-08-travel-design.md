# Travel mode: design (wish 25a)

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 25a
(`travel-design`), direction 25 of [big-directions.md](big-directions.md#25-travel-mode).
Decision: [ADR 0044](../adr/0044-travel-packs-from-the-card-language.md).
Mock-up: [`docs/design/mockups/travel.js`](../design/mockups/travel.js).

## Problem and benefit
On holiday the household's usual safety net is gone: unknown dishes, a language the
staff speaks and the person does not, shop labels that cannot be read, often no signal.
The kitchen card (14b) already speaks six languages. What is missing is (a) which local
dishes usually hide something for this party, and (b) the words on a label that mean
"free from" or "contains", in that language. Both must work offline.

## Alternatives considered
- **Destination picker (countries) plus packs to download:** the obvious "travel mode".
  Rejected: a second chip row that repeats the language, a new setting, and a second
  offline mechanism next to the pinned page (ADR 0017). The card language already says
  where the person is.
- **A travel page or tab:** the tab bar is full (ADR 0025 addendum) and the job is the same
  as eating out ("what can this party eat here?").
- **Label words from an LLM or a translation service:** words on packs are fixed legal and
  shelf wording; they must be reviewed once, not generated.
- **Rating typical dishes at runtime:** knowledge base lookup in the request path, against
  ADR 0001.

## Fit (developer.md 4b)
1. **Flow and navigation:** everything lives on `/auswaerts` (Recipes tab), which is
   already reachable from "Today for" → "Weitere", the person page, the app-icon shortcut
   and help, and already pinned offline. Label words go under the kitchen card in the
   "Küchenkarte" segment; typical dishes go into the "Speisekarte" segment (14c) below the
   photographed menus, which is where a person asks "what could I order?". No new page,
   tab, header button or settings section.
2. **Concepts:** no "destination", "trip" or "pack" object. The card language chips are the
   destination (ADR 0044 §1); the remembered card language (14b·) keeps it per device.
   Label-word topics are the card's own avoid keys from `AllergyCard.Compose`, so the words
   are exactly as strict as the card for the same party. Typical dishes are rated like
   menu dishes (`DishEstimate`, hidden-ingredients table) and shown with the same dish row;
   no second rating path, no second "never Green" rule.
3. **Design system:** carried by existing blocks: the disclosure `details` pattern (as the
   shopping list's "more"), the segmented control, the menu dish row from 14c, `Notice`
   for "translation not yet checked", `hint` lines. One small addition for the catalogue:
   a **word tag** (`word-tag`), a static pill on the sunken surface (`--color-surface-2`)
   with the foreign word (`lang` set) and a muted gloss after it. It is not a `chip`: chips
   are tap targets, words are only read. Reusable by the scanner's label hints later. No
   new colour: the two groups are told apart by their heading and a muted `check` or
   `alert` icon; green and red stay the traffic light's.
4. **Code architecture:** label words are card data in `DAOlicious.Web/EatingOut` next to
   `allergy-card.json` (same loader, same tests). Dishes are knowledge data in
   `DAOlicious.Knowledge/data`, rated by `DAOlicious.Ingest.Cli` inside the existing startup
   re-rating job and read by the web app from the data folder, as menus are. Fits ADR 0001,
   0017, 0033 as they are; the new decision (no destination concept, rated reference file)
   is ADR 0044.

## Design

### Data
- `src/DAOlicious.Web/EatingOut/label-words.json`
  ```json
  { "it": { "reviewed": false,
      "may-contain": "può contenere tracce di",
      "topics": {
        "avoid.lactose":   { "look-for": ["senza lattosio", "delattosato"], "watch-for": ["latte", "panna", "siero di latte", "burro"] },
        "avoid.histamine": { "look-for": [], "watch-for": ["stagionato", "affumicato", "fermentato", "aceto", "vino"] },
        "avoid.trait.Gluten": { "look-for": ["senza glutine"], "watch-for": ["frumento", "orzo", "segale", "avena", "farro"] } },
      "glosses": { "de": { "stagionato": "gereift", "affumicato": "geräuchert" }, "en": { … }, "es": { … } } } }
  ```
  Allergen words from the language versions of Regulation (EU) 1169/2011 Annex II (they are
  what packs print in bold); free-from claims as the shelf wording of that language;
  histamine as hand-written categories only. Glosses per UI base language (de, en, es) so
  the person understands the word; Swiss German uses `de`.
- `src/DAOlicious.Knowledge/data/travel-dishes.json`
  ```json
  { "version": 1, "cuisines": { "it": { "name": { "de": "Italien", "en": "Italy", "es": "Italia" },
      "sources": [ { "title": "…", "publisher": "…", "url": "…", "checked": "2026-12" } ],
      "dishes": [ { "id": "carbonara", "local": "Spaghetti alla carbonara", "type": "pasta",
                    "about": { "de": "Spaghetti mit Ei, Speck und Käse", "en": "…", "es": "…" },
                    "typical": ["Spaghetti", "Ei", "Guanciale", "Pecorino"] } ] } } }
  ```
  15 to 25 dishes per cuisine, chosen as the ones on most menus; an ingredient is listed
  only when at least two sources agree.
- `travel-dishes.rated.json` (data folder, written by the startup re-rating job): per dish
  the described lines, `flags_json` and `flags_version`, plus the source file's hash. Shape
  versioned and tested on both sides like the menu output (ADR 0026, ADR 0033).

### Rule
- Label words: topics = avoid keys of `AllergyCard.Compose(party)`; per topic its
  `look-for` and `watch-for` lists in the card language; topics without words are left
  out; `may-contain` once at the end when any allergen trait is in the party.
- Dishes: at runtime `VerdictRule` per person on the stored flags, then `DishEstimate`:
  "probably not" when a typical (described) ingredient is problematic and load-bearing,
  otherwise "ask about X" with X the flagged typical and likely ingredients; never Green.
  Sorted: "ask" before "probably not", then by name; the party is "Today for".

### UI (phone first, German draft wording)
**Küchenkarte** (unchanged card on top), below the share actions:
```
▸ Auf Etiketten im Laden (Italienisch)          (details, closed)
    Darauf achten, das ist gut:
      (senza lattosio · ohne Laktose) (delattosato · Laktose entfernt)
    Das steckt drin:
      (stagionato · gereift) (affumicato · geräuchert) (latte · Milch) …
    „può contenere tracce di“ heisst „kann Spuren enthalten von“.
    Diese Wörter sind noch nicht geprüft.           (Notice, only when unreviewed)
```
**Speisekarte** (14c): photographed menus first; below, when the card language has dishes:
```
Typisch in Italien                                  (h2)
Rezepte sind in jeder Küche anders. Frag trotzdem nach.   (hint)
[dish row] Spaghetti alla carbonara · Spaghetti mit Ei, Speck und Käse
           Eher nicht: Pecorino (gereifter Käse)
[dish row] Risotto ai funghi · …   Frag nach: Bouillon, Weisswein, Parmesan
… 5 rows, then "Alle 18 zeigen"
```
- States: no pack for the language → nothing extra (today's page); dishes not rated yet →
  `hint` "Gerichte werden vorbereitet" instead of the list; nothing for the party to watch
  → the label block is not shown; everyone can eat every dish → rows still say "ask"
  (never Green). Offline: the hint under the language chips "Bleibt auf dem Handy, auch
  ohne Netz: Italienisch" once the page was loaded (same pinned page, ADR 0017).
- Accessibility: foreign words carry `lang`, glosses are real text (not only a `title`),
  icons with visually hidden labels ("gut", "steckt drin"), `details` keyboard-usable.
- Texts: all frame texts as locale keys in de, en, es, gsw-zh, gsw-be; words and dish
  names stay in the card language; dish descriptions come from the data file per UI base
  language.

## Stages
| Wish | What | Depends on |
|---|---|---|
| 25b `travel-packs` | proposed split: **label words** (file, loader, tests, block under the card, word tag in the catalogue) | 14b (merged) |
| 25b· (new row) | **typical dishes**: data for it/fr/es/pt, rating in the startup job, block in the Speisekarte segment | 14c `menu-photo`, 25b |

The idea agent can split row 25b accordingly (feature PRs do not edit `ideas.md`).

## Test strategy (for the build stages)
- Unit: every label-word topic key is a key `AllergyCard` can return; every language has a
  block per topic it lists; glosses exist for every word in de, en, es. Topic selection is
  exactly `Compose`'s avoid keys for a party (strict lactose shows butter words, normal does
  not).
- Ingest: travel dishes rated through `rate-dishes`, `flags_version` and hash written; a
  changed file re-rates, an unchanged one does not; dish types exist in the hidden table.
- Web: `DishEstimate` never returns Green for a typical dish; dishes block hidden without
  a rated file.
- E2E (phone): choose Italiano, open "Auf Etiketten im Laden", see a lactose word for a
  lactose party; switch to Speisekarte, see "Typisch in Italien"; go offline, reload, the
  block is still there.

## Risks
- Wrong or outdated words on a label hurt trust: reviewed flag, sources, wording "look for"
  instead of "safe".
- Dish lists invite reading as a verdict: never Green, the hint line, the same "ask"
  wording as the menu photo.
- Content effort: four cuisines and six word blocks; start with Italian and French.

## Acceptance criteria
- ADR 0044 accepted; stages listed; mock-up rendered light and dark at 390 px on the live
  demo app without horizontal scrolling.

## Out of scope
- Countries outside the six card languages (needs new reviewed card languages first).
- Restaurant or shop finder, maps, currency, packing lists.
- Translating the person's own free-text "not tolerated" words.
- A Thai, Greek or Japanese cuisine before its card language exists.
