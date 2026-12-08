# Suggest a threshold from the diary (wish 16b)

Status: built · Date: 2026-12-08 · Origin: automatic (developer agent)

Design basis: ADR 0035 and `auto-2026-12-08-thresholds-design.md` (stage 16b). Stage 16c
(single ingredients with grams) is out of scope here.

## Problem and benefit
A person who avoids fructose or sorbitol often tolerates a little of it (a spoon of honey in
a sauce). ADR 0028 added "small amounts are fine" per trait, but the person has to know
that and find the switch. The diary already knows which meals went well; it can say so and
offer the switch, without deciding for the person.

## Alternatives considered
- **Set it automatically**: changes ratings behind the person's back (ADR 0035, rejected).
- **A separate thresholds list or page**: a third place for "does this person tolerate X"
  next to the trait strictness and "own experience" (ADR 0029, rejected).
- **Store "Not now" on the person profile**: ADR 0035 puts it in the diary store, next to
  the counts it depends on; one more entry kind keeps it there.

## Fit
1. **Flow:** the offer lives in the diary hints (`DiaryHintsPanel`), as a "Suggestion" block
   at the top of the panel, seen without opening "More". No new page, tab or setting.
2. **Concepts:** the answer writes the existing `SmallAmountsFine` mask (ADR 0028), shown on
   the person page under "Small amounts", where it can be changed any time. "Not now" is a
   diary entry kind (`ThresholdDismissed`) that the timeline, report and export never show
   (`DiaryStore.For` leaves it out; `DiaryStore.Dismissals` reads it).
3. **Design system:** reuses `diary-hint` rows, buttons, `Notice` toasts and `hint` text;
   one small stylesheet `diary-offers.css` with tokens only.
4. **Architecture:** counting is a pure domain rule (`ThresholdSuggestions`, next to
   `DiaryPatterns`); the page gets offers from the counted meals it already builds; the
   endpoint `POST /tagebuch/schwelle` writes through `ProfileStore` like "Note as not
   tolerated". Runtime only compares stored classes, no knowledge base, no LLM.

## Design
- `DiaryFood.Doses`: amount class per dose-sensitive trait, from the stored flags at logging
  time (`DiaryFoods.DosesOf`); a trait the flag has without a class is `Unknown`; two flags on
  one name: small only when both say small.
- `CountedMeal.On`: day of the meal, so the 90-day window can be applied; "Tolerated it?"
  answers use their day. Answers read the current flags (ADR 0035 rule 7).
- `ThresholdSuggestions.For(meals, settings, phase, dismissed, today)`: trait avoided, dosable,
  not yet small-fine; at least 5 tolerated meals in 90 days with the trait only small; no meal
  with the trait in any class followed by complaints; none during avoidance or test phase;
  a dismissed offer returns after 30 days and 3 more tolerated meals; at most 2, most
  tolerated first.
- Endpoint `/tagebuch/schwelle`: `answer=ja|zurueck|spaeter`, `trait`, `count`; only traits
  the person avoids and that are dosable; "ja" redirects with `eingetragen=schwelle-<Trait>`,
  which shows the saved line with "Undo" in place of the offer.
- Demo data: the shakshuka gets half a teaspoon of honey (a small amount of fructose per
  serving), so the E2E test and screenshots have something to count.

## Test strategy
- Domain: `ThresholdSuggestionsTests` (4 vs 5 meals, one complaint blocks, large/unknown do
  not count, mixed meal, window, settings, phases, dismissals, order and limit),
  `DiaryFoodsTests` for the dose snapshot.
- Web: `DiaryThresholdTests` (yes/undo, not now hidden from the timeline, refused traits and
  answers, doses survive the diary file).
- E2E (phone): `diary.spec.ts` accepts, undoes and puts off an offer.

## Risks
- Older diary meals have no doses and count only through "Tolerated it?" answers.
- The demo recipe change shifts the shakshuka's ingredient list in screenshots slightly.

## Acceptance criteria
- With 5 small, tolerated meals the offer shows; "Yes" sets the switch, "Undo" clears it,
  "Not now" hides it; nothing changes without an answer.

## Out of scope
- Single ingredients with grams and the `Tolerated` amount (16c).
- Offers from free-text meals.
