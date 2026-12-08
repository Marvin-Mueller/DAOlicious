# Accessibility for everyone: design (wish 45a)

- Status: design done (docs only), stages 45b to 45d follow
- Date: 2026-12-08
- Origin: automatic (developer agent), Marvin's wish 45a; decision in
  [ADR 0069](../adr/0069-display-settings-for-text-size-and-plain-language.md)

## Problem and benefit
People with low vision, older relatives cooking for a household with intolerances, and people
who read German as a second language use the same app. Today they have the browser zoom (hard
to find in an installed PWA), the screen reader and read-aloud in the cooking mode. Larger
text that the layout is built for, and plain versions of the texts that decide what is safe to
eat (verdict, "why", disclaimer), make the core promise usable for them.

## What exists (checked on master, 2026-12-08)
- Theme and accent as device cookies set from Settings → App (`Appearance/`,
  `/darstellung`), written onto `<html>` before the first paint.
- Type scale and spacing in `rem` (`tokens.css`).
- Read-aloud in the cooking mode on tap and by voice (#281, ADR 0043), local voices only.
- UI texts as keys in five locales with a fallback chain (ADR 0008).
- axe gate on the main pages and sheets, light and dark (`e2e/tests/a11y.spec.ts`).

Measured with the root font size raised on the phone (390 px, demo data):

| Root size | Sideways scroll | Tab bar height |
|---|---|---|
| 125 % | none | 70 px |
| 150 % | 2 px on the recipe page only | 84 px |
| 200 % | 17 px on every page (tab bar labels), 132 px on the recipe page | 112 px |

## Fit (developer.md 4b)
1. **Flow:** all settings live in Settings → App next to theme and accent ("Darstellung"); the
   cooking-mode choice lives in the cooking mode's voice menu. No new page, tab or header button.
2. **Concepts:** text size and plain language are device display preferences like theme and
   accent (same cookie and link pattern, same `<html>` attribute). Plain language reuses the
   existing keys with an optional `.Plain` variant instead of a new locale. Read-aloud reuses
   ADR 0043's speech code.
3. **Design system:** the segmented control (theme) and a switch row; the type scale already is
   `rem`. The tab bar gets a documented large-text behaviour (labels wrap, then icons only with
   the label as accessible name) in `docs/design/README.md` when 45b builds it.
4. **Architecture:** `Appearance/` gains `TextSizePreference` and `PlainLanguagePreference`
   (pure parsing like `AccentPreference`), `Texts` gains the `.Plain` lookup; no store, no
   schema, no ingest change; runtime stays offline.

## Design of the stages
- **45b Large text:** `TextSizePreference` (`normal`, `large` 125 %, `larger` 150 %), cookie
  `dao-text`, `/darstellung?text=…`, `data-text` on `<html>`, root size in `tokens.css`.
  Segmented control "Textgrösse" under theme and accent. Fix the tab bar (two-line labels, then
  icons only below a container width, labels stay as accessible names) and the recipe page's
  overflow. Gate: a reflow spec opening each main page at 320 px with `larger` and failing on
  sideways scroll; axe on the main pages with `larger`.
- **45c Read new steps aloud:** a choice "Neue Schritte vorlesen" in the cooking mode's voice
  menu, per device (`localStorage`), off by default; reads each step when it opens, stops when
  the mode closes; local voices only (ADR 0043). E2E with a stubbed `speechSynthesis`.
- **45d Plain language:** switch "Einfache Sprache" (cookie `dao-plain`), `Texts` resolves
  `Key.Plain` first. The plain set (about 25 keys): verdict labels and their one-line meanings,
  `FlagText` "why" lines, `About.Disclaimer`, `About.Text`, the recipe list's empty states.
  Plain versions in de, en, es; gsw-zh and gsw-be fall back to German plain. Writing rules go
  into the glossary: one idea per sentence, about twelve words at most, the app's own words,
  same meaning (the disclaimer still says "Green" is no medical promise). Unit test: every key
  of the set has `.Plain` in de, en and es. Help entry and a tour for the switch.

## Mock-ups
No new component: the settings rows use the existing segmented control (theme) and the
existing switch row; the effect is the measured scaling above. Screenshots of the current app
at 200 % (tab bar cut off) are in the project files (`a11y-plus/zoom200-*.png`) as the before
picture for 45b.

## Test strategy
Per stage, as listed above: unit tests for the preference parsing and the `.Plain` lookup with
fallback, E2E for the setting taps (phone), the reflow spec, axe runs with the new settings.

## Risks
- Plain texts drifting in meaning from the normal ones: the reviewer compares each pair; the
  disclaimer's plain version keeps "no medical promise".
- Large text making long German words overflow chips and buttons: the reflow spec catches it;
  `overflow-wrap: anywhere` where a label must break.

## Acceptance criteria (for the design)
- ADR 0069 decides where each part lives and how it is stored, with rejected alternatives.
- Stages 45b to 45d are each buildable on their own, with tests named.

## Out of scope
- Per-person display settings, a reader outside the cooking mode, sign language, dyslexia fonts.
