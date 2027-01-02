# Text size, plain language and reading aloud

Live since 2026-12-08 (wish 45). Formerly ADR 0069; code comments name the points below. All three are
settings of the device, not of a person: eyes and screen belong together, and several people share one
household.

1. **Text size** (`TextSizePreference`, cookie `dao-text`, `data-text` on `<html>`): Normal, Gross
   (125 %), Sehr gross (150 %) under Settings → Darstellung, on an iPhone also Automatisch. Every size
   is in `rem`, so the root size scales the page. How it maps the iOS setting: [design
   README](../design/README.md#text-size).
2. **The layout holds**: no page scrolls sideways at 320 px with Sehr gross
   (`e2e/tests/text-size.spec.ts`). The tab bar keeps its labels while the longest one fits and then
   shows icons only; the two display sizes keep their normal size, so a recipe title is not cut into
   half words.
3. **Read new steps aloud** is a switch in the cooking mode
   ([voice-in-cooking-mode.md](voice-in-cooking-mode.md)). Nowhere else: the system's screen reader
   covers the rest.
4. **Plain language is a layer over the existing texts, not another language**
   (`PlainLanguagePreference`, cookie `dao-plain`). `Texts` looks for `Key.Plain` first. Only what
   decides about safe eating has a plain version: the meaning of the verdicts, the "why" lines,
   substitutes, the disclaimer and the empty states. `PlainLanguageTests` lists the keys and fails when
   one is missing in a language. A plain text keeps the meaning: "Passt" stays no medical promise.
   Writing rules: [design README](../design/README.md).

## Rejected

- Text size per person: a person's settings travel to every device that cooks for them.
- Only the browser's zoom: hard to find in an installed app, and pages broke unnoticed.
- Plain language as its own locale: every key again in every language.
- Reading aloud on every page: doubles the screen reader.
