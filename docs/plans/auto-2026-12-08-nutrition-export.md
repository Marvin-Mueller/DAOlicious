# Plan: nutrition CSV export (wish 12g)

- Status: built (automatic, developer agent), 2026-12-08
- Origin: Marvin's wish 12g in `docs/automation/ideas.md`; nutrition plan `docs/plans/nutrition.md`
  ("export of the diary nutrients per meal and per day is the honest way out" instead of a
  direct sync), ADR 0031
- Stacked on #237 (wish 12f, nutrition in the diary)

## Problem and benefit

People who track nutrition often keep a spreadsheet or another tracking app. Since 12f the
diary stores the values of every meal eaten from the collection, but they are only visible in
the app and the printed report. A CSV file per meal or per day lets them take the numbers
along without a second log and without connecting the app to any third party.

## Alternatives considered

- **Direct sync to tracking apps**: needs accounts and API keys per service, sends health data
  to third parties; rejected in the nutrition plan (see `rejected.md`). Apple Health follows
  as its own one-way shortcut (12h).
- **Part of the household ZIP export**: the ZIP is a backup for restoring, not a file for a
  spreadsheet; it already carries the diary entries with their values.
- **One CSV with meal and day rows mixed**: hard to sort or chart; two files with one row kind
  each import cleanly.
- **Semicolons and decimal commas for German spreadsheets**: then English and other apps read
  it wrong. Comma-separated with a dot (RFC 4180) is what every import dialog understands;
  a UTF-8 byte order mark keeps umlauts intact in spreadsheet apps.

## Fit

1. **Flow and navigation**: no new page, tab or setting. The export lives in the doctor report,
   right below its nutrition summary, and takes the report's person and period (2, 4 or 12
   weeks); the buttons only appear when that period has values. Hidden on paper.
2. **Concepts**: reuses the report period (now one helper `DiaryPeriod` for the report and the
   export instead of a copy), the diary's visibility rule (`DiaryAccess`) and the stored meal
   snapshots (ADR 0031 point 8). No new store.
3. **Design system**: two `btn btn--secondary` links with the download icon, like "Download
   everything" on the privacy page; a small group label in `--color-text-2`.
4. **Code architecture**: rows and CSV text are pure Domain code (`DiaryNutritionExport`), the
   GET endpoint sits next to the other diary endpoints (`DiaryExportEndpoints`, mapped from
   `MapDiaryEndpoints`, so `Program.cs` does not grow). Runtime only reads stored values.

## Design

- Domain `DiaryNutritionExport`: `Meals` (oldest first, local time, with or without values),
  `Days` (every day with a meal: meals, meals with values, sum), `MealsCsv`/`DaysCsv` with the
  column names passed in, `Field` (RFC 4180 quoting; a leading `=`, `+`, `-`, `@`, tab or
  carriage return gets an apostrophe against spreadsheet formula injection, since meal titles
  are free text).
- Columns per meal: day, time, meal, the eight values (energy kcal, then grams), rough
  estimate (1/0, empty without values). Per day: day, meals, meals with values, eight values.
  Values with one decimal, empty fields when nothing was counted (never a made-up 0).
- Web: `GET /tagebuch/naehrwerte.csv?person=&wochen=&je=tag`, 404 for a diary the request may
  not see, `Cache-Control: no-store`, file name `naehrwerte-mahlzeiten-<from>-<to>.csv`
  (localized). Column names from the locales (all five languages).
- UI: `DiaryNutritionReport` gets `PersonId` and `Weeks` and shows the group "Als Tabelle (CSV)
  für andere Apps" with "Pro Mahlzeit" and "Pro Tag".

## Test strategy

Domain unit tests (order, local day, invariant numbers, empty fields, quoting and formula
guard, header width); Web tests for the links in the report, both files' content and headers,
no-store and the 404; Playwright on phone and desktop taps both buttons and reads the
downloads (own person, removed afterwards).

## Risks

- The base PRs may still change `MealNutrition`; the export follows them.
- Spreadsheet apps in German locales may need the import dialog for comma separators; the
  help says CSV, and the file is standard.

## Acceptance criteria

- With at least one meal with values in the period, the report shows both download buttons.
- The meal file lists every meal of the period, with values or empty fields; the day file
  sums per local day.
- Only diaries visible to the request can be downloaded; the response is never cached.

## Out of scope

- Own period picker beyond the report's 2, 4 and 12 weeks.
- Other formats (Excel, JSON) and Apple Health (12h).
