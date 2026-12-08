# Plan: sharing the diary report with a doctor (design, 29a)

Status: design done, 29b open · Date: 2026-12-08 · Origin: automatic (wish 29a,
[big-directions.md](big-directions.md#29-sharing-with-a-doctor-or-dietitian))

Decision: [ADR 0049](../adr/0049-doctor-report-stays-a-document.md). Mock-up:
[docs/design/mockups/doctor-report.js](../design/mockups/doctor-report.js). Docs only, no
product code.

## Problem and benefit

People with a suspected intolerance go to a doctor or dietitian with their diary. The
report `/tagebuch/bericht` already gives one person over 2, 4 or 12 weeks on paper or as a
PDF. Wish 29 asks for sharing with explicit consent: only the person decides, for one
recipient, what is included, for how long, and can take it back.

Two things are missing today:
- **Choice of content.** The report always includes everything, also the free-text note
  of every entry. Notes are where people write about others (who they ate with, who was
  ill) or about things unrelated to food. Today the only way to leave them out is not to
  print.
- **What the document is.** A printed report does not say which parts it contains or that
  it is an excerpt; a reader cannot tell a full report from a trimmed one.

## Alternatives considered

1. **Read-only link with expiry, revocation and a view log** (original 29b). Rejected:
   first unauthenticated page with health data, links travel and get opened by scanners
   (a useless view log), revocation does not undo a saved copy, a doctor's record wants a
   dated document. Details in ADR 0049; line in `docs/product/rejected.md`.
2. **Read-only account for the doctor.** Breaks the household boundary (ADR 0036) and needs
   a passkey per practice.
3. **Send by mail from the app.** Needs a mail service (account, cost); the phone's share
   sheet from the print dialog already sends the PDF anywhere.
4. **Chosen parts in the URL, the document says what it is** (chosen). Smallest change
   that gives the person real control over what leaves the app, without a new store or a
   new page.
5. **Store the choice per person.** Not worth a stored setting for something done a few
   times a year; defaults cover the usual visit.

## Fit (developer.md 4b)

1. **Flow and navigation:** the report page is where a person prepares the doctor's visit;
   the choice sits there, next to the period choice and the print button. No new page,
   tab, header button or settings section. The diary's "Report for your doctor" link stays
   the only way in.
2. **Concepts:** no new concept. The parts are the report's existing sections (settings,
   overview with hints, nutrition, entries, with notes as a sub-part of entries).
   Visibility stays `DiaryAccess` (ADR 0025); nothing new about who may see what.
3. **Design system:** standard sheet (`.sheet`, popover, "Fertig" in the head, primary
   action at the bottom), switch rows like the person settings, secondary button next to
   the primary print button, muted summary line like the period meta. No new component.
   The mock-up uses only existing tokens.
4. **Code architecture:** the report page stays a read over `DiaryStore` and
   `IRecipeQuery`. The parse of `?teile=` and the defaults go into a small pure type next to
   the report (`ReportParts` in `Web/Diary`, parse and format, unit-tested), so the page
   only asks `parts.Notes` etc. No new store, no contract change, no runtime cost.

Nothing had to be restructured.

## Design (for 29b)

### URL and model
- `/tagebuch/bericht?person=<id>&wochen=4&teile=einstellungen,uebersicht,eintraege`
  (German path words like the existing `wochen`). Known words: `einstellungen`,
  `uebersicht`, `naehrwerte`, `eintraege`, `notizen`. Missing parameter = defaults
  (settings, overview, entries); unknown words are ignored; `notizen` without `eintraege`
  is dropped. The period links keep `teile`, the sheet's form keeps `wochen`.
- `ReportParts` (record with five bools): `Parse(string?)`, `ToQuery()`, `Default`.

### UI (mock-up states `tools`, `sheet`, `footer`)
- Tools row: "Inhalt" (secondary) before "Drucken oder als PDF" (primary). Below it one
  muted line naming what is in and what is left out (only the words of the parts).
- Sheet "Was in den Bericht kommt": switches Einstellungen (with a hint listing what that
  means), Übersicht und Hinweise, Nährwerte, Alle Einträge, indented "Mit Notizen" (hint:
  notes stay out unless switched on), a hint that the report stays with the person until
  they print or share it, primary "Übernehmen". A GET form, so the result is a normal
  page with the new URL (enhanced navigation keeps scroll and focus).
- Sections that are off are not rendered at all (not hidden by CSS), so neither print nor
  copy-paste includes them.
- Footer line at the end of the report, on screen and on paper: "Erstellt am {date} um
  {time} für {person}, {n} Wochen. Enthält {parts}. {left-out parts} weggelassen." Date
  and time with the language's culture, household time zone (`AudienceResolver`).
- The existing "Selbst erfasst … keine Diagnose" note stays at the top.

### Texts
New keys under `Diary.Report.Parts.*` in de, en, es, gsw-zh, gsw-be (draft wording in the
mock-up). Help: one new question "Wie gebe ich meiner Ärztin oder meinem Arzt mein
Tagebuch?" with the parts, notes off by default, and print or share as PDF.

## Architecture

- Runtime only, read-only; no ingest, no LLM, no network (ADR 0001).
- `Web/Diary/ReportParts.cs` (pure), `DiaryReport.razor` asks it per section; if the page
  grows past the file limit, the tools row and the sheet move into
  `Components/UI/DiaryReportParts.razor`.
- No data store, no schema or contract change, nothing for backup or export.

## Test strategy (29b)

- Unit: `ReportParts.Parse` (missing, unknown words, notes without entries, round trip).
- Page tests: a section that is off is absent from the HTML; notes are absent by default
  and present with `notizen`; footer line names the parts.
- E2E (phone profile): open the report, tap "Inhalt", switch notes on, "Übernehmen": the
  sheet closes, the URL has `notizen`, a seeded note is visible, the footer says it is
  included; add `/tagebuch/bericht` to `e2e/tests/sheets.spec.ts`.
- a11y gate on the report page with the sheet open.

## Risks

- People may expect the old full report: the summary line says what is left out, and the
  defaults only leave out notes and nutrition. The changelog item of 29b says so.
- Print CSS: the sheet must not print (popover is closed when printing; check).

## Acceptance criteria (29b)

- The person can choose the parts; notes are off unless switched on.
- Every printed or saved report ends with the line that names date, person, period and
  parts.
- No new unauthenticated route; `DiaryAccess` unchanged.
- de/en/es/gsw texts, help question, changelog `improved` with a `spot:` on the report.

## Out of scope

- Any link, token or view log for third parties (rejected, ADR 0049).
- Structured export for practice software (the nutrition CSV, wish 12g, is the pattern if
  asked for).
- Anonymising names inside notes.
