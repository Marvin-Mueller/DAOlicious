# Travel mode: packs follow the kitchen card's language, dishes rated at ingest

> How the feature works and why. Formerly ADR 0046 (2026-12-08); kept as a feature description since the feature is live.

## Context
Wish 25 (decided 2026-12-08, [big-directions.md](../plans/big-directions.md#25-travel-mode)):
abroad a household needs the kitchen card in the local language, an idea of which local
dishes usually hide something, and the words to look for on labels in shops, also without
signal. Eating out (ADR 0033) already has the card in six reviewed languages, the menu photo
with `DishEstimate` and the hidden-ingredients table (14c), and a pinned offline page
(ADR 0017). The rules stay: runtime read-only (ADR 0001), same rating everywhere
(`VerdictRule`, `FlaggedIngredient`), no medical promise, no machine translation at runtime,
no SIGHI data in the open repo (ADR 0016).

## How it works
1. **No destination concept: the card language is the pack key.** A travel pack belongs to
   a card language of `allergy-card.json` (`it`, `fr`, `es`, `pt` first; `de` and `en` get
   label words only). Picking the card language on `/eating-out` already says "where": the
   page then also shows that language's label words and its typical dishes. No country
   list, no trip, no new setting, no new store. The last chosen card language is
   remembered per device by the kitchen-card share stage (14b·); travel adds nothing to it.
   A second cuisine for one language (Mexico next to Spain) becomes a cuisine chip inside
   the dishes block when its data exists, not a destination picker.
2. **Label words are reviewed card data, keyed by the card's own topics.** A new file
   `src/DAOlicious.Web/EatingOut/label-words.json` holds, per card language and per
   `AllergyCard` avoid key (`avoid.histamine`, `avoid.lactose`, `avoid.trait.Gluten`, …):
   `look-for` (free-from claims, e.g. "senza lattosio") and `watch-for` (label words that
   mean the topic is in, e.g. "stagionato", "affumicato", "latte"), plus one shared
   `may-contain` phrase. Allergen words follow the official language versions of
   Regulation (EU) 1169/2011 Annex II; free-from claims follow the language's usual shelf
   wording; histamine words are hand-written categories (aged, cured, smoked, fermented,
   vinegar), never from the SIGHI list. Single nuts and pine nuts name the other names packs use
   (marzipan, "Queensland nuts"); the FODMAP groups name the additives and syrups (inulin, E 420)
   next to the foods of the card line, and bring no "may contain" phrase, because amounts
   matter there, not traces. Every language carries `reviewed` like the card
   templates and shares their loader (`AllergyCardTemplates`) and the key-completeness
   unit test. Which topics show comes from `AllergyCard.Compose` for the party, so the
   words list is exactly as strict as the card. Explanations around the words are UI locale
   keys (ADR 0008); the words themselves stay in the card language.
3. **Typical dishes are curated knowledge data, rated by the ingest, never at runtime.**
   `src/DAOlicious.Knowledge/data/travel-dishes.json` lists per card language about 15 to 25
   dishes: local name, a one-line description per UI base language (`de`, `en`, `es`;
   Swiss German falls back to `de`), dish type from `hidden-ingredients.json` (14c),
   typical ingredients as German canonical names, sources (published recipe collections,
   national food portals; at least two agree on an ingredient). The background re-rating
   job that runs after start (`ReevaluateOnStartup`, `ImportJobKind.Reevaluate`) also rates
   these dishes through the menu path of `DAOlicious.Ingest.Cli` (`rate-dishes` from 14c:
   typical ingredients as described lines, the dish type's hidden ingredients as `likely`)
   when the file's content hash or `flags_version` changed, and writes
   `travel-dishes.rated.json` into the data folder. It is app-wide reference data, not
   household data: it is not in the backup and is rebuilt from the repo. The web app reads it
   like the menus (`menus.json`, ADR 0033), and at runtime `VerdictRule` plus `DishEstimate`
   give each dish "probably not" or "ask about X" per party. **A typical dish is never
   Green**, exactly like a photographed menu dish: recipes differ between kitchens.
4. **Place: inside the two segments of `/eating-out`, no new page.** Label words are a
   collapsed block under the kitchen card ("Auf Etiketten im Laden"); typical dishes are a
   block in the "Speisekarte" segment below the photographed menus ("Typisch in Italien"),
   using the same dish row as menu dishes. Both render in the same response as the card,
   so the page the service worker already pins (ADR 0017, `samePersonCard`) carries the
   whole pack offline; a hint line names the language that is kept.

## Consequences
- Travel works without AI, without a key and offline once the page was opened with the
  destination's language.
- Content work with a review step: four dish files and six label-word blocks; until a block
  is reviewed it says so, like an unreviewed card language.
- The dishes depend on the menu-photo stage (14c: `DishEstimate`, hidden-ingredients table,
  `rate-dishes`); label words only on the card (14b). They can ship as separate stages.
- One more output of the startup re-rating job; if it has not run yet (first start, new
  rules), the dishes block shows a calm "being prepared" state, never unrated dishes.
- A language without a pack shows only the card, as today.
- Architecture test wanted (automation cannot edit `tests/DAOlicious.Architecture.Tests`):
  the web project must not reference `DAOlicious.Knowledge` dish data directly (only the
  rated file), as for menus.

## Rejected alternatives
- **A destination picker (country list) next to the language chips:** a second chip row
  that mostly repeats the language, a new concept and setting; the language already is the
  destination for the card, the words and the cuisine.
- **A separate "Travel" page or download button for packs:** the pinned `/eating-out` page
  already works offline; a second offline mechanism (pack download, own cache) would
  duplicate ADR 0017.
- **Rating typical dishes at runtime from the knowledge base:** a knowledge base lookup in
  the request path breaks ADR 0001.
- **Committing pre-rated dish files:** they would go stale with every knowledge base change;
  the startup job already re-rates outdated rows.
- **Machine-translated or LLM-written label words:** not reviewable and varying; label
  words must be exactly what is printed on packs.
- **Green for a typical dish without flags:** a dish name says nothing about one kitchen's
  recipe; same rule as the menu photo.
