# Plan: Kitchen card for eating out (wish 14b)

Status: built · Date: 2026-12-08 · Origin: automatic (developer agent), Marvin's wish 14b
([big-directions.md](big-directions.md#14-eating-out)) · Design:
[eating-out design](auto-2026-12-08-eating-out-design.md), ADR [0033](../adr/0033-eating-out.md)

## Problem and benefit

In a restaurant a person has to explain their intolerances to the staff, often in another
language. The app already knows every person's settings; the kitchen card turns them into
fixed, reviewed sentences in the restaurant's language: what to leave out and what to
ask. Works for the whole party of "Today for", without AI and offline.

## Alternatives considered

- Card sentences as UI locale keys: rejected in ADR 0033 (restaurant language is not the
  UI language, reviewed domain text with its own life cycle).
- A free-text note per person: drifts from the settings, one language only.
- Machine translation at runtime: not reviewable, breaks ADR 0001.
- A canvas share image now: deferred; the card shares as text through the existing share
  box and prints with the print view. The image is listed under "Ideas for later".

## Fit

Answers to developer.md 4b, as designed in the eating-out plan:
1. **Flow and navigation:** one page `/auswaerts` under the Recipes tab (the tab stays
   active, like import and recipe pages). Entry points where the need comes up: a row
   "Auswärts essen: Küchenkarte" at the end of the "Today for" sheet ("Weitere"), a quiet
   row on the person page ("Küchenkarte für <name>", card for that person only), an
   app-icon shortcut, a help question and a tour (`auswaerts`). No new tab, no header
   button. The segmented control "Küchenkarte · Speisekarte" waits for 14c: with one view
   it would be a control with one option.
2. **Concepts:** the party is "Today for" (`AudiencePicker`, ADR 0006); what to avoid comes
   only from `IntoleranceSettings` (`EffectiveAvoid`, diets, `TraitFamilies`); no second
   allergy list. New: the term "Küchenkarte".
3. **Design system:** existing page header, chips (language choice as links with
   `aria-current`, styled like a chosen "Today for" chip), `Notice`, `EmptyState`,
   share box (`data-share-from`), `PrintButton`. New block `.allergy-card` (calm surface,
   large type, full-screen variant) is in `docs/design/README.md` and `/design`.
4. **Code architecture:** pure `AllergyCard.Compose` in `DAOlicious.Domain`; templates
   `EatingOut/allergy-card.json` (embedded) loaded by `EatingOut/AllergyCardTemplates`;
   `EatingOut/KitchenCard` maps items to sentences; the page only renders. No endpoint,
   no store, nothing in `Program.cs`.

## Design

- Domain: `CardItem(Kind, Key)`; `Compose(party)` merges: histamine (hand-written
  categories, never SIGHI), lactose (strict variant wins), the strictest diet as one line
  plus traits it does not cover (animal rennet stays unless everyone allows it), every
  avoided trait (single nuts dropped under "nuts", legumes name soy, peanut and lupin).
  Questions follow from the axes and trait groups (stock, sauce, fryer, separate
  preparation, wine and vinegar, fish fresh, freshly cooked, cream and butter). Dislikes
  and own "not tolerated" words never reach the card.
- Card wording: an intolerance or allergy is only claimed when someone in the party has
  one (`AllergyCard.IsMedical`); diets and choices alone (vegetarian, pork, alcohol) give
  a neutral "do not eat" intro and note. A diet never hides a trait someone ticked
  themselves (a fish allergy next to a vegetarian stays on the card).
- The German card uses Swiss spelling and words (ss, Rahm, Peperoni) on purpose: the
  household eats out mainly in Switzerland; German and Austrian staff understand it.
- Offline the service worker answers `/auswaerts` only with a stored card of the same
  person (or the same "Today for" card), never loosely like the list.
- Templates: 56 keys per language, de and en `reviewed: true`, es, fr, it, pt
  `reviewed: false` with a notice under the card. Allergen names follow the EU Annex II
  wording.
- Page `/auswaerts?sprache=<code>&person=<id>`: default card language is the UI's base
  language, else English. Full screen (`js/allergy-card.js`): Fullscreen API where there
  is one, a fixed layer elsewhere (iPhone), wake lock, close button, Escape.
- Offline: the service worker keeps and pins `/auswaerts` (ADR 0017).

## Test strategy

- Domain unit tests (`AllergyCardTests`): every rule above, determinism, every trait has a key.
- Web tests (`EatingOutTests`): every key in every language, reviewed flags, language
  pick, share text, page per party and per person, entry points.
- E2E (`eating-out.spec.ts`, phone): from the "Today for" sheet, switch language, full
  screen and back with focus; person page link. `a11y.spec.ts` covers `/auswaerts`.

## Risks

- Translation quality of es, fr, it, pt: marked as unchecked until a speaker confirms.
- New traits from open PRs (FODMAP groups, nightshades, nickel, salicylates) must add card
  sentences in all six languages: `Templates_HaveEveryKeyInEveryLanguage` fails until they do.

## Acceptance criteria

- The card shows for "Today for" and for one person, in six languages, full screen and
  offline; nothing is generated at runtime.

## Out of scope

- Menu photo and dish estimate (14c, 14d), the share image, remembering the card language
  per device.
