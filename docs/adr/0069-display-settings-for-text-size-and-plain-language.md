# 0069. Accessibility for everyone: text size and plain language as device display settings

- Status: accepted
- Date: 2026-12-08

## Context
Wish 45 ([big-directions.md](../plans/big-directions.md#45-accessibility-for-everyone)):
larger text beyond the browser zoom, read-aloud in the cooking mode, and plain-language
versions of the key texts (verdict, "why", disclaimer). The app already has:
- **Display preferences per device** (`Appearance/`): theme and accent are cookies
  (`dao-theme`, `dao-accent`) set by plain links on `/darstellung`; `App.razor` writes them
  onto `<html>` (`data-theme`, `data-accent`), so the first paint is right and nothing flashes.
- **Type scale in `rem`** (`tokens.css`, `--text-xs` to `--text-3xl`; spacing in `rem` too), so
  one root size scales the whole layout.
- **Read-aloud in the cooking mode** (#281, ADR 0043): local voices only, on tap or by voice
  command "vorlesen".
- **UI texts as keys** in `Locales/*.json` for de, en, es, gsw-zh, gsw-be (ADR 0008), resolved by
  `Texts` (`T["Key"]`) with a fallback chain (Swiss German falls back to German).
- **The a11y gate** (`e2e/tests/a11y.spec.ts`): axe on the main pages and their sheets, light
  and dark, phone.

Measured on the demo app at 390 px with the root font size raised (2026-12-08): at 125 % and
150 % every main page fits (one 2 px overflow on the recipe page at 150 %); at 200 % every page
scrolls sideways by 17 px because the five tab bar labels no longer fit, the recipe page by
132 px, and the tab bar grows to 112 px.

## Decision
1. **Text size is a third display preference next to theme and accent**, per device, not per
   person: the phone in the hand is what needs it, and several people share one household
   account. Settings → App → "Darstellung" gets a segmented control "Textgrösse" with
   *Normal*, *Gross* (125 %) and *Sehr gross* (150 %). Cookie `dao-text`, link
   `/darstellung?text=…` like the accent; `App.razor` writes `data-text="large|larger"` on
   `<html>` and `tokens.css` sets the root `font-size` for it. Everything in `rem` follows; no
   page gets its own large-text rules except where the gate finds a break.
2. **The layout holds at 200 %** (WCAG 1.4.4 and 1.4.10): browser zoom on top of *Sehr gross*
   must not scroll sideways at 320 CSS px. Known breaks to fix in 45b: the tab bar shows icons
   with labels underneath that wrap to two lines or shrink to `--text-xs` minimum, then icons
   only with the label as accessible name below a width threshold (container query); the
   recipe page's 132 px overflow is found and fixed. Tap targets stay at least 44 px.
3. **Read-aloud stays in the cooking mode (45c)**: one more choice in the voice menu, "Neue
   Schritte vorlesen" (read each new step aloud when it opens), per device in
   `localStorage` like the voice switch, off by default, same local-voices-only rule as
   ADR 0043. No reader elsewhere: the operating system's screen reader covers the rest, and
   the a11y gate keeps pages readable for it.
4. **Plain language is an overlay on the existing keys, not a sixth language.** A device switch
   "Einfache Sprache" under the same "Darstellung" group (cookie `dao-plain`). `Texts` then
   looks up `Key.Plain` first and falls back to `Key`, so only a defined set of keys needs a
   plain version: the verdict labels and their one-line meanings, the "why" lines
   (`FlagText`), the disclaimer and "So bewerten wir" (`About.Text`), the empty states of
   the recipe list. Plain versions exist in de, en and es; Swiss German falls back to German
   plain (the dialects are already informal). Rules for plain texts go into the glossary
   (`docs/design/`): short sentences, one idea each, the app's own words (traffic light,
   substitute), no numbers without a unit, and the same meaning: a plain disclaimer still
   says that "Green" is no medical promise.
5. **Gate extensions:** `a11y.spec.ts` runs the main pages once more with *Sehr gross* and with
   "Einfache Sprache"; a reflow check opens each main page at 320 px with *Sehr gross* and
   fails on sideways scrolling; a unit test fails when a key of the plain set lacks `.Plain`
   in de, en or es.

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
