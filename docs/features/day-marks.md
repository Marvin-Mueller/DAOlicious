# Day marks: what else played a part

> How the feature works and why. Formerly the plan `docs/plans/diary-cofactors.md`; kept as a
> feature description since the feature is live. The stored entry is described in
> [ADR 0025, addendum 4](../adr/0025-food-diary.md). Mock-up of the first design:
> `docs/design/mockups/diary-cofactors.js`.

## Why
The diary counts meals against complaints in the 8 hours after them. A day with wine, ibuprofen,
a stressful deadline or the premenstrual phase can bring complaints the food did not cause, or
make a food that is usually fine cause them. Such a meal would push a harmless food into the
hints or hold back a threshold offer. A day mark takes that day out of the counting, with one
tap and no judgement.

## The marks
Six marks per person and day, several at once (`DayFactors`):

| Mark (de) | Flag | Why (source id) |
|---|---|---|
| Alkohol | `Alcohol` | influences the reaction (`reese-2017`, `fischer-2022-alpha-gal`) |
| Schmerzmittel | `Painkillers` | ASA, other NSAIDs and other medications (`reese-2017`, `fischer-2022-alpha-gal`) |
| Sport | `Exercise` | strengthens allergic reactions (`fischer-2022-alpha-gal`) |
| Periode | `Period` | hormone status, more symptoms premenstrually (`reese-2017`) |
| Stress | `Stress` | individual risk factor (`reese-2017`), irritable bowel (`monash-fodmap-steps`) |
| Krank | `Sick` | a cold or a stomach bug brings complaints of its own (needs no source) |

"Periode" shows for every person: the app has no sex field and gets none for this. The day
sheet asks to mark the days before it too. There is no "other" chip: free text is the note, and
nothing can count it.

## Where they are set
- **Today:** "Was sonst war" on `/diary` (`DiaryElseChips`), six chips that save on every tap.
- **Earlier days:** the day row at the top of a day in the timeline (`DiaryDayRow`), next to
  "Ohne Beschwerden". It opens a sheet; saving with no chip removes the mark.
- **With a complaint, or in the day check of a guided test:** the same chips (`DiaryDayChips`)
  for the day of the complaint or the test meal ([reintroduction.md](reintroduction.md), Design 8).
  These forms save more than the marks, so they send only the chips that were changed
  (`js/day-chips.js`): a mark set meanwhile on another device is never overwritten.

## What they change
Everything is computed when the page is read (`DiaryDays`, pure); nothing derived is stored.

1. **A meal is left out** of the food hints and the threshold offers when its own day is marked,
   or when a complaint within the 8 hours after it falls on a marked day (the window can cross
   midnight). It counts neither as tolerated nor as not tolerated, so a mark can also make an
   offer appear that a bad day held back. "Tolerated it?" answers go by the day of the answer, or
   by the logged meal of the same recipe that day or the day before.
   The minimums and the base rate apply to the meals that are left.
2. **The hints say so:** how many meals on how many marked days were not counted.
3. **A counting hint per mark** ("Beschwerden an markierten Tagen"): at least 3 marked days with
   complaints, at least half of the mark's days, and clearly more often than on unmarked days
   (the limits of the food hints, `DiaryPatterns`). Only days whose outcome is known count (a
   complaint or "Ohne Beschwerden"). This also catches marks set only because a day went badly:
   they take the suspects out of the food hints, but then show up here.
4. **A guided test** with a marked day suggests "Später nochmal testen".
5. **The doctor report** shows the marks per day and in the overview, the
   [monthly review](monthly-review.md) counts them per mark. Shown, not interpreted, and never on
   the shared image of the month.

Verdicts, the week plan and the diet phases never read the marks.

## Limits and wording
- Never "wegen", "Auslöser" or "Risiko", and not "Kofaktor" (a word from the literature, not the
  person's view). The app says that a day does not count and that complaints can have other
  reasons on it.
- "Schmerzmittel" carries no advice; the help says never to stop a medication without talking to
  a doctor.
- Marks are health data of one person: visibility, retention and deletion are those of every
  diary entry ([ADR 0025](../adr/0025-food-diary.md)).
- A day is the local date in the household's time zone.
- Someone who marks every day gets no food hints; the "not counted" line explains why.

## Rejected alternatives
- **Only the free note:** nothing can count text honestly.
- **A full medical log** (medication names and doses, sleep, mood, cycle prediction): more health
  data and more friction than a count of six yes/no marks can use.
- **Marks per meal:** stress, the period or a cold last the day; twice the taps for no better count.
- **Weighting marked days** instead of leaving them out: a probability, which ADR 0025 rules out.
- **Rules per intolerance** (alcohol only for histamine, exercise only for alpha-gal): the sources
  give no such split for a diary, and one rule can be explained in one sentence.
- **A setting "my factors" per person:** a second place to maintain; six chips are short enough
  to always show.
