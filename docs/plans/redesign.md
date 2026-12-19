# Redesign "cookbook under glass" (direction A)

- Status: R1 and R2 done; R3 to R10 open
- Date: 2026-12-19, origin: Marvin chose direction A on the design canvas and approved
  building it into the app the same day
- Decision: [ADR 0085](../adr/0085-redesign-cookbook-under-glass.md); extends
  [ADR 0077](../adr/0077-page-transitions-and-glass.md), keeps
  [ADR 0084](../adr/0084-native-app-screens-with-blazor-hybrid.md)
- Replaces the open stages of [look-and-feel](look-and-feel.md) (49f, 49j, 49l, 50): each
  is folded into a stage below and its row there points here once that stage starts.

## Problem and benefit

The app works, reads well and already moves (wishes 49a to 49k), but it still looks like
many single decisions: glass slabs as top bars, accent-coloured buttons that compete with
the traffic light, cards of mixed shapes. Marvin compared four directions and chose one
coherent look, then clicked through all of it in a phone prototype and corrected texts,
glass, motion and edge cases. This plan carries that design into the real app, for the
web, the installed PWA and the Blazor Hybrid app at once (one stylesheet, ADR 0084).

## Sources (the design is decided; these are the reference, not new input)

- Prototype "DAOlicious Prototyp (Design A)", every screen clickable with motion, phone,
  tablet and desktop. Its source is outside the repo (single-file vanilla JS).
- Design canvas "DAOlicious Design-Richtungen", page "A ausgearbeitet": eleven screens,
  light and dark.
- Marvin's decisions of 2026-12-19, summarised under "Design" below. Where the prototype
  and this plan differ, this plan wins; the "hidden extras" list in the prototype's help
  page exists only in the prototype.

## Alternatives considered

- **Evolving the current look page by page** (the earlier recommendation): rejected by
  Marvin's choice of one coherent direction; it would keep the mixed details.
- **Directions B (expressive market) and C (dark immersive kitchen) as a whole**: not
  chosen; only C's full-bleed recipe photo and D's label table were taken over.
- **A UI kit or a refraction library**: see ADR 0085.

## Fit

1. **Flow and navigation:** no new place. The five tabs stay (Rezepte, Woche, Einkauf,
   Auswärts, Tagebuch); settings and household stay behind the round button top right,
   which now shows the person's photo or initials. Sub-pages get a compact bar with an
   always-visible back button; main places get a large title that collapses on scroll.
   On wide screens (from 700 px) the tab bar becomes a glass sidebar; from 1024 px the
   recipe page splits into photo left and text right.
2. **Concepts:** no new term or store, with one exception: a profile photo per person
   (stage R8) is an optional field on the existing person record plus an image file next
   to the household stores, the same way own recipe photos are kept. Texts change only
   where Marvin decided it (below).
3. **Design system:** extended first (R2): tokens, glass layer, scroll edge, button kinds,
   label table, spring easings, all in `docs/design/README.md` and on `/design`. Every later
   stage only applies it.
4. **Code architecture:** CSS in `wwwroot/css`, small progressive scripts in `wwwroot/js`,
   three vendored libraries (ADR 0085). Components that already moved to `DAOlicious.UI`
   change there; nothing moves ahead of the native-app plan just for the redesign.

## Design

**Look.** Warm paper (`--color-bg` #FAF7F2 light, #141311 dark), white cards with one soft
shadow (hairline in dark), Fraunces for titles and Hanken Grotesk for text, corners from
the existing radius tokens. Photos first: cards are mostly photo, the title below it.

**Buttons.** Primary = ink (dark on light, light on dark), secondary = paper, chips =
paper, ink when chosen; the accent colour only for small cues (links, switches, checks)
and the one main action a screen is about. The herb-green accent sits too close to
"Passt" to fill large areas. Verdict colours are the only loud colours.

**Glass.** Only on the floating control layer (ADR 0085 point 1): the floating pill tab bar
(it shrinks to one round button when scrolling down and comes back on scroll up), round
glass buttons over photos, sheets and menus, toasts, the timer pill, the recipe dock. A lit
rim, a sheen from the top and a soft highlight that follows the finger. Never on cards or
reading text.

**Top bars.** iOS scroll edge effect: no slab; the content blurs and fades into the page
colour under the bar. Large title on the five places, compact title appears once it has
scrolled away. Sub-pages: compact bar with a round glass back button, always visible.

**Recipe page.** Full-bleed photo to the top edge; it moves slower than the content (0.35
times the scroll) and never faster (no gap); pulling down zooms it evenly, anchored at the
bottom, never stretched. The text panel slides over it with rounded top corners. Without a
photo the pot drawing stands in. The dock holds "Kochen" (ink) and the jump targets; the
"Kochen" button grows into the cooking mode.

**Facts as a label.** The why sheet, nutrition and the allergy card show facts as a
food-label table (black rules, condensed headings). It is the only hard-edged element and
is used for facts only, never as decoration. Needs one condensed font (Archivo, OFL),
vendored like the existing fonts.

**Motion.** Tabs cross-fade only and keep their state. Push and pop slide with the old page
drifting 28 % and dimming; an interactive swipe from the left edge goes back (past 35 % or
with a fast flick). A card photo grows into the recipe photo. Sheets and menus spring out
of the control that opened them. With reduced motion every move is a short cross-fade.

**Texts decided by Marvin** (Locales only, all languages): settings section
"Unverträglichkeiten" with the short rows "Histamin", "Laktose", "Fruktose", "Sorbit";
"Allergien und mehr" stays; recipe list segment "Zeigen: Passende · Alle" (no negated
control); "Angepasst" stays; diary mood "Gut · Mit Beschwerden"; `Diary.Report` becomes
"Tagebuch-Bericht" for everyone. As few and short texts as possible, no sub-line that
restates a control, no jokey sentences; the disclaimer only under "So bewerten wir".

**Profile photos.** A photo per person with initials as fallback, set on the person page
("Foto ändern", "Foto entfernen"); shown in the round button top right, the "Heute für"
sheet and the household list.

**Context help and tours** (Marvin, 2026-12-19: every feature should be easy to show).
No extra buttons on the pages: the "?" in the top bar opens the help for the screen you are
on (its section of the help page, by the page's `data-tour` area), with "Zeig's mir" that
starts that screen's spot or tour. The help page lists every feature that has a tour or spot
and is searchable. Tours still never start by themselves (news-tours rules).

**Easter eggs** (rare, silent, no text): a basket rolls through when the shopping list is
fully ticked; a steaming pot at the very bottom of the recipe list; pulling to refresh grows
the logo, which blooms on release; shaking the phone on the week plan rolls a dice for one
day; after midnight "Heute für" offers "Mitternachtssnack"; a chef's hat after the 100th
cooked recipe; tapping the version in Hilfe seven times (or the drawing in the article
"Was DAO macht") shows the DAO enzyme in CSS 3D, which can be turned and fed histamine. All
honour reduced motion, none blocks anything.

## Stages

Each stage is one PR (or a short stack), merged after green CI and review, with the visual
check in light and dark (skill `ui-design`). VoiceOver is out of scope for now (Marvin,
2026-12-19); keyboard focus and AA contrast stay required.

| Stage | Scope | Depends on | State |
|---|---|---|---|
| R1 | this plan and ADR 0085 | | done |
| R2 | tokens and glass: palette, neutral buttons, glass layer with rim, sheen and finger highlight, scroll edge top bars, floating pill tab bar (PR 657 folded in), design README and `/design` | R1 | done |
| R3 | shell: large title and compact bar, sub-page back bar, tab bar shrinking on scroll, profile button, wide-screen sidebar; the "?" becomes context help (below) | R2 | open |
| R4 | recipe list and cards: photo-first cards and shelves, "Heute für" sheet, segment "Zeigen", search | R3 | open |
| R5 | recipe page: full-bleed parallax photo, panel, dock, why sheet as label table, cooking-mode morph; split layout from 1024 px | R3 | open |
| R6 | the other places: week, shopping, eating out, diary, settings and sub-pages; text changes | R3 | open |
| R7 | motion: tab cross-fade, push/pop parallax and dim, swipe back (Motion), sheets from origin, card to photo, reduced-motion cross-fades | R4, R5 | open |
| R8 | profile photos | R3 | open |
| R9 | easter eggs (dotLottie, CSS 3D), reorder by drag (SortableJS) | R6, R7 | open |
| R10 | documentation shows the new state: design README and `/design` catalogue, ADRs touched, glossary, help and tour texts and their spots, knowledge articles that show screens, README screenshots (`scripts/screenshots.sh`); then this plan moves into `docs/features/redesign.md` and is deleted | R1 to R9 | open |

## Tests

- E2E (Playwright, phone and desktop, light and dark) for every stage: the existing specs
  keep passing; new specs assert structure (glass only on the control layer, tab bar
  shrink, back bar present on sub-pages, parallax never leaves a gap, reduced motion
  turns moves into cross-fades).
- Guardrails: undefined CSS variables fail CI (exists); a new check fails when
  `backdrop-filter` appears outside `css/glass.css`.
- Contrast: token pairs re-checked in R2 and written into the design README table.

## Risks

- **Size:** many pages change. Each stage ships whole places, never half a page, so the
  app never mixes two looks on one screen.
- **WebKit:** view transitions with types need Safari 18.2; older iPhones keep today's
  behaviour. Checked on Marvin's installed PWA after R7.
- **Performance:** blur on many layers costs on older phones; glass stays on few, small
  surfaces and the scroll edge uses one mask, not stacked blurs.
- **Library updates:** vendored files are not seen by Dependabot; the design README lists
  each library with version and source so a run can update them.

## Out of scope

- VoiceOver pass (later).
- Native controls in the Blazor Hybrid app (ADR 0084: the look comes from CSS).
- The prototype's "Versteckte Extras" list and its demo buttons.
- A birthday easter egg (would need a birth date).
