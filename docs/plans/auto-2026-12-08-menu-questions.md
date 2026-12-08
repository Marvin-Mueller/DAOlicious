# Plan: questions per dish (wish 14d)

- Status: built (automatic, developer agent), 2026-12-08
- Origin: Marvin's wish 14d in `docs/automation/ideas.md`; ADR 0033 point 2; design
  `docs/plans/auto-2026-12-08-eating-out-design.md` ("Speisekarte": "from 14d, the questions
  in the menu's language to show the staff")
- Stacked on #241 (menu photo, wish 14c)

## Problem and benefit

The menu photo (14c) tells a person *what* to ask about ("Because of tomato, probably with
parmesan"), in the UI language. At the table the person still has to phrase the question
for the waiter, often in Italian or French. 14d adds, per dish, the exact questions in the
menu's language, ready to show the staff, built from the dish's open points.

## Alternatives considered

- **LLM-written questions** (at ingest or runtime): not reviewable, can be wrong in a
  health-relevant sentence, breaks ADR 0001 at runtime. Rejected.
- **The whole kitchen card per dish**: the card is about the person; the questions are about
  one dish. The card stays one tap away (segmented control).
- **One combined question** ("Does it contain butter, parmesan or white wine?"): needs a
  list grammar per language; one short question per point is easier to answer with yes/no.

## Fit

1. **Flow**: inside the dish row's existing "why" disclosure on `/auswaerts/speisekarte`,
   under the reasons. No new page, button or setting.
2. **Concepts**: the sentences are the kitchen card's reviewed templates
   (`EatingOut/allergy-card.json`, `AllergyCardTemplates`, ADR 0033): same six languages,
   same "reviewed" flag and "not checked yet" note, same heading "Could you tell me:".
   The menu's language is the one the household confirmed in the review. Points come from
   `DishEstimate` unchanged.
3. **Design system**: the card's question list style (`.card__list` look) in a small
   component; `lang` attribute on the questions; no new tokens.
4. **Architecture**: composition is a pure static function in Web next to `KitchenCard`
   (`EatingOut/DishQuestions.cs`), runtime only reads stored data and embedded templates.
   To name a described ingredient in the menu's own words, the ingest output of
   `rate-dishes` gains an optional `name` (canonical name) per line, so the runtime can map
   a flag back to the menu's wording without any knowledge-base lookup. Additive: menus
   saved before have no `name` and fall back to the general question.

## Design

- `rate-dishes` (`MenuRating`): the line's canonical name, stored as `canonical_name` next
  to its `role` (added by #241 for own experience; this stage reuses that field instead of a
  second `name`). `MenuStore` reads it into `SavedDishLine.CanonicalName` (nullable).
- `allergy-card.json`, every language:
  - `dish.without`: "Could you make it without {0}?" ({0} = the menu's own wording),
  - `dish.contains`: "Is there {0} in it?" ({0} = the food in the menu's language),
  - `dish.how`: "What is in this dish, and how is it made?",
  - `food.<name>` for every likely ingredient of `hidden-ingredients.json` (18 names).
- `DishQuestions.For(dish, estimate, language)`: per described point the "without"
  question with the menu's wording; per likely point the "contains" question; points that
  cannot be named in that language, or no points at all, give the "how" question once.
- **Load-bearing points are never asked about** (review round 1): a described point with
  `Blocking` is an ingredient that cannot sensibly be replaced (central domain rule), which is
  why the dish is "probably not"; "could you make it without tomato?" would suggest a swap the
  rating rejects. Such points give no question; a dish with only such points shows no
  question box at all (decided against the general "how" question: it adds nothing to
  "probably not"). Likely points are still asked ("is there X in it?"), because asking
  whether something is there never suggests a swap.
- **Defining points are not asked "without"** (review round 2): a described point whose line
  carries the dish (role `Defining`, e.g. the cream of a panna cotta) may be replaceable by a
  substitute (lactose-free cream, so not blocking), but it is never left out. Such a point
  falls back to the general "how" question, which lets the kitchen name its substitute. The
  E2E fixture shows "without" on the cream that finishes the risotto (role `Supporting`).
- Likely points only produce questions when they are flagged for "Today for", exactly as the
  estimate lists them; a likely ingredient that is fine for the party is not asked about.
- UI: under the reasons in the open row, heading "Ask the staff" (UI language), the
  questions in the menu's language (`lang`), and "not checked yet" for unreviewed languages.

## Test strategy

- `DishQuestionsTests`: described, likely, unmatched and empty cases; language fallback.
- `EatingOutTests`: every template language has the three question keys with `{0}` where
  needed and a `food.` name for every likely ingredient of `hidden-ingredients.json`.
- `MenuRatingTests`: lines carry the canonical name; `MenuDraftTests`: `name` is read and
  optional.
- E2E `menu-photo.spec.ts` (phone): the spaghetti row shows "Si può preparare senza
  pomodoro?" with `lang="it"`.

## Risks

- Translation quality: fixed sentences only; es, fr, it, pt marked unchecked like the card.
- Lines the household typed in the review keep their German wording; the question then
  names it in German (rare; noted in the PR).

## Acceptance criteria

- Every opened dish shows at least one question in the menu's language.
- No question is generated at runtime from free text other than the menu's own wording.

## Out of scope

Full-screen display of the questions, menus from restaurant websites (`menu-text`).
