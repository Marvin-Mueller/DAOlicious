# FODMAP phases (plan)

Status: built · Date: 2026-12-08 · Origin: automatic (Marvin's wish 8b, stacked on `fodmap-groups` #194)

## Problem and benefit

Low FODMAP is not a diet to keep: published guidance (Monash University, King's College
London, NHS leaflets) describes three steps: avoid all six groups for 2 to 6 weeks,
reintroduce one group at a time (about 3 days with rising amounts, then a break), and eat
by the personal result. Until now the app could tick "low FODMAP" (#194) but offered no way
through the steps, so people kept avoiding groups they tolerate.

## Alternatives considered

- **A second "FODMAP programme" page or settings section.** Rejected: the diary already has
  elimination diet phases (ADR 0025, stage 4); a second kind of phase is exactly what the fit
  rule forbids.
- **A separate list of test results per person.** Rejected: the result of a group *is* the
  setting (avoid the trait or not). Storing it twice would drift.
- **Results computed automatically from complaints.** Rejected: counting is shown, the
  decision stays with the person and their dietitian (no diagnosis, ADR 0025 rule 5).

## Fit

- **Flow:** lives where the histamine elimination diet already lives, the phase card on
  `/tagebuch`. The collapsed offer gets a second, shorter block "Low FODMAP for irritable
  bowel" with its own start button; no new page, tab or settings section.
- **Concepts reused:** the same three `DietPhase` values with a new `EliminationDiet` tag on
  the phase entry; the same test-meal marker (`IsTest`) with the tested group as an extra
  field; the six groups are the existing traits plus the lactose switch; the "low FODMAP"
  shortcut from #194 is what the start applies.
- **Design system:** existing card, hint list, buttons and pill styles (same pill as the
  diary's "Test" badge); one small stylesheet `css/diary-fodmap.css` for the group rows.
- **Architecture:** pure domain (`FodmapPhases`: settings in, settings out; counting from
  entries), endpoints only parse and store, the page renders. Runtime only reads stored
  entries and settings, no knowledge base, no network.

## Design

- Domain: `EliminationDiet` (Histamine default, LowFodmap) on `DiaryEntry` and
  `CurrentPhase`; `FodmapGroup` (six groups) and `TestGroup` on test meals; `FodmapPhases`
  with `Groups`, `AvoidAll`, `WithResult`, `Avoids`, `Results`.
- Store: entries keep `diet` and `testGroup` as names (JSON string enums); older entries
  read as histamine and no group. `DiaryStore` drops a group on non-test or non-meal entries.
- Web: `/tagebuch/phase` takes `diet`; starting low FODMAP avoidance saves `AvoidAll` into the
  person. New `/tagebuch/fodmap-ergebnis` (group, tolerated) saves `WithResult`. The meal sheet
  in the low FODMAP test phase shows "Which group are you testing?" instead of the switch.
  The card lists the six groups in the testing and personalising phases (component
  `DiaryFodmapGroups.razor`); the doctor report lists tested groups with their result.

## Test strategy

Domain unit tests (`FodmapPhasesTests`), endpoint tests (`DiaryFodmapTests`), Playwright
`diary.spec.ts` (start, test a group via the sheet, tap "Tolerated", end) on phone and
desktop; a11y spec already covers `/tagebuch`.

## Risks

- Ticking the groups at start changes the person's settings: said in the intro text before
  the button; every result can be undone with "Avoid again".
- Ending the diet keeps the settings as they are (on purpose: they are the result).

## Acceptance criteria

- Low FODMAP can be started, moved through the phases and ended from the diary.
- A test meal can name its group; the card counts tests and complaints per group.
- "Tolerated" and "Avoid again" change exactly that group in the settings.

## Out of scope

Dose steps per group (wish 8c, `fodmap-dose`), reminders for the test days, automatic
suggestions which group to test next.
