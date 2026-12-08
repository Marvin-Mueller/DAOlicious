# Plan: share the kitchen card (wish 14b·)

Status: built · Date: 2026-12-08 · Origin: automatic (developer agent), Marvin's wish 14b·
(the rest of wish 14b after #231, ideas from the coherence check)

## Problem and benefit

The kitchen card (`/auswaerts`, ADR 0033) had four loose buttons under the card: "Show full
screen", "Share to an app", "Copy text" and the printer icon. On a phone they wrapped, so the
printer ended up alone on its own line, and the card could only leave the phone as plain
text, which a waiter cannot glance at in a chat. Whoever eats out abroad also had to pick
the restaurant's language again on every visit.

Now: "Show full screen" and one "Share card" button. The share sheet offers the card as an
image (drawn from the card itself, for a chat or the photo roll, readable without the app),
as text to an app, as copied text and on paper. The chosen card language is remembered on
this device.

## Alternatives considered

- **Server-rendered PNG** (an endpoint that draws the card): would need an imaging library on
  the server and its fonts; the browser already has the card, its fonts and theme. Rejected.
- **Remember the language in localStorage and redirect in script**: a visible reload and no
  effect offline on the first paint. A preference cookie read by the page (as the UI
  language) gives the right card on the first render. Chosen.
- **Keep separate buttons, only smaller**: does not fix the wrapping in long languages and
  adds a fifth button for the image. Rejected.

## Fit

1. **Flow and navigation:** stays on the card page, right under the card, where the old
   buttons were. No new page, tab or header button.
2. **Concepts:** the same share pattern as the shopping list and the recipe page (a sheet
   with `[data-share-from]` share and copy via `js/app.js`); print reuses `js/print.js`.
   The remembered language is one more preference cookie (`PreferenceCookie`), like the UI
   language and the theme; no new store.
3. **Design system:** existing `sheet share-sheet`, `sheet__actions`, buttons and the copy
   status line. One new icon (`image`) in `Icon.razor`, the only place for icons.
4. **Code architecture:** the sheet is its own component (`Components/UI/KitchenCardShare.razor`,
   ADR 0023 hotspot rule), the language memory a small helper next to the card code
   (`EatingOut/CardLanguageMemory.cs`), the image a script of its own (`js/card-image.js`).
   Runtime only, no ingest, no network.

## Design

- `EatingOutPage.razor`: actions row = full screen + `<KitchenCardShare>`; the text field
  moves into the sheet (it stays the no-script fallback). The page asks
  `CardLanguageMemory.Choose` for the language: a known `?sprache=` wins and is remembered
  (cookie `dao-card-lang`, HttpOnly, 400 days), else the remembered one, else the UI language
  (unchanged `AllergyCardTemplates.Pick`).
- `js/card-image.js`: on opening the sheet it draws the card's visible text (title, intro,
  headings, lines, thanks, note) on a 1080 px wide canvas in the card's own fonts and colours
  (light or dark as seen), wraps lines (a lone French "?" stays with its word) and keeps the
  PNG ready, because Safari refuses a share that comes after waiting. The tap shares the file
  (`navigator.canShare({ files })`) or, where files cannot be shared (desktop), saves
  `kitchen-card-<lang>.png`.
- `js/print.js`: a print button inside an open sheet closes the sheet first.

## Test strategy

- Unit (`EatingOutTests`): the sheet's markup (image button with file name, share title,
  print), language remembered via cookie, unknown languages neither remembered nor used.
- E2E (`eating-out.spec.ts`, phone): actions on one row, sheet opens, image download with the
  right name and real content, sheet closes, the card opens in the remembered language.
  `/auswaerts` joins the generic sheet guard (`sheets.spec.ts`). a11y spec covers the page.

## Risks

- Canvas text uses the web fonts already loaded by the page; if a font is still loading the
  image falls back to the system font (still readable).
- A remembered language on a shared device: the chips show it and change it in one tap.

## Acceptance criteria

- On a 390 px phone the two actions sit on one row; nothing wraps alone.
- "Share card" opens one sheet with image, text (where the browser can share), copy and print.
- The image shows the whole card in the restaurant's language.
- After choosing French once, `/auswaerts` opens in French on this device.

## Out of scope

- A QR code or link to the card (no public links, wish 17e territory).
- Remembering the language per person or across devices.
