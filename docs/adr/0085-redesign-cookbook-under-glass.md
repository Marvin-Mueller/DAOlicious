# 0085. Redesign "cookbook under glass": two layers, platform CSS first, three small libraries

- Status: accepted; in the native app the control layer of point 1 is native
  ([ADR 0088](0088-native-frame-around-shared-content.md))
- Date: 2026-12-19
- Extends: [ADR 0077](0077-page-transitions-and-glass.md) (page transitions, glass tokens)
- Keeps: [ADR 0084](0084-native-app-screens-with-blazor-hybrid.md) (one UI for web and app)

How it works: [docs/features/redesign.md](../features/redesign.md).

## Context
On 2026-12-19 the maintainer chose a new look for the whole app after comparing directions on a
design canvas and clicking through a phone prototype: direction A, "cookbook under glass"
(warm paper, serif headings, photo-first cards), with the full-bleed recipe photo of
direction C and the food-label table of direction D for facts. He set three conditions:
an Apple-style liquid-glass feel, **as little own code as possible** (platform CSS and
finished libraries before anything hand-made), and the **same look on every platform**,
the web included (Blazor Hybrid app and PWA render the same components, ADR 0084).

The prototype is vanilla JS that owns its whole DOM. The real app renders statically on
the server with Blazor's enhanced navigation (ADR 0077), so the prototype's code cannot be
copied; its look and motion must be rebuilt on the app's model.

## Decision
1. **Two layers.** Content (cards, lists, text, photos) is opaque paper. Glass is only the
   floating control layer: tab bar, round buttons, sheets, menus, toasts, the timer and
   the recipe page's dock. Top bars are not glass slabs: they use a scroll edge effect
   (progressive blur and a fade to the page colour through a mask) under a large title
   that collapses into a compact bar.
   Only toasts with an action are glass; a plain message stays opaque in its notice colour.
2. **Platform CSS first.** Tokens, glass, sheets (`<dialog>`, `popover`, anchor positioning
   where supported), scroll-driven effects (`animation-timeline: scroll()`), view
   transitions (ADR 0077) and `linear()` spring easings are plain CSS. A new effect needs a
   reason in the plan why CSS cannot do it before it gets script.
3. **Three libraries, each for one thing CSS cannot do**, vendored under
   `wwwroot/lib/<name>/` with licence and an entry in `THIRD_PARTY_NOTICES.md`, loaded
   only on the pages that need them, no build step and no npm at runtime:
   - **Motion** (MIT): gestures that need velocity, i.e. the interactive swipe back and
     sheet drag with a spring that keeps the finger's speed.
   - **dotLottie web player** (MIT): the few drawn animations (empty states, the quiet
     easter eggs). Assets are our own `.lottie` files; no account-bound tool.
   - **SortableJS** (MIT): reordering by drag (a market's walking order, the rows of the recipe form), with the
     existing forms as the fallback without script.
   Every effect keeps working, or degrades to today's behaviour, without the library.
   Status 2026-12-23: only SortableJS was needed; Motion and the dotLottie player were not
   added, because CSS and small scripts cover the swipe back and the drawings.
4. **Neutral controls, loud verdicts.** Buttons are ink (primary) or paper (secondary),
   chosen chips ink; the accent colour marks only small cues (links, switches, checks)
   and, where a screen is about one action, that action. The traffic
   light stays the only loud colour and never sits directly on glass (ADR 0077 point 3).
5. **Contrast stays a token rule.** The glass tint may drop below ADR 0077's 88 % only for
   surfaces that carry nothing but `--color-text` and icons, and only to the value that
   still keeps AA for them over the worst backdrop; surfaces with secondary text, accent
   text or reading text keep the 88 % tint. `prefers-reduced-transparency` still turns all
   glass solid, `prefers-reduced-motion` turns moves into short cross-fades.
6. **One stylesheet for both apps.** The redesign changes `DAOlicious.Web/wwwroot/css`
   only; the Blazor Hybrid app links those files (ADR 0084 point 4). Markup changes go
   into shared components in `DAOlicious.UI` where the page has already moved there.

## Consequences
- The app looks and moves like the prototype without a second navigation model: every
  screen stays a server-rendered Razor page, motion is a progressive layer.
- One new client dependency to keep up to date, SortableJS (see the status under point 3;
  Dependabot cannot see vendored files:
  [features/redesign.md](../features/redesign.md#keeping-it-up-to-date) says how to update it).
- WebKit cannot refract a live page, so the glass has no lens distortion on any platform;
  the liquid feel comes from tint, blur, a lit rim, a sheen and springy motion.
- Interactive swipe back exists only where the browser does not already own the edge
  gesture (the installed PWA and the app; Safari tabs keep their own).

## Rejected alternatives
- **UI kits** (Framework7, Ionic, Konsta, MudBlazor): they bring their own router or DOM
  and a look of their own; both clash with enhanced navigation and the chosen design.
- **Refraction libraries** (glassy-liquid, simple-liquid-glass, WebGL lenses): only frost
  on iPhone, so the look would differ per platform.
- **three.js for the 3D enzyme easter egg**: pure CSS 3D is enough for one small object.
- **Porting the prototype's script**: it owns the DOM and its own stack of screens, which
  the server-rendered pages cannot share.
