# Personal thresholds: design (wish 16a)

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 16a
(`thresholds-design`), direction 16 of [big-directions.md](big-directions.md#16-learn-personal-thresholds).
Decision: [ADR 0035](../adr/0035-personal-thresholds-from-counting.md).
Mock-up: [`docs/design/mockups/personal-thresholds.js`](../design/mockups/personal-thresholds.js).

## Problem and benefit
Many people with histamine or fructose intolerance tolerate a little of a food: parmesan
grated over pasta, a teaspoon of honey in a dressing. The app rates by the list and only knows
"avoid" or "fine". The diary and "Tolerated it?" already collect what went well. Turning that
into a concrete, reversible offer gives people more green and yellow recipes without guessing,
and keeps the decision with them.

## Fit (developer.md 4b)
1. **Flow and navigation:** the offer appears where the evidence is, the diary hints on
   `/tagebuch`, as a short "Vorschlag" block at the top of the hints panel, built from the
   same row as the existing "Ohne Beschwerden dabei" list. The
   setting it writes lives where the person already sets tolerance: the trait's
   "How strict?" row (ADR 0029) and the "Own experience" chips on the person page. No new
   page, tab, section, header button or setting.
2. **Concepts:** no new list. A trait threshold is ADR 0028's `SmallAmountsFine`; an
   ingredient threshold is an amount on an existing `Tolerated` entry. "Not now" is a diary
   entry kind in the existing diary store. Counting reuses the diary hints' input
   (`DiaryHints.Meals`) and window.
3. **Design system:** the offer is a `diary-hint` row with two existing buttons
   (`btn--primary` for "Ja, zählen", `btn--secondary` for "Nicht jetzt") and a short `hint`
   under it. The "Own experience" chip
   gains a second, muted part for the amount (`chip__meta`), which the design system catalogue
   gets in 16c. Nothing styled by hand.
4. **Code architecture:** counting is a pure domain rule (`ThresholdSuggestions`), like
   `DiaryPatterns` and `CommonCauses`; the page gets offers through the diary endpoints and
   writes through the profile store, as "Note as not tolerated" does today. Grams per
   serving are computed at ingest (ADR 0001); the runtime compares stored numbers. Recorded in
   ADR 0035.

## Design

### Counting rule (domain, pure)
Input: the person's counted meals (diary meals with complaints-or-not, "Tolerated it?"
answers), each with foods, amount class per trait and grams per serving where known; the
person's settings; the current phase; dismissed offers; today.

- Window: the last 90 days.
- Tolerated meal: no complaints within `DiaryPatterns.Window` after it, or "Yes".
  Not tolerated: complaints followed, or "No".
- **Trait offer:** trait in `Avoid`, dosable, not in `SmallAmountsFine`; ≥ 5 tolerated meals
  with the trait only as `small`; 0 not-tolerated meals with the trait in any class.
- **Ingredient offer:** ingredient counts against the person; not on `Tolerated` or
  `NotTolerated`; ≥ 5 tolerated meals with known grams; 0 not-tolerated meals with it;
  never when the line also carries an avoided non-dosable trait (allergen, diet).
  Amount = median of the tolerated grams, rounded down to 5 g steps (1 g below 10 g); no offer
  when that rounds to 0.
- Not during an elimination phase. Dismissed offers return only after 30 days and 3 more
  tolerated meals. At most 2 offers, trait offers first, then by count.

Example: parmesan in 6 tolerated meals at 5, 8, 10, 12, 20 and 25 g per serving, never in a
meal before complaints. Median 11 g, rounded down: "bis 10 g pro Portion".

### Data
- Diary snapshot (`DiaryFood`): `Doses` (trait → class) and `Grams` per serving, both
  optional (16b adds `Doses`, 16c adds `Grams`).
- Diary store: entry kind `ThresholdDismissed` with the offer key and the count.
- Profile: `Tolerated` entries `{ word, maxGramsPerServing? }`, plain strings still read.
- Flags (`flags_json`, 16c): `grams` per flagged line; `flags_version` + 1, re-rating.

### UI (draft wording, German; keys in `Locales/*.json` for all five languages when built)
- Diary hints, "Vorschlag" block at the top of the panel, one row per offer:
  "Parmesan · 6-mal, nie vor Beschwerden" and below
  "Deine Notizen zeigen: bis 10 g pro Portion ging gut. So viel als okay zählen?"
  buttons "Ja, zählen" and "Nicht jetzt". After "Ja": "Gespeichert: Parmesan bis 10 g ist
  für dich okay." with "Rückgängig".
- Trait offer: "Fruktose in kleinen Mengen · 5-mal ohne Beschwerden"
  "Wenig Fruktose pro Portion als okay zählen?"
- Person page, "Eigene Erfahrung": the "Verträgt trotzdem" chip (`ChipInput`) reads
  "Parmesan · bis 10 g"; typing "Parmesan bis 10 g" by hand sets the same amount, removing
  the chip removes it. The trait's "How strict?" row shows "Wenig geht" with "aus deinem
  Tagebuch".
- Doctor report (`DiaryReport`): the "Verträgt trotzdem" line names the amount.
- Under "Why?" on a recipe: "Parmesan: 8 g, bis 10 g ok für dich".
- Help (`HelpPage`): one question "Warum schlägt mir die App eine Menge vor?" with the
  counting rule in plain words.

## Architecture
- `DAOlicious.Domain`: `ThresholdSuggestions` (pure), `Tolerated` entry type, `VerdictRule`
  amount check (16c), `DiaryFood` fields.
- `DAOlicious.Data`: flag reading of `grams` (16c).
- Ingest (Python and the C# scorer): `grams` per flag from the existing unit conversion (16c).
- `DAOlicious.Web`: diary endpoints `POST /tagebuch/schwelle` (accept, dismiss, undo),
  `DiaryHintsPanel` rows, person page chip, help text. No new store file.
- No new project, no new dependency.

## Stages
- **16b `thresholds-suggest`** (after `trait-dose`): diary snapshot of amount classes, trait
  offers, accept/dismiss/undo, help text. E2E test on the phone profile.
- **16c `thresholds-ingredient`**: `grams` in flags (contract change, `change-schema` skill),
  `Tolerated` with amount, ingredient offers, person page chip with amount, "Why?" text.

## Test strategy
- Domain unit tests: thresholds of the rule (4 vs 5 meals, one not-tolerated meal blocks,
  90-day window, median and rounding, dismissed offers, phase suppression, at most 2).
- `VerdictRule` tests: amount known and below/above, unknown grams, groups.
- Profile JSON round trip with old string entries.
- E2E (phone): accept an offer in the diary, see the setting on the person page, undo.

## Risks
- Complaints from another food block an offer: accepted, conservative by design.
- Portion eaten is assumed to be one serving until 12f stores the eaten portion; then the
  snapshot grams scale with it.
- The counting numbers may need tuning after real use; they are constants with tests.

## Acceptance criteria
- ADR 0035 accepted, plan and mock-up in the repo, ideas rows 16b/16c match the stages.
- Mock-up rendered at 390 px in light and dark.

## Out of scope
- Any product code (stages 16b, 16c).
- Learning from free-text meals, symptoms by kind or strength, or time of day.
- Thresholds for diets and allergens: a person with an allergy never gets an offer (EU
  allergens are not dosable, `TraitDoseRule.Dosable`).
