# Disclaimer once on the first visit, info icon at the traffic light

Status: implemented · Date: 2026-12-07 · Origin: automatic (backlog `disclaimer-once`, PR #40)

## Problem and benefit

"No medical promise: test your own threshold" only sat in the settings ("How we rate").
Now that the code is public and more people use the app, everyone should see it once,
without it nagging on every page (principles: "disclaimer once + info icon", notes stay
subtle).

## Alternatives considered

- **Banner on every page / footer line**: rejected, principles say notes are subtle and
  not on every page.
- **Modal dialog on the first visit**: rejected, blocks the first impression and needs JS.
- **localStorage instead of a cookie**: rejected, the card would pop in after load; the
  cookie is read during server rendering like the "What's new" card (no layout shift).
- **Merge into the tour offer**: rejected, the tour offer can be switched off in the
  settings, the note must show regardless.

## Design

- `News/DisclaimerPreference.cs`: cookie `dao-hinweis=ok` (HttpOnly, 400 days) and the
  GET endpoint `/hinweis/verstanden?returnUrl=…` (same pattern as `/neuigkeiten/gesehen`,
  works without JS, safe local redirect).
- `Components/UI/DisclaimerHint.razor`: quiet card in the look of `NewsHint` (title
  "Good to know", the existing `About.Disclaimer` text, buttons "Got it" and
  "How we rate"). Shown on the recipe list and above the traffic light on the recipe page
  (a first visit may start from a shared recipe link).
- `NewsHint` waits until the note is confirmed: one card at a time on the first visit.
- The info icon: the recipe page already links "How we rate" with an info icon next to the
  traffic light to the settings section with the disclaimer; nothing new needed there.
- Texts: two new keys (`Disclaimer.Title`, `Disclaimer.Ok`) in all five locales.

## Architecture

Web project only (UI + a cookie endpoint next to the news endpoints). No domain, data or
ingest change; runtime stays read-only and without network.

## Tests

- `DisclaimerTests`: card on the first visit (list and recipe page), no tour offer
  before it, gone with the cookie, the tour offer follows, endpoint sets the cookie and
  rejects foreign return URLs.
- `NewsTests` send the cookie where they test the "What's new" card.
- E2E first-visit flow: note first, then the tour; check-ui interaction path
  "Disclaimer got it" (no full reload, CLS 0).

## Risks

Every browser sees one more card once. Low.

## Acceptance criteria

- First visit: the note shows on the list and recipe page, "Got it" hides it for good.
- Afterwards it is reachable via "How we rate" next to the traffic light.
- No layout shift, no reload, light and dark readable.

## Out of scope

A note per person or account (the note is per browser), a public legal page.
