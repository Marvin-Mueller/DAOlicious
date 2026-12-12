# Look and feel: motion, glass, softer shapes (wishes 49a to 50)

- Status: 49a to 49e, 49g to 49i and 49k done; 49f, 49j, 49l and 50 open
- Date: 2026-12-10, automatic (developer run), origin: Marvin's wishes 49a to 49l
- Decision: [ADR 0077](../adr/0077-page-transitions-and-glass.md); rules in the
  [design README](../design/README.md) ("Motion", "Glass", "Corners and depth")

## Problem and benefit

DAOlicious works and reads well, but moves like a website: pages swap in place, bars are
solid, corners come in three unrelated sizes. Marvin likes recipe apps whose pages slide
like a native app, whose bars are translucent and whose controls are soft and round. The
goal is not a copy of any app: each stage aims for the coolest and most practical version
for our own flows (principle 2), inside our own design system (Fraunces and Hanken
Grotesk, warm surfaces, one accent, the traffic light as the only loud colour).

## Fit

- **Flow and navigation:** nothing new to find. Every stage changes how existing pages
  look and move. The one structural change in navigation is 49b: on detail pages back
  becomes one round glass button top left and the main tabs give way to the page's own
  dock (49e); the tabs stay on the five places.
- **Concepts:** no new term, store or setting. Motion and transparency follow the
  system settings (reduced motion, reduced transparency); no in-app switch, the
  display settings (45b) stay as they are.
- **Design system:** this stage extends it first (Motion, Glass, Corners and depth,
  tokens `--glass-*`, `--dur-page`, `--nav-wait`); every later stage only applies it and
  adds its building block to `/design`.
- **Code architecture:** one progressive script over Blazor's public navigation events
  (ADR 0077), CSS in its own files (`css/page-motion.css`, `css/glass.css`); no change to
  the server, the data or the runtime rating path.

## Spike: page transitions over enhanced navigation (2026-12-10)

Setup: the web app with demo data, headless Chromium (Playwright) at 390 × 844, touch.
A prototype script, injected only in the test, started `document.startViewTransition` on
`enhancednavigationstart` and resolved its update on `enhancedload`, racing a 250 ms
timeout; on timeout it called `skipTransition()`. Flow: recipe list → first recipe → back,
three times, every frame recorded through the DevTools screencast.

| Run | Result |
|---|---|
| Plain (today) | patched in place, 1 navigation entry (no reload) |
| Transition, root cross-fade | no blank frame, but the whole page cross-fades and text ghosts for ~200 ms: rejected |
| Transition, named regions | `topbar` and `tabbar` named and still, `main` slides opaque (in from the right, out to the left; reversed on back); 116 frames, **0 blank or uniform frames**, 0 console errors, update callback 15 to 45 ms, whole move ~300 ms, still 1 navigation entry |
| Same, 600 ms server delay (service worker off) | forward moves hit the 250 ms budget, were skipped, the page appeared plainly when it arrived; back moves (cached by the service worker) animated |

Findings for 49d:
- The update must not freeze the screen for long: the race with `--nav-wait` is required.
- The offline service worker answers many navigations from cache within ~30 ms, so most
  moves animate even on a slow network.
- Styles injected into `<head>` at runtime are dropped by the next enhanced patch; the
  transition CSS must live in a normal stylesheet (`PageAssets`).
- Not covered: WebKit could not run in the cloud. Safari has same-document view
  transitions from 18 and transition types (`:active-view-transition-type`) from 18.2.
  49d needs a check on the installed iPhone PWA (iPhone mirroring through Marvin's Mac,
  see the app-review route) before approval; without support the app behaves as today.

### Which move, decided from the navigation (49d)

| From → to | Move |
|---|---|
| `popstate` (back button, swipe back) | back |
| same path, other query or form post | none (the same page updates) |
| a link in the tab bar or top navigation (`.tabbar`, `.topnav`): a place, not a step deeper | none |
| more path segments than before, or the same depth to a non-tab page | forward |
| fewer path segments | back |
| cooking mode, a sheet | rise from below (own `view-transition-name`) |

Built in 49d: the move travels as the view transition's type, because Blazor's patch rewrites
the attributes of `<html>` (a first attempt with `html[data-move]` lost the move mid-way and
fell back to the browser's cross-fade). Leaving the cooking mode is a "sink" (the reverse of
"rise"), whatever the depth. Sheets need no view transition: they rise with `@starting-style`
and close through their own transition, so they also work where page moves are off.

## Stages

| Stage | Slug | What | Depends on | State |
|---|---|---|---|---|
| 49a | `look-feel-fit` | ADR 0077, design README (Motion, Glass, Corners and depth), tokens, this plan, spike | | done |
| 49b | `glass-bars` | top bar and tab bar in glass with content underneath; round glass buttons on photos; one round back button on detail pages; active tab as a soft pill | 49a | done (#511) |
| 49c | `recipe-photo-hero` | full-bleed photo at the top of the recipe page, fading into the page under the glass bar; tinted with the photo's colour before it is painted (`recipe_image_tones`, schema 15); a drawing without a photo | 49a, 49b | done |
| 49d | `page-motion` | `js/page-motion.js` + `css/page-motion.css`: the moves above, thumbnail grows into the photo, sheets and cooking mode rise and swipe down; E2E test | 49a | done |
| 49e | `recipe-section-dock` | floating dock on the recipe page to jump between sections, instead of the tabs there (`RecipeSectionDock`, phones only) | 49a, 49b | done |
| 49f | `calm-recipe-details` | amounts in their own column, step progress, swipe between steps, timer ring | | open |
| 49g | `soft-shapes` | the corner system and depth steps applied to every page in one pass; tokens and `/design` | 49a | done |
| 49h | `photo-shelves` | shelves with photos at the top of the recipe list (fits today, quick, in season, cooked lately; `ShelfPicker`), categories as photo tiles, shimmer in the photo's colour while loading | 49a, 49c | done |
| 49i | `recipe-more-sheet` | rarer actions behind a ⋯ sheet | 49a, 49b | done |
| 49j | `calm-loading` | skeletons and image fade instead of jumps | 49a | open |
| 49k | `filter-sheet-counts` | filter sheet with live counts, active filters and order above the list, search row slides away ([features/filter-counts.md](../features/filter-counts.md)) | 49a | done |
| 49l | `settings-as-sheets` | profile and settings in one sheet pattern ([plans/settings-as-sheets.md](settings-as-sheets.md)) | 49a, 49g | stage 1 done |
| 50 | `similar-that-fits` | similar recipes that fit, as a shelf | 49h | open |

## Tests (per stage)

- Every stage: phone screenshots light and dark, `/design` shows the new building block,
  contrast measured where glass or a new surface carries text.
- 49d: a Playwright test on the phone profile that follows list → recipe → back and
  asserts no full reload, no console error, focus and scroll kept, and that with
  `reducedMotion: 'reduce'` no transition starts; a second run with a delayed route
  asserts the move is skipped and the page still arrives.
- 49b and later: the existing `sheets.spec.ts`, `text-size.spec.ts` and a11y gates stay
  green; glass checked with reduced transparency.

## Risks

- **Flicker on iOS.** Mitigated by named regions, opaque pages, the wait budget and the
  iPhone check in 49d; if it flickers there, 49d ships with transitions off on WebKit.
- **Blazor upgrade changes the event order.** The 49d E2E test fails loudly.
- **Glass over busy photos.** The tint alone meets AA; verdict text never on glass.
- **A big visual pass (49g) conflicts with parallel UI PRs.** Build it in one go, early,
  and merge `master` right before the review.

## Out of scope

- Copying any other app's brand, colours, assets or layouts.
- An in-app switch for motion or glass (the system settings decide).
- Native app transitions (18c onward use their platform's own).
