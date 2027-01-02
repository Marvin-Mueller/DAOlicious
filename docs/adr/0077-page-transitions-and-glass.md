# 0077. Page transitions on top of enhanced navigation, glass as a token layer

- Status: accepted
- Date: 2026-12-10

## Context
The maintainer wants the app to feel more like a native phone app: pages that move with the
person (forward, back, a sheet rising), translucent bars with content scrolling visibly
underneath, softer shapes (wishes 49a to 49l; how it is built: [design README](../design/README.md), "Motion" and "Glass").
Until now the design system forbade animated page changes, because Blazor's enhanced
navigation patches the page in place and a fade there read as flicker (design README,
decision 11). Blazor (.NET 11) offers no hook around its DOM patch: it fires
`enhancednavigationstart` when a link or form is followed and `enhancedload` right after
the patch, nothing in between. Cross-document view transitions would need full page
loads, which brings back the reloads decision 11 removed.

A spike on 2026-12-10 (headless Chromium, phone size, demo data)
wrapped enhanced navigation in a same-document view transition and recorded every frame:
no blank or half-painted frame, no console error, the update callback took 15 to 45 ms
locally and the whole transition about 300 ms. A cross-fade of the whole page ghosted
text; naming the bars and the main area and sliding the main area opaque did not.

## Decision
1. **Page transitions are a progressive layer over enhanced navigation, not a new router.**
   One script starts `document.startViewTransition` on `enhancednavigationstart` and
   resolves its update on `enhancedload`. If the page is not there within the wait budget
   (`--nav-wait`, 500 ms; 250 ms until 2026-12-11, when live pages took 230-420 ms and
   most moves were skipped), the update resolves anyway and the transition is skipped, so a
   slow network never freezes the screen; the patch then lands as it does today. Without
   `startViewTransition` (or with `prefers-reduced-motion`) nothing changes.
2. **The kind of move comes from the navigation, deterministically:** deeper path =
   forward, `popstate` or a shallower path = back, a tab-bar place to another = none,
   same path (filters, GET forms, in-place updates) = none. Bars carry their own
   `view-transition-name`, so they stay still while only the page moves. Only `transform`
   and `opacity`, durations from tokens.
3. **Glass is a token layer** (`--glass-bg`, `--glass-filter`, `--glass-line`): one tint
   that alone already meets AA for every text and accent colour over the worst backdrop
   (pure black in light, pure white in dark), so a browser without `backdrop-filter`
   needs no special case. `prefers-reduced-transparency` turns it into the solid surface.
   Verdict text never sits on glass.

## Consequences
- The app keeps one navigation model (server-rendered pages, enhanced navigation); motion
  can be switched off in one place and never blocks a page.
- The script depends on the order of two public Blazor events; a Blazor upgrade that
  changes it shows up in the E2E test for transitions (stage 49d).
- Safari supports same-document view transitions from 18 and transition types from 18.2;
  older iPhones get today's behaviour. The spike could not run WebKit in the cloud: 49d
  must be checked on the installed iPhone PWA before its PR is approved.

## Rejected alternatives
- Cross-document view transitions with enhanced navigation turned off: full reloads on
  every tap, scroll and focus resets, the flicker decision 11 fixed.
- A client-side router or interactive render mode for navigation: a second navigation
  model and a server circuit per person for an effect.
- Patching Blazor's internal DOM merge to get a hook before it: breaks silently on updates.
- Fade-in of the new content after `enhancedload` (no snapshot of the old page): reads as
  flicker, exactly what decision 11 forbade.
