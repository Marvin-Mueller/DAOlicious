# Accessibility for everyone: text size and plain language as device display settings

> Feature design, formerly ADR 0069 (2026-12-08). Open stages are in [`ideas.md`](../automation/ideas.md); once the feature is live, this plan is deleted and what lasts moves to `docs/features/`.

## Context
Wish 45 ([big-directions.md](../plans/big-directions.md#45-accessibility-for-everyone)):
larger text beyond the browser zoom, read-aloud in the cooking mode, and plain-language
versions of the key texts (verdict, "why", disclaimer). The app already has:
- **Display preferences per device** (`Appearance/`): theme and accent are cookies
  (`dao-theme`, `dao-accent`) set by plain links on `/appearance`; `App.razor` writes them
  onto `<html>` (`data-theme`, `data-accent`), so the first paint is right and nothing flashes.
- **Type scale in `rem`** (`tokens.css`, the type roles `--type-*`; spacing in `rem` too), so
  one root size scales the whole layout.
- **Read-aloud in the cooking mode** (#281, [features/voice-in-cooking-mode.md](../features/voice-in-cooking-mode.md)): local voices only, on tap or by voice
  command "vorlesen".
- **UI texts as keys** in `Locales/*.json` for de, en, es, gsw-zh, gsw-be (ADR 0008), resolved by
  `Texts` (`T["Key"]`) with a fallback chain (Swiss German falls back to German).
- **The a11y gate** (`e2e/tests/a11y.spec.ts`): axe on the main pages and their sheets, light
  and dark, phone.

Measured on the demo app at 390 px with the root font size raised (2026-12-08): at 125 % and
150 % every main page fits (one 2 px overflow on the recipe page at 150 %); at 200 % every page
scrolls sideways by 17 px because the five tab bar labels no longer fit, the recipe page by
132 px, and the tab bar grows to 112 px.

## Design
1. **Text size is a third display preference next to theme and accent**, per device, not per
   person: the phone in the hand is what needs it, and several people share one household
   account. Settings → App → "Darstellung" gets a segmented control "Textgrösse" with
   *Normal*, *Gross* (125 %) and *Sehr gross* (150 %). Cookie `dao-text`, link
   `/appearance?text=…` like the accent; `App.razor` writes `data-text="large|larger"` on
   `<html>` and `tokens.css` sets the root `font-size` for it. Everything in `rem` follows; no
   page gets its own large-text rules except where the gate finds a break.
2. **The layout holds at 200 %** (WCAG 1.4.4 and 1.4.10): browser zoom on top of *Sehr gross*
   must not scroll sideways at 320 CSS px. Known breaks to fix in 45b: the tab bar shows icons
   with labels underneath that wrap to two lines or shrink to `--text-xs` minimum, then icons
   only with the label as accessible name below a width threshold (container query); the
   recipe page's 132 px overflow is found and fixed. Tap targets stay at least 44 px.
3. **Read-aloud stays in the cooking mode (45c, built)**: one more switch in the cooking bar next
   to the microphone, "Neue Schritte vorlesen" (read each new step aloud when it opens), per
   device in `localStorage` like the voice switch, off by default; it needs only a local voice,
   so it shows on the iPhone too, where the microphone stays hidden; same local-voices-only rule as
   [features/voice-in-cooking-mode.md](../features/voice-in-cooking-mode.md). No reader elsewhere: the operating system's screen reader covers the rest, and
   the a11y gate keeps pages readable for it.
4. **Plain language is an overlay on the existing keys, not a sixth language.** A device switch
   "Einfache Sprache" under the same "Darstellung" group (cookie `dao-plain`). `Texts` then
   looks up `Key.Plain` first and falls back to `Key`, so only a defined set of keys needs a
   plain version: the verdict labels and their one-line meanings, the "why" lines
   (`FlagText`), the substitute sheet and short actions (`SubstituteText`, also in the cooking
   mode), the disclaimer and "So bewerten wir" (`About.Text`), the empty states of
   the recipe list. Plain versions exist in de, en, es and both dialects; Swiss Standard German
   falls back to German plain. Rules for plain texts go into the glossary
   (`docs/design/`): short sentences, one idea each, the app's own words (traffic light,
   substitute), no numbers without a unit, and the same meaning: a plain disclaimer still
   says that "Green" is no medical promise.
5. **Gate extensions:** `a11y.spec.ts` runs the main pages once more with *Sehr gross* and with
   "Einfache Sprache"; a reflow check opens each main page at 320 px with *Sehr gross* and
   fails on sideways scrolling; a unit test fails when a key of the plain set lacks `.Plain`
   in any complete language.

## Consequences
- 45b (large text) is CSS plus one preference; it extends `Appearance/` and the settings row,
  no new page. 45c is a few lines in `cook-voice.js` and one menu entry. 45d is a lookup rule
  in `Texts`, one switch and about 25 plain keys per language.
- Each new key in the plain set must ship its `.Plain` version (the test says so); other keys
  are unaffected.
- Nothing is evaluated differently: plain language changes words, never verdicts or reasons
  (CLAUDE.md, transparency over brevity: the plain "why" still names every flagged line).
- Runtime stays offline and deterministic; no new store, cookies only.

## Rejected alternatives
- **Text size per person (profile):** a person's settings travel to every device that cooks
  for them, but text size belongs to the eyes and the screen at hand; the guest's phone and the
  kitchen tablet differ.
- **Only rely on browser zoom:** it works, but people rarely find it in an installed PWA, and
  without the gate pages break unnoticed (the 200 % measurement above).
- **Plain language as its own locale ("de-plain"):** would need every one of ~1500 keys again
  in five languages, and combine badly with Swiss German.
- **Read-aloud on every page:** duplicates the screen reader and needs its own controls on each
  page; the cooking mode is where hands are busy.

## Design stage plan

From the design stage (Accessibility for everyone: design (wish 45a)).

- Status: design done; 45b (large text), 45c (read aloud) and 45d (plain language, #380) built (2026-12-08)
- Date: 2026-12-08
- Origin: automatic (developer agent), the maintainer's wish 45a; decision in
  [plans/display-settings.md](#design)

### Problem and benefit
People with low vision, older relatives cooking for a household with intolerances, and people
who read German as a second language use the same app. Today they have the browser zoom (hard
to find in an installed PWA), the screen reader and read-aloud in the cooking mode. Larger
text that the layout is built for, and plain versions of the texts that decide what is safe to
eat (verdict, "why", disclaimer), make the core promise usable for them.

### What exists (checked on master, 2026-12-08)
- Theme and accent as device cookies set from Settings → App (`Appearance/`,
  `/appearance`), written onto `<html>` before the first paint.
- Type scale and spacing in `rem` (`tokens.css`).
- Read-aloud in the cooking mode on tap and by voice (#281, [features/voice-in-cooking-mode.md](../features/voice-in-cooking-mode.md)), local voices only.
- UI texts as keys in five locales with a fallback chain (ADR 0008).
- axe gate on the main pages and sheets, light and dark (`e2e/tests/a11y.spec.ts`).

Measured with the root font size raised on the phone (390 px, demo data):

| Root size | Sideways scroll | Tab bar height |
|---|---|---|
| 125 % | none | 70 px |
| 150 % | 2 px on the recipe page only | 84 px |
| 200 % | 17 px on every page (tab bar labels), 132 px on the recipe page | 112 px |

### Fit (developer.md 4b)
1. **Flow:** all settings live in Settings → App next to theme and accent ("Darstellung"); the
   cooking-mode choice lives in the cooking mode's voice menu. No new page, tab or header button.
2. **Concepts:** text size and plain language are device display preferences like theme and
   accent (same cookie and link pattern, same `<html>` attribute). Plain language reuses the
   existing keys with an optional `.Plain` variant instead of a new locale. Read-aloud reuses
   [features/voice-in-cooking-mode.md](../features/voice-in-cooking-mode.md)'s speech code.
3. **Design system:** the scheme picker (theme), a segmented control (text size) and a switch row; the type scale already is
   `rem`. The tab bar gets a documented large-text behaviour (labels wrap, then icons only with
   the label as accessible name) in `docs/design/README.md` when 45b builds it.
4. **Architecture:** `Appearance/` gains `TextSizePreference` and `PlainLanguagePreference`
   (pure parsing like `AccentPreference`), `Texts` gains the `.Plain` lookup; no store, no
   schema, no ingest change; runtime stays offline.

### Design of the stages
- **45b Large text:** `TextSizePreference` (`normal`, `large` 125 %, `larger` 150 %), cookie
  `dao-text`, `/appearance?text=…`, `data-text` on `<html>`, root size in `tokens.css`.
  Segmented control "Textgrösse" under theme and accent. Fix the tab bar (two-line labels, then
  icons only below a container width, labels stay as accessible names) and the recipe page's
  overflow. Gate: a reflow spec opening each main page at 320 px with `larger` and failing on
  sideways scroll; axe on the main pages with `larger`.
  *Built (2026-12-08):* the picker is its own component (`TextSizePicker`), the way back
  (`?text-size=1`) scrolls to it again because the page has just grown. The two display sizes
  (`--size-title-1`, `--size-large-title`) keep their normal pixel size, so a recipe title is not squeezed
  into half-words. The tab bar keeps its labels as long as the longest one fits (`3cqi`) and
  shows icons only below 360 px; list thumbnails keep 56 px, stars shrink to the 44 px floor,
  accent names sit beside their swatch, long words in steps and list titles may break.
  Gate: `e2e/tests/text-size.spec.ts` (17 pages at 320 px with *Sehr gross*, axe on three).
  *Follows iOS (2026-12-22):* without a choice, an iPhone or iPad gets the size that fits its own
  text size setting ([design system](../design/README.md#text-size)); *Normal* is a stored choice since then.
- **45c Read new steps aloud (built):** a switch "Neue Schritte vorlesen" (icon `speaker-steps`)
  next to the cooking mode's microphone, per device (`localStorage`), off by default; reads each step when it opens, stops when
  the mode closes; local voices only ([features/voice-in-cooking-mode.md](../features/voice-in-cooking-mode.md)). E2E with a stubbed `speechSynthesis`.
- **45d Plain language:** switch "Einfache Sprache" (cookie `dao-plain`), `Texts` resolves
  `Key.Plain` first. The plain set (about 25 keys): verdict labels and their one-line meanings,
  `FlagText` "why" lines, `About.Disclaimer`, `About.Text`, the recipe list's empty states.
  Plain versions in de, en, es, gsw-zh and gsw-be; de-CH falls back to German plain. Writing rules go
  into the glossary: one idea per sentence, about twelve words at most, the app's own words,
  same meaning (the disclaimer still says "Green" is no medical promise). Unit test: every key
  of the set has `.Plain` in de, en and es. Help entry and a tour for the switch.
  *As built (#380):* the setting is a segmented control "Texte: Normal / Einfach" like the
  color scheme (a switch row would need a form and a submit in static SSR; links need none).
  The verdict labels (Passt / Mit Anpassung / Passt nicht) keep their fixed wording; their
  one-line meanings get plain versions. The set has 30 keys and is listed in
  `PlainLanguageTests`; writing rules are in `docs/design/README.md`. The extra axe run lives
  in `e2e/tests/plain-language.spec.ts`, a help question replaces the tour (a spot on the
  setting is linked from the news).

### Mock-ups
No new component: the settings rows use the existing segmented control (text size) and the
existing switch row; the effect is the measured scaling above. Screenshots of the current app
at 200 % (tab bar cut off) are in the project files (`a11y-plus/zoom200-*.png`) as the before
picture for 45b.

### Test strategy
Per stage, as listed above: unit tests for the preference parsing and the `.Plain` lookup with
fallback, E2E for the setting taps (phone), the reflow spec, axe runs with the new settings.

### Risks
- Plain texts drifting in meaning from the normal ones: the reviewer compares each pair; the
  disclaimer's plain version keeps "no medical promise".
- Large text making long German words overflow chips and buttons: the reflow spec catches it;
  `overflow-wrap: anywhere` where a label must break.

### Acceptance criteria (for the design)
- [plans/display-settings.md](#design) decides where each part lives and how it is stored, with rejected alternatives.
- Stages 45b to 45d are each buildable on their own, with tests named.

### Out of scope
- Per-person display settings, a reader outside the cooking mode, sign language, dyslexia fonts.
