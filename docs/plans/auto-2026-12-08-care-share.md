# Plan: choose what the doctor report shows (29b)

Status: built · Date: 2026-12-08 · Origin: automatic (wish 29b)

Design, fit, architecture, tests and acceptance criteria: see
[auto-2026-12-08-care-share-design.md](auto-2026-12-08-care-share-design.md) and
[ADR 0051](../adr/0051-doctor-report-stays-a-document.md). This stage builds that design.

## As built

- `Web/Diary/ReportParts.cs` (pure): parse of `teile` (comma lists or repeated values),
  defaults, round trip. The sheet's GET form always sends an empty `teile` marker, so
  "every part off" is not read as "no choice".
- `Components/UI/DiaryReportParts.razor`: "Inhalt" button and the standard sheet; entries
  and notes use the existing master/sub `toggle-group`, so notes hide when entries are off.
  The form carries `data-close-sheet` (it is the sheet's own action).
- `DiaryReport.razor`: sections render only when chosen (absent from the HTML, so neither
  print nor copy includes them); the summary line under the tools (screen only) and the
  footer line (screen and paper) name the parts; period links keep a non-default choice.
- Nutrition off by default: the CSV export buttons (wish 12g) stay on screen anyway (they
  never print), so the "Show me" spot `diary-export` keeps its target.
- Help question "Wie gebe ich meiner Ärztin oder meinem Arzt mein Tagebuch?".

## Deviations from the design

- The sheet is a full GET navigation, not an enhanced one: the report starts at the top
  again, which matches reading it from the top before printing.
