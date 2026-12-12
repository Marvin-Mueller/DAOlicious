# Plan: test one group at a time (guided reintroduction)

- Status: design stage (automatic, 2026-12-10). Origin: backlog entry `reintroduce-fit`
  (core track), building on the diary phases (ADR 0025 stage 4), low FODMAP phases (wish 8b,
  `FodmapPhases`), intolerance settings (ADR 0029 rule 2) and personal thresholds
  ([features/personal-thresholds.md](../features/personal-thresholds.md), wishes 16b and 16c).
- Mock-up: `docs/design/mockups/reintroduction.js` (states `start`, `day`, `check`, `pause`,
  `result`).

## Stages

| Stage | Slug | What | State |
|---|---|---|---|
| 0 | `reintroduce-fit` | this plan, mock-up | done |
| 1 | `reintroduce-days` | test entry in the diary store, the pure `Reintroduction` rule, the running test in the phase card (start sheet, day strip, "Gegessen", day check, pause), writing the existing "no complaints" day mark from the day check; **low FODMAP only** (see below) | done (#562) |
| 2 | `reintroduce-result` | the result block at the end of a test, writing into the existing settings, the finished tests list replacing the FODMAP group buttons, help text and news | done (#606) |
| 3 | `reintroduce-histamine` | histamine tests with a typed food (looked up with `IIngredientCatalog`, the stored recipe flags), the single-food column of the result table, the finished foods list, help text and news | in review |
| 4 | `reintroduce-day-check` | chips on the day check's "Ohne Beschwerden" answer and "Später nochmal testen" for a marked test day (idea from #573), more start suggestions for histamine (foods from the diary hints, test meals without a result) | open, depends on 3 |

Stage 1 builds the test for **low FODMAP** only, with the foods of the day-1 table below.
Stage 3 adds the histamine test with a typed food: the runtime looks the name up in what
ingest stored for the recipes (`IIngredientCatalog`, the same lookup as the ingredient check;
no knowledge-base lookup at runtime) and reads the food's stored allergen and diet traits from
its flag. A name no recipe knows, or one known only from flags older than traits, cannot be
tested ("never an allergen food" could not be kept for it). The note field of the day check
(Design 6) is not built: the day marks of `diary-cofactors` (alcohol, painkillers, period,
stress, ...) now record what else played a part, in one place for every day.

## Problem and benefit

The test phase exists, but it leaves the person alone at the hardest part of an elimination
diet. Today a meal can be marked as a test (a food for histamine, a group for low FODMAP);
the phase card counts test meals and complaints afterwards, and for FODMAP a group row has one
binary button, "Vertragen" or "Wieder meiden". What is missing:

- **What to eat, how much, on which day.** Published protocols test one food over three days
  in rising amounts and then pause. The person has to plan that on paper.
- **A day without an entry is not a good day.** The count reads "no complaint entry within
  8 hours" as tolerated, so a forgotten entry turns into a pass.
- **The result is coarser than the settings.** The settings can already say "small amounts
  are fine" (`SmallAmountsFine`, ADR 0028; `AvoidLowLactose` for lactose) and "tolerates
  parmesan up to 10 g" (`ToleratedUpTo`, 16c). A test is the best moment to learn exactly
  that, and the card only offers yes or no; for histamine it offers nothing and the text
  asks the person to edit the lists on the person page by hand.

Benefit: the test phase becomes something the app walks with the person, one day at a
time, and its outcome lands in the settings that drive every traffic light, at the precision
the person found ("bis 120 g Milch ging gut"), instead of "avoid all lactose" for good. That
is the app's core promise (detection per person, as exact as the person's own experience).

## Sources and what they say

| Source | What we take |
|---|---|
| Monash University, "Step 2: Reintroduction" (resource PDF, monashfodmap.com/documents/208) | one FODMAP group at a time over **3 days with the serve increased daily**, keep the low FODMAP background diet, **2–3 days break** between challenges, "some symptoms are normal, continue if acceptable; if intolerable, stop and wait for symptoms to improve", start with lactose, test combinations only after single groups, with a dietitian |
| Monash FODMAP blog, "Reintroduction using the diary function" (2020-08-05) | the app suggests a challenge food per group and day serves, "a guide": adjust to your usual intake, start smaller and increase; a challenge is passed with **no or minor symptoms** that do not affect daily activities |
| Cambridge University Hospitals NHS, "Reintroducing fermentable carbohydrates" (patient leaflet) | day 1 the suggested portion, **day 2 double, day 3 triple**, the same food all three days; mild symptoms: the larger portion may follow; **moderate to severe: stop** and do not go larger; symptoms only on day 2 or 3: keep the **day 1 portion** afterwards; be symptom free before the next food (usually three days); keep a food and symptom diary. Day 1 portions per group (below) |
| Reese et al. 2017, German guideline on adverse reactions to ingested histamine (Allergo J Int; `reese-2017` in `Articles/sources.json`) | the test phase lasts **up to 6 weeks**: "targeted re-introduction of suspected foods" to **determine the individual histamine tolerance**, taking individual factors into account (stress, menstruation, medication). It gives **no** schedule of amounts for foods; ascending doses exist only for a histamine provocation under medical supervision |

So the three days in rising amounts are a **published FODMAP protocol**. For histamine the
app offers the same frame because it serves the guideline's aim (find the individual
amount), but it never says the guideline prescribes it, and the person sets the amounts.

**Day 1 portions** (CUH leaflet; grams converted by us where the leaflet gives pieces,
rounded, named as approximate in the UI). Two foods per group, the first is the default:

| Group | Food (canonical name) | Day 1 | Day 2 | Day 3 |
|---|---|---|---|---|
| Lactose | Milch | 125 g (125 ml) | 250 g | 375 g |
| Lactose | Joghurt | 125 g | 250 g | 375 g |
| Fructose | Mango | 75 g (¼ fruit) | 150 g | 225 g |
| Fructose | Honig | 7 g (1 tsp) | 14 g | 21 g |
| Sorbitol | Avocado | 40 g (¼ fruit) | 80 g | 120 g |
| Mannitol | Süsskartoffel | 100 g | 200 g | 300 g |
| Mannitol | Blumenkohl | 60 g | 120 g | 180 g |
| GOS | Kichererbsen (cooked) | 80 g | 160 g | 240 g |
| Fructans | Brot (wheat) | 35 g (1 slice) | 70 g | 105 g |
| Fructans | Zwiebel (cooked) | 10 g (1 tbsp) | 20 g | 30 g |

Fructans from different foods are tested separately (both sources); the table offers bread
first. The names are the canonical names the knowledge base already uses (`Milch`, `Joghurt`,
`Mango`, `Honig`, `Avocado`, `Süsskartoffel`, `Blumenkohl`, `Kichererbsen`, `Zwiebel`), so an
"up to X g" result matches recipe lines. Bread has no single canonical name yet (wheat
appears as `Weizenmehl` and `Weizen`): stage 1 picks the name recipe lines for bread
resolve to, or drops the row. Stage 1 adds both leaflets to
`docs/knowledge-base/sources.md` and `Articles/sources.json`.

## Comparison with other apps

- **Monash FODMAP app:** reintroduction lives in the diary; a challenge food is suggested per
  group with a serve per day; symptoms are logged in the same diary. It does not change any
  food ratings afterwards: the person reads the result and remembers it.
- **Symptom trackers and gut diaries** (Cara Care's medical log seen in the review of
  2026-12-10 needs a diagnosis and an access code; free gut diaries log symptoms per day):
  they track, but do not guide a test and do not write a result anywhere.
- **Histamine apps** list foods and levels; none we found walks a single-food test with
  amounts.

What we take: the challenge lives where the diary already is, a suggested food and amount
per day that the person may change, one tap per day. What we add: a day check that does not
read silence as "fine", and a result that writes into the person's settings at the amount
found, so recipes re-rate right away. What we leave out: combination challenges (apple =
fructose + sorbitol) until single results exist (Monash says the same), and any score.

## Fit

1. **Flow and navigation.** The test phase card on `/tagebuch` (`DiaryPhaseCard`) is where a
   person in the test phase already is; the running test becomes the top of that card. No new
   page, tab, header button or settings section. Starting a test is a sheet from the card,
   like the meal and complaint sheets. Outside the test phase nothing changes.
2. **Concepts.** One kind of phase (ADR 0029 rule 7), one diary store (ADR 0025), one place
   for results: the settings (ADR 0029 rule 2: "tolerated" removes the trait from `Avoid`,
   "small amounts" sets `SmallAmountsFine`, "not tolerated" keeps it), plus `Tolerated` with
   `ToleratedUpTo` and `NotTolerated` for single foods (16c). The test is a diary entry, not
   a new store; test meals stay ordinary meal entries with `IsTest`. "Ohne Beschwerden" is the
   same day mark that `diary-symptom-free-days` built (one entry kind, see Design 4). Words: the app already says "Test", "Testphase", "Testlebensmittel"; the new UI
   says "Test", "Testtag", "Pause". Never "Challenge", "Provokation", "bestanden",
   "durchgefallen".
3. **Design system.** Reuses the phase card, `diary-hint` rows, sheets, the amount stepper
   (`ToleratedAmountStepper`), segmented choices and buttons. One new pattern: the **day
   strip** (three test days and the pause as small cells with state: geplant, heute, gegessen,
   ohne Beschwerden, Beschwerden, offen). Stage 1 adds it to `docs/design/README.md` and
   `/design` so the week plan or the month review can reuse it.
4. **Code architecture.** Domain: a pure `Reintroduction` rule next to `FodmapPhases` and
   `DiaryPhases` (reads entries, returns the running test, the day, the next amount, the
   suggested result); the day-1 portions as a small static table in the domain with source
   ids, like `FodmapPhases.AvoidanceWeeks`. Web: endpoints in `DiaryEndpoints`
   (`/tagebuch/test/...`), a component `DiaryTestCard.razor` inside the phase card, own CSS
   file. The store gains optional fields on `DiaryEntry` (below), no new file, no schema or
   flags change, nothing on the ingest side. Runtime stays a read of stored entries and a
   comparison (ADR 0001). Stage 1 records the entry shape as addendum 3 of ADR 0025.

## Design

### 1. Starting a test (state `start`)

In the test phase the card shows **"Nächsten Test starten"** (primary when no test runs and
no pause is open). It opens a sheet:

- **What:** low FODMAP: the six groups as a segmented list, untested ones first, each with its
  default food ("Laktose · z. B. Milch"); a second line lets the person pick the other food of
  the table or type another one (a chip input on canonical names). Histamine: a chip input on
  canonical names, with up to four suggestions from the person's own diary: words on
  `NotTolerated`, foods from the hints "came up before complaints more often", foods of
  meals marked as test without a result. A food that carries a trait the person avoids
  **without a threshold** (EU allergens, diets) is never offered and cannot be typed: an
  allergy is not tested at home (same rule as personal-thresholds rule 2).
- **How much:** three day amounts, prefilled from the table (FODMAP) or from day 1 typed by
  the person, doubled and tripled (histamine); each is a stepper in grams, "bei Getränken:
  ml ≈ g". One line under it: "Ein Vorschlag aus Ernährungsleitfäden. Passe die Mengen mit
  deiner Ernährungsberatung an."
- **Start:** "Test starten" (today is day 1) or "Morgen starten".

### 2. A test day (states `day`, `check`)

The card's top block shows the food, the day and the **day strip** (Tag 1, Tag 2, Tag 3,
Pause) and one task at a time:

- Before eating: "Heute: 250 g Milch" and **"Gegessen"** (logs a meal entry with the food,
  the grams, `IsTest`, the group and the test's id, at the current time; editable later in
  the timeline like every meal) and a quiet "Anderes eingetragen" link to the meal sheet.
- After eating, the **day check**: "Wie ging's nach dem Test?" with **"Ohne Beschwerden"**
  and **"Beschwerden eintragen"** (opens the existing complaint sheet). A complaint entry
  within the diary window (`DiaryPatterns.Window`, 8 h) after the test meal answers the
  check by itself. The check can be answered until the next day's amount is due; the strip
  shows the answer per day (green check, strength dot, or "offen").
- Rules per day (CUH, Monash): no or mild complaints → the next day's amount; **medium or
  strong** complaints → the test stops early ("Heute nicht weiter steigern") and goes to the
  result; an **open** check blocks the next amount ("Trag erst ein, wie es dir ging").
  A skipped day does not count as eaten; the test waits (the day counter shows the test day,
  not the calendar day). A test not continued for 7 days ends without a result and says so.

### 3. Pause (state `pause`)

After day 3 (or an early stop) the strip shows the pause: **3 days** (Monash 2–3, CUH
"usually three"), "Pause bis Samstag, 14. Dezember. Iss wieder wie in der Karenzphase." The
next test can start after the pause and only when the last day before has no complaints
("Starte erst, wenn du ein paar Tage ohne Beschwerden bist"); the button stays secondary
until then. The result (below) can be chosen during the pause.

### 4. Day mark "Ohne Beschwerden"

The diary entry kind `NoComplaints` per person and day, written by the day check. It already
exists: `diary-symptom-free-days` built it for the whole diary (one tap in the day row of the
timeline, `/tagebuch/ohne-beschwerden`) and changed the counting with it (a meal counts as
without complaints only on such a day or a day with complaints, `DiaryPatterns.Known`). The
day check only adds another entry point to the same kind.

### 5. Result (state `result`, stage 2)

Built in stage 2 for low FODMAP tests (the group column of the second table): the result
block sits under the pause text of the test card (`DiaryTestResult.razor`), the suggested
choice is the primary button with a "Vorschlag" tag, "Später nochmal testen" is quiet. A
chosen result shows what it changed and "Rückgängig" while the pause runs; after the pause
the group row shows the latest result ("Mango · Nicht vertragen · 12. Dezember"). The row
keeps its "Vertragen"/"Wieder meiden" button: without it a group tested before stage 2, or
without a guided test, could not be set from the diary, and the button writes the same
setting, so nothing is stored twice.

After the last day (or an early stop), a short summary of what happened and the choices that
fit the test. The app **suggests** one choice by counting (marked "Vorschlag"); the person
picks, nothing changes before that:

| What happened | Suggested | Also offered |
|---|---|---|
| 3 days, no or mild complaints | "Vertragen" | "Bis {day 3 amount} g", "Später nochmal testen" |
| stopped on day 2 or 3 | "Bis {last good amount} g" | "Wenig davon ist okay" (only where the settings have it), "Nicht vertragen", "Später nochmal testen" |
| stopped on day 1 | "Nicht vertragen" | "Später nochmal testen" |

What each choice writes (only into settings that exist):

| Choice | FODMAP group with a trait | Lactose | Single food (histamine, or the food of a FODMAP test) |
|---|---|---|---|
| Vertragen | trait out of `Avoid` (`FodmapPhases.WithResult`) | `LactoseActive` off | word on `Tolerated`, no amount |
| Bis X g | word of the tested food on `Tolerated` with `ToleratedUpTo` = X (the group stays avoided for other foods) | same, e.g. "Milch bis 250 g" | word on `Tolerated` with X |
| Wenig davon ist okay | `SmallAmountsFine` for dosable traits (fructose, sorbitol, fructans: `TraitDoseRule.Dosable`); not offered for mannitol and GOS | `AvoidLowLactose` off (hard cheese and butter count as fine) | not offered |
| Nicht vertragen | trait stays in `Avoid` | stays on | word on `NotTolerated` |
| Später nochmal testen | nothing | nothing | nothing |

The test entry stores the choice and the amount (history for the report to the doctor and
for "Getestet" rows) and what the choice replaced (group avoided or not, an amount the food
already had), so "Rückgängig" restores exactly that; the settings hold the effect. "Bis X g"
is not offered for a food on the "does not tolerate" list. Undo: "Rückgängig" until the page is
left, later in the place where the setting lives (person page), as for threshold offers.
After the choice: "Gespeichert. Rezepte mit Milch bis 250 g zählen jetzt für dich als
passend." The finished tests list replaces the FODMAP group buttons (`DiaryFodmapGroups`)
with one row per group or food: "Milch · bis 250 g · 12. Dez." and a quiet "Nochmal
testen". For histamine it replaces the plain "Getestet" count list. Old test meals without a
test entry keep showing in the count list as today.

### 6. Texts and safety

- Every block carries the diary's line: test with your doctor or dietitian. Low FODMAP keeps
  its "only with a diagnosed irritable bowel" line. No diagnosis wording: "ging gut",
  "Beschwerden danach", never "du verträgst" before the person chose it.
- Never for allergens or diets (Design 1). Strong complaints: the check says "Bei starken
  Beschwerden: hör mit dem Test auf und sprich mit deiner Ärztin oder deinem Arzt."
- Histamine: the guideline names stress, menstruation and medication as factors; until
  `diary-cofactors-fit` exists, the day check carries a one-line note field ("Anderes, das
  heute mitspielt?"), stored as the complaint or day mark's note.

### 5b. Histamine results (stage 3)

The single-food column above, with one change: the test is the newest experience of that food,
so a result **replaces** what the person's lists said about it. "Vertragen" puts the word on
`Tolerated` without an amount, "Bis X g" with the amount, "Nicht vertragen" on `NotTolerated`;
each takes the word off the other list (`ReintroductionFoodResult`). So "Bis X g" is offered for
a food on `NotTolerated` too, and a re-test of such a food is the common case: the start sheet
suggests those words. The test entry's `Prior` keeps whether the word was on either list and
its amount, so "Rückgängig" restores both lists. The finished histamine tests show as a
"Results" list under the card (latest result per food since the histamine avoidance start);
the "Getestet" count of marked test meals stays below it.

A broader `NotTolerated` word that still covers the tested food ("tomate" for a test of
"Tomatenmark", `TasteRule.MatchesFood`) is never dropped by a test result: it says more than
the one food. Then "Vertragen" and "Bis X g" would change nothing, so they are not offered and
the result block names the word that still applies (`ReintroductionFoodResult.StillRefusedBy`).
The start sheet suggests only `NotTolerated` words the recipes know by that exact name; foods
known only from recipes in the trash do not count (ADR 0013). Avoided FODMAP traits (mannitol,
GOS, ...) do not block a histamine test: they are an intolerance with an amount, not an allergy.

Known limit: the running test is not tied to the diet. A FODMAP test still in its pause shows on
the histamine card (and blocks "Nächsten Test starten") after the person switches diets, and the
other way round; stage 4 can tie the running test to the diet it was started in.

### 7. Data

`DiaryEntry` gains optional fields, all null for other kinds (JSON stays readable by older
images: unknown kinds are dropped by the existing `IsValid` filter, so a rollback loses the
test entries but no meals; named in the ADR addendum):

- `DiaryKind.Test`: `Title` = food (canonical name), `TestGroup` (FODMAP) or none (a histamine
  test; an older image drops such entries as invalid, losing the histamine tests but no meals),
  `DayGrams` = three amounts, `At` = start, `TestResult` (none, tolerated, up to, small
  amounts, not tolerated, retest) and `ResultGrams`, `ResultAt`.
- Test meals: existing meal entries with `IsTest`, `TestGroup`, `Foods = [name, grams]`, plus
  `TestId`.
- `DiaryKind.NoComplaints`: person and day.

Visibility and export follow `DiaryAccess` and the existing export rules. Deleting a person
deletes their tests with the diary.

## Architecture

- **Domain (pure):** `Reintroduction.Current(entries, today)` → running test with day,
  amount due, check state per day, stop reason, pause end; `Reintroduction.Suggest(test,
  entries)` → the suggested and offered choices; `Reintroduction.Apply(settings, test,
  choice, grams)` → new settings (uses `FodmapPhases.WithResult`, `ToleratedAmounts.Keep`).
  Constants: 3 test days, 3 pause days, 7 days to abandon, the day-1 table with source ids.
  No I/O, no clock (today passed in), unit tested.
- **Web:** `DiaryTestCard.razor` (running test, strip, check, pause), `DiaryTestSheet.razor`
  (start), `DiaryTestResult.razor` (stage 2), endpoints `POST /tagebuch/test/start`,
  `/eaten`, `/check`, `/result`, `/abandon`, all with antiforgery and `DiaryAccess`.
  `wwwroot/css/diary-test.css`. Texts in all locales (de, en, es, gsw-zh, gsw-be).
- **Not touched:** ingest, recipe DB, flags, `VerdictRule` (the result reaches the verdict
  only through settings that already exist).

## Test strategy

- Domain: day progression, skipped days, the open check blocking, mild vs. medium/strong
  stop, the 8 h window answering a check, pause end, abandon after 7 days, suggestions for
  each row of the table, `Apply` for every cell of the second table, never an allergen food,
  canonical names of the day-1 table exist in the knowledge base.
- Web: endpoint tests for start/eaten/check/result incl. `DiaryAccess` and antiforgery;
  store round trip with old JSON (no new fields) and new JSON.
- E2E (phone profile, demo household): start a lactose test, eat day 1, "Ohne Beschwerden",
  day 2 with medium complaints stops, choose "Bis 125 g", the person page shows "Milch · bis
  125 g", a recipe with 100 g milk turns green for that person.

## Risks

- **Medical weight.** A home test can be misread as a diagnosis. Mitigation: guidance wording,
  the dietitian line on every block, never for allergens, the person chooses every result.
- **Grams of liquids.** ml ≈ g is close for milk and juice, not for honey; the table stores
  grams and the UI says "ungefähr".
- **Test food vs. recipe lines.** "Milch bis 250 g" matches only lines named "Milch"
  (`TasteRule.MatchesWhole`), not cream or yoghurt; that is the honest scope of one test and
  the result text says which food it covers.
- **Two features touching the day mark.** `diary-symptom-free-days` must reuse
  `NoComplaints`, not add a second kind; named in its backlog row via this plan.

## Acceptance criteria

- In the test phase the card offers "Nächsten Test starten"; a started test shows the food,
  the day strip and one task at a time; "Gegessen" logs a test meal with grams.
- A day without a check blocks the next amount; medium or strong complaints stop the test.
- The pause shows its end date; the next test waits for it.
- The result offers only choices the settings can hold, writes them there, and the traffic
  light follows without any re-rating step; "Rückgängig" restores the settings.
- No allergen or diet food can be tested. Every text is in all locales; light and dark;
  tap targets ≥ 44 px; works without JS (forms post, the sheet falls back to a page section).

## Out of scope

- Combination challenges (fructose + sorbitol), "re-challenge" schedules, reminders for the
  test day (could come with `reminders` later).
- A score, a probability or a chart of the test.
- Histamine provocation with histamine doses (only under medical supervision, guideline).
- Changing the counting of hints and threshold offers (`diary-symptom-free-days`,
  `diary-cofactors-fit` own that).

## Rejected alternatives

- **A separate "Tests" page or tab:** the phase card is where the test phase lives; the tab
  bar is full (ADR 0025 addendum 2).
- **Storing results in the test only and reading them at rating time:** a second source of
  truth next to the settings (ADR 0029, rejected there too).
- **Fixed amounts the person cannot change:** Monash calls its serves a guide; usual intake
  differs.
- **Reading a missing complaint entry as "tolerated":** the core gap this plan closes.
- **Automatic result without a choice:** changes ratings behind the person's back.
