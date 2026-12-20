# Plan: other triggers in the diary (cofactor day marks)

- Status: stages 1 and 2 built (automatic, 2026-12-11); the chips on the "Ohne Beschwerden" answer of the reintroduction day check and "Später nochmal testen" for a marked test day were built with `reintroduce-day-check` ([features/reintroduction.md](../features/reintroduction.md), Design 8). Origin: backlog entry `diary-cofactors-fit`
  (core track), building on the food diary (ADR 0025), the diary hints (`DiaryPatterns`), the
  threshold offers ([features/personal-thresholds.md](../features/personal-thresholds.md),
  wishes 16b and 16c) and the guided reintroduction ([features/reintroduction.md](../features/reintroduction.md)).
- Mock-up: `docs/design/mockups/diary-cofactors.js` (states `day`, `sheet`, `complaint`,
  `hints`).

## Stages

| Stage | Row | Content | State |
|---|---|---|---|
| 1 | `diary-cofactors` | the day mark entry, the pure rule that leaves marked days out of the hints and the threshold offers, the day row in the timeline with its sheet, the chips in the complaint sheet, the "not counted" line in the hints, report, export, help, news | built |
| 2 | `diary-cofactor-hints` | a counting hint per mark ("Beschwerden an Tagen mit Stress: 4 von 5"), the marks in the reintroduction day check instead of its note field, the month review line | built; the day check's "Beschwerden" answer opens the complaint sheet, which already carries the chips; chips on its "Ohne Beschwerden" answer and the result rule for a marked test day were built with `reintroduce-day-check` |

## Problem and benefit

The diary counts meals against complaints in the 8 hours after them (ADR 0025). A day with
wine, ibuprofen, a stressful deadline or the premenstrual phase can bring complaints that
the food did not cause, or make a food that is usually fine cause them. Today such a meal
counts like any other: it can push a harmless food into "Vor Beschwerden öfter dabei", hold
back a threshold offer for a food that is fine on normal days, or, the other way round, never
show up because the person stopped logging. The only place for "there was something else"
is the free note, which nothing counts.

The histamine guideline names exactly these factors: concomitant alcohol, acetylsalicylic
acid and other NSAIDs and other medications, and hormone status influence how a person
reacts; symptoms increase in the premenstrual phase; individual risk factors such as stress,
menstruation and medication use are to be taken into account when the food choice is widened,
and they "can be best identified by using a symptom and food diary" (Reese 2017, source
`reese-2017`). Monash names stress for irritable bowel ("Stress can also exacerbate IBS
symptoms", Step 3 resource, `monash-fodmap-steps`). For alpha-gal, alcohol, exercise and
painkillers strengthen a reaction (`fischer-2022-alpha-gal`, already in our article). A
stomach bug or a cold brings complaints of its own; that needs no source, only a mark.

Benefit: the counting the app already does gets cleaner, with one tap per day and no new
judgement. The doctor's report shows the same marks next to the complaints.

## What others do

- **Cara Care** (gut-health app, seen in the review of 2026-12-10 up to its gates: diagnosis
  and access code; the rest from its store page): a medical log with medication, stress,
  sleep, period and bowel movements next to food. Rich, but a log for the doctor; it does not
  feed what the app tells the person about foods.
- **Symptom trackers and period apps** log moods, workouts and cycle days with many more
  options; they do not know meals.
- **Histamine apps** list foods; none we found takes the guideline's factors into account.

What we take: one-tap marks per day, the short list the guideline names. What we add: the
marks change the counting (leave the day out), and say so. What we leave out: medication
names and doses, cycle prediction, sleep, mood scales: more health data, more friction, and
nothing the counting could use honestly.

## Fit

1. **Flow and navigation.** The diary timeline on `/diary` is where a person looks back at
   a day; the marks live in **one day row** at the top of each day's list. The complaint
   sheet, where people are when something went wrong, asks the same question for that day. No
   new page, tab, header button or settings section; the hints panel gets one line.
2. **Concepts.** One diary store (ADR 0025), one more entry kind per person and day, the same
   visibility (`DiaryAccess`), retention (two years) and export path. The day mark
   "Ohne Beschwerden" (`NoComplaints`) exists since `diary-symptom-free-days`, with the first
   day row (`.diary-day__row`, only on days with meals and nothing about complaints); both are
   **day marks**, and both live in the same day row: "Ohne Beschwerden" on the left, "Anderes"
   on the right. No second list of
   "factors" anywhere else: the reintroduction day check (stage 2) shows the same chips
   instead of its note field. Words: "spielte mit", "Anderes", "zählt nicht mit"; never
   "Auslöser" as a claim, "Risiko", "Kofaktor" (a word from the code and the literature,
   not from the person's view).
3. **Design system.** Reuses the sheet, `chip-choices` with checkbox chips, the day title of
   the timeline, `diary-hint` rows and the hint text. One small new pattern: the **day row**
   (a row inside a day's list, before the timed items, holding day-level marks as quiet
   chips and one quiet button). Stage 1 adds it to `docs/design/README.md` and `/design`;
   `NoComplaints` and later day-level marks use it.
4. **Code architecture.** Domain: a `DayFactors` flags enum and a pure `DiaryDays` rule next to
   `DiaryPatterns` (which meals fall on a marked day); `DiaryPatterns.Count` and
   `ThresholdSuggestions` take the marked days and return how many meals they left out. Web:
   one endpoint in `DiaryEndpoints` (`/diary/day`), a component `DiaryDayRow.razor`, its
   sheet `DiaryDaySheet.razor`, own CSS file. The store gains one entry kind and one field on
   `DiaryEntry`; no new file, no schema or flags change, nothing on the ingest side. The
   runtime stays a read of stored entries and a count (ADR 0001). Stage 1 records the entry
   shape as an addendum of ADR 0025.

## Design

### 1. The marks

Six marks, one tap each, several per day:

| Mark (de) | Flag | Why (source) |
|---|---|---|
| Alkohol | `Alcohol` | alcohol influences the reaction (reese-2017; fischer-2022-alpha-gal) |
| Schmerzmittel | `Painkillers` | ASA, other NSAIDs and other medications (reese-2017; fischer-2022-alpha-gal) |
| Sport | `Exercise` | strengthens allergic reactions (fischer-2022-alpha-gal) |
| Periode | `Period` | hormone status, more symptoms premenstrually (reese-2017) |
| Stress | `Stress` | individual risk factor (reese-2017), IBS (monash-fodmap-steps) |
| Krank | `Sick` | a cold or a stomach bug brings complaints of its own (no source needed) |

"Periode" shows for every person (no sex field exists and none is added). The chip label of
"Periode" stays short; its sheet hint says "auch die Tage davor", following the guideline's
premenstrual phase. No "Anderes" chip: free text is the note, and nothing can count it.

### 2. Where they are set (stage 1)

- **Day row** (state `day`): every day in the timeline starts with a row. Without marks it
  shows one quiet button "Spielte noch etwas mit?"; with marks it shows them as quiet chips
  ("Alkohol · Stress") and "Ändern", plus the line "Zählt nicht für Hinweise" in the hint
  colour. Today's day always appears in the timeline once the diary has any entry, so today
  can be marked before anything is logged. Tapping opens the **day sheet** (state `sheet`):
  title "Mittwoch, 9. Dezember: Was spielte mit?", the six chips, the hint "Tage mit
  einer Markierung zählen nicht für Hinweise und Vorschläge. Bei der Periode auch die Tage
  davor markieren.", "Speichern". Saving with no chip removes the mark.
- **Complaint sheet** (state `complaint`): a third fieldset under the strength, "Spielte heute
  noch etwas mit?", the same chips, preset from the day's mark; saving the complaint saves
  the day mark of the complaint's day too. Optional: the complaint saves without it.
- **Daily reminder** (`reminders`, when on): the reminder already opens the diary; it opens
  it at today's day row (`#heute`). No extra notification text.

### 3. What the marks change (stage 1)

A pure rule, `DiaryDays.Marked(entries, localDate)`, returns the set of marked dates per
person. Then:

- **Hints** (`DiaryPatterns.Count`): a meal is **left out** when its day is marked, or when a
  complaint that made it "followed by complaints" falls on a marked day (the 8-hour window can
  cross midnight). "Tolerated it?" answers count by the answer's day, as today. The minimums
  (10 meals, 3 with complaints) apply to the meals that are left; the base rate too. The
  result carries `LeftOut` (meals) and `LeftOutDays`.
- **Threshold offers** (`ThresholdSuggestions`): the same meals are left out, both as
  tolerated and as not tolerated. Not counting a marked "not tolerated" meal can make an
  offer appear that a marked day held back: that is the point, and the offer still needs 5
  tolerated meals on unmarked days.
- **Hints panel** (state `hints`): one line under the base line, only when something was left
  out: "Nicht mitgezählt: 6 Mahlzeiten an 3 Tagen mit Alkohol, Stress oder Ähnlichem." The
  "So zählen wir" text names the rule.
- **Report to the doctor:** each day of the timeline part shows its marks next to the date;
  the summary gets one line "Markierte Tage: Stress 4, Periode 3, Alkohol 2". The marks are
  shown, not interpreted.
- **Nothing else:** verdicts, the traffic light, the week plan and the phases do not read the
  marks. Marks of a deleted person go with the person.

Not chosen for the counting: weighting a marked day with half a meal (a probability, ADR 0025
rule 5 rules it out), and per-intolerance rules (alcohol only for histamine, exercise only for
alpha-gal): the sources do not give such a split for a diary, and one simple rule can be
explained in one sentence.

### 4. Counting hint per mark (stage 2)

With the same minimums as the food hints (at least 3 marked days with complaints, at least
half of the marked days, clearly above the unmarked days), a `diary-hint` row per mark under
its own heading "Beschwerden an markierten Tagen" ("Stress · an 4 von 5 Tagen"), shown whether
or not the food hints have enough meals yet. Only days whose outcome is known count (a
complaint or "Ohne Beschwerden"), like meals (ADR 0025): a marked day without either is not a
good day. Built as `DiaryDays.Hints`.
Counting only, the same "Hinweis, keine Diagnose" line. The reintroduction day check (if
`reintroduce-days` is built) shows the six chips instead of the one-line note field, and a
test day with a mark and complaints makes the result suggest "Später nochmal testen". The
monthly review gets the line "Markierte Tage: Stress 3, Alkohol 1" (the report's wording) in its
diary group when there are any; the shared image never shows it.

### 5. Texts and safety

- Never "du verträgst" or "wegen": the line says "zählt nicht mit", the help says why: "An
  solchen Tagen können Beschwerden auch andere Gründe haben."
- "Schmerzmittel" carries no advice; the help adds "Setz nie ein Medikament ab, ohne mit
  deiner Ärztin oder deinem Arzt zu sprechen" (the line the DAO article already uses).
- The marks are health data of one person: same visibility rule (ADR 0025 rule 2), not in
  the household export of other accounts, not sent anywhere, not in Apple Health export.

### 6. Data

`DiaryEntry` gains one optional field; JSON stays readable by older images (an unknown kind
is dropped by `IsValid`, so a rollback loses the marks but no meals; named in the ADR
addendum):

- `DiaryKind.DayMark` (number chosen at build time, after `Test` and `NoComplaints` if those
  are merged first): `At` = noon of the local date, `Factors` = `DayFactors` flags (not
  `None`). At most one per person and date: saving replaces it, saving without flags deletes
  it. `IsValid`: `Factors != None`.

## Architecture

- Domain (`DAOlicious.Domain`): `DayFactors`, `DiaryDays` (pure), `DiaryPatterns.Count` and
  `ThresholdSuggestions` with an optional set of marked dates (callers without it behave as
  today).
- Web (`DAOlicious.Web/Diary`): `POST /diary/day` (person, date, factors; antiforgery,
  `DiaryAccess`, date not in the future and within the retention), the complaint endpoint
  reads the same chips, `DiaryHints.Meals` passes the marked dates, report and export parts.
- UI: `Components/UI/DiaryDayRow.razor`, `DiaryDaySheet.razor`, `wwwroot/css/diary-day.css`;
  the page gets one line per day.
- No ingest, schema, flags or knowledge-base change; no network; no LLM (ADR 0001).

## Test strategy

- Unit (domain): a meal on a marked day is left out; a meal the day before whose complaint
  falls after midnight on a marked day is left out; minimums count only the meals left;
  `LeftOut` and `LeftOutDays`; threshold offers ignore marked meals on both sides; no marks
  behaves exactly as today (existing tests unchanged).
- Unit (web): one mark per person and date (replace, delete on empty), visibility through
  `DiaryAccess`, future dates refused, complaint with chips writes the mark.
- E2E (phone, `handy`): tap "Spielte noch etwas mit?", pick "Stress", save: the day row shows
  "Stress" and the sheet closes without a full reload; the complaint sheet shows the chip
  preset; the hints line appears on the demo diary with marks. Sheets page list in
  `sheets.spec.ts`.
- Accessibility: chips are real checkboxes with labels, the day row button names the day.

## Risks

- **Fewer hints.** Leaving days out lowers the counts; a person who marks every day gets no
  hints. Mitigation: the "Nicht mitgezählt" line says why, the "noch nicht genug" line counts
  only the meals left.
- **Marking after the fact.** A person may mark a day only because complaints came. That
  removes exactly the meals that would have been suspects. Mitigation: the sheet hint asks to
  mark what happened, the report shows every mark to the doctor, and stage 2 counts the marks
  themselves, so a mark set on every bad day shows up as "Beschwerden an Tagen mit Stress".
- **Day boundary.** Marks are per local date in the household's zone (`Audiences.LocalDate`),
  like the "Today for" cookie; a late dinner on a marked evening counts to that date.
- **Entry kind numbers race** with `reintroduce-days`: the build PR picks the number after
  checking open PRs (dev-gotchas: number races).

## Acceptance criteria

- Every day of the timeline has a day row; marks can be set, changed and removed in one sheet.
- The complaint sheet sets the mark of its day.
- Meals on marked days do not count for the hints and the threshold offers; the panel says how
  many were left out.
- The doctor's report lists the marks per day and in the summary.
- Help, news fragment (de, en, es) and the `/design` day row exist; no verdict changes.

## Out of scope

- Medication names, doses, a medication list; cycle tracking or prediction; sleep, mood or
  weather; importing workouts or cycle days from Apple Health (idea for later, if the health
  export ever reads back).
- Any change to the traffic light or a profile setting from a mark.
- A score or probability per mark.

## Rejected alternatives

- **Only the free note:** nothing can count text honestly; that is today's state.
- **A full medical log like Cara Care:** more health data and friction for a count that needs
  six yes/no marks per day.
- **Marks per meal instead of per day:** alcohol or a painkiller is taken at one time, but
  stress, the period or a cold last the day; per meal doubles the taps for no better count.
- **Weighting marked days:** a probability (ADR 0025 rule 5).
- **A setting "my factors" per person:** a second place to maintain; the six chips are short
  enough to always show.
