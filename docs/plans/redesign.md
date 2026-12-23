# Redesign "cookbook under glass" (direction A)

- Status: R1 to R3 done (R3 in PR 663); R4 to R10 open
- Date: 2026-12-19, origin: The maintainer chose direction A on the design canvas and approved
  building it into the app the same day
- Decision: [ADR 0085](../adr/0085-redesign-cookbook-under-glass.md); extends
  [ADR 0077](../adr/0077-page-transitions-and-glass.md), keeps
  [ADR 0084](../adr/0084-native-app-screens-with-blazor-hybrid.md)
- Replaces the open stages of [look-and-feel](look-and-feel.md) (49f, 49j, 49l, 50): each
  is folded into a stage below and its row there points here once that stage starts.

## Problem and benefit

The app works, reads well and already moves (wishes 49a to 49k), but it still looks like
many single decisions: glass slabs as top bars, accent-coloured buttons that compete with
the traffic light, cards of mixed shapes. The maintainer compared four directions and chose one
coherent look, then clicked through all of it in a phone prototype and corrected texts,
glass, motion and edge cases. This plan carries that design into the real app, for the
web, the installed PWA and the Blazor Hybrid app at once (one stylesheet, ADR 0084).

## Sources (the design is decided; these are the reference, not new input)

- Prototype "DAOlicious Prototyp (Design A)", every screen clickable with motion, phone,
  tablet and desktop. Its source is outside the repo (single-file vanilla JS).
- Design canvas "DAOlicious Design-Richtungen", page "A ausgearbeitet": eleven screens,
  light and dark.
- The maintainer's decisions of 2026-12-19, summarised under "Design" below. Where the prototype
  and this plan differ, this plan wins; the "hidden extras" list in the prototype's help
  page exists only in the prototype.

## Alternatives considered

- **Evolving the current look page by page** (the earlier recommendation): rejected by
  the maintainer's choice of one coherent direction; it would keep the mixed details.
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
   where the maintainer decided it (below).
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
photo the pot drawing stands in. The dock holds "Kochen" (ink), "Einplanen" and "Liste"; the
"Kochen" button grows into the cooking mode.

**Facts as a label.** The why sheet, nutrition and the allergy card show facts as a
food-label table (black rules, condensed headings). It is the only hard-edged element and
is used for facts only, never as decoration. Needs one condensed font (Archivo, OFL),
vendored like the existing fonts.

**Motion.** Tabs cross-fade only and keep their state. Push and pop slide with the old page
drifting 28 % and dimming; an interactive swipe from the left edge goes back (past 35 % or
with a fast flick). A card photo grows into the recipe photo. Sheets and menus spring out
of the control that opened them. With reduced motion every move is a short cross-fade.

**Texts decided by the maintainer** (Locales only, all languages): settings section
"Unverträglichkeiten" with the short rows "Histamin", "Laktose", "Fruktose", "Sorbit";
"Allergien und mehr" stays; recipe list segment "Zeigen: Passende · Alle" (no negated
control); "Angepasst" stays; diary mood "Gut · Mit Beschwerden"; `Diary.Report` becomes
"Tagebuch-Bericht" for everyone. As few and short texts as possible, no sub-line that
restates a control, no jokey sentences; the disclaimer only under "So bewerten wir".

**Profile photos.** A photo per person with initials as fallback, set on the person page
("Foto ändern", "Foto entfernen"); shown in the round button top right, the "Heute für"
sheet and the household list.

**Context help and tours** (decided 2026-12-19: every feature should be easy to show).
No extra buttons on the pages: the "?" in the top bar opens the help for the screen you are
on (`/help?from=<page>`): "Auf dieser Seite" lists the tours that start there, each with
"Zeig’s mir" (`HelpHere`). The help page lists every tour and is searchable over tours,
articles and answers (`js/help-search.js`). Tours still never start by themselves
(news-tours rules). Open: news spots of a page under "Auf dieser Seite" once spots carry
their own names.

**Easter eggs** (rare, silent, no text): a basket rolls through when the shopping list is
fully ticked; a steaming pot at the very bottom of the recipe list; pulling to refresh grows
the logo, which blooms on release; shaking the phone on the week plan rolls a dice for one
day; after midnight "Heute für" offers "Mitternachtssnack"; a chef's hat after the 100th
cooked recipe; tapping the version in Hilfe seven times (or the drawing in the article
"Was DAO macht") shows the DAO enzyme in CSS 3D, which can be turned and fed histamine. All
honour reduced motion, none blocks anything.

## Stages

Each stage is one PR (or a short stack), merged after green CI and review, with the visual
check in light and dark (skill `ui-design`). VoiceOver is out of scope for now (the maintainer,
2026-12-19); keyboard focus and AA contrast stay required.

| Stage | Scope | Depends on | State |
|---|---|---|---|
| R1 | this plan and ADR 0085 | | done |
| R2 | tokens and glass: palette, neutral buttons, glass layer with rim, sheen and finger highlight, scroll edge top bars, floating pill tab bar (PR 657 folded in), design README and `/design` | R1 | done |
| R3 | shell: large title and compact bar, sub-page back bar, tab bar shrinking on scroll, profile button, wide-screen sidebar; the "?" becomes context help (below) | R2 | open |
| R4 | recipe list and cards: photo-first cards and shelves, "Heute für" sheet, segment "Zeigen", search | R3 | in progress ("Heute für" sheet open) |
| R5 | recipe page: full-bleed parallax photo, panel, dock, why sheet as label table, cooking-mode morph; split layout from 1024 px | R3 | in progress (top and dock done) |
| R6 | the other places: week, shopping, eating out, diary, settings and sub-pages; text changes | R3 | open |
| R7 | motion: tab cross-fade, push/pop parallax and dim, swipe back (Motion), sheets from origin, card to photo, reduced-motion cross-fades | R4, R5 | open |
| R8 | profile photos | R3 | done |
| R9 | easter eggs (CSS 3D), reorder by drag (SortableJS) | R6, R7 | done |
| R10 | documentation shows the new state: design README and `/design` catalogue, ADRs touched, glossary, help and tour texts and their spots, knowledge articles that show screens, README screenshots (`scripts/screenshots.sh`); then this plan moves into `docs/features/redesign.md` and is deleted | R1 to R9 | open |

## Acceptance checklist

Taken from the prototype (sources above); each item is ticked in the PR of its stage and
checked live in light and dark. After R10 an independent pass compares the live app with the
prototype screen by screen. Prototype-only items ("Versteckte Extras" list, demo buttons,
the "Nur im Prototyp" badge) are not built.

**Screens** (prototype screen in brackets)

- [x] R4 Photo-first cards in the recipe list on every width: square photo, verdict chip on it, paper card with one shadow, press lift
- [x] R4 Recipe list head as in the prototype: search pill, round filter button, party pill below (`rezepte`)
- [x] R4 Hero "today" card: the first dish of today with a photo leads the card, facts on a glass caption (`rezepte`); shelves and category tiles were already live (wish 49h)
- [x] R4 Search with recent searches (this device only) (`suche`); search stays in place on the list instead of its own screen
- [x] R4 Empty-search logo (BrandMark, PR 669), small and muted
- [x] R5 Verdict card: one line per person it is not "Passt" for ("Sam: …"), plain text without inline links
- [x] R4 List head: "Gemeinsam wählen" and "Mit Vorrat kochen" side by side when nothing is planned tonight (pantry filter); the first-visit tour card stays (prototype shows a returning household)
- [x] R4 "Heute für" sheet: people as avatars with an accent ring (photos in R8), groups as rows with member stack and tick, guest stepper always shown ("Zählen nur für die Mengen"), one "Fertig"; guest with details stays behind its fold; the pill shows the party as an avatar stack
- [x] R4 Filter sheet live count on its button (already live, wish 49k)
- [x] R5 Recipe page top: full-bleed photo with the panel riding over it (phones), category line above the title, verdict card with its sentence always shown and "Warum?" in the corner, photos and categories at the end
- [x] R5 Recipe dock Kochen · Einplanen · Liste on every width: plan sheet, list button turns into a green check
- [x] R5 Ingredients heading with the table's size as a stepper (steps guests, as the "Heute für" sheet), party line under it
- [x] R5 Steps with time chips (open the cooking mode at that step), heart fills from the bottom after a tap
- [x] R5 "Warum?" opens a sheet with a fact label: the recipe as title, one row per person eating along (avatar, name, the marked ingredients or the verdict in its colour), then gaps, own experience, small amounts and articles. The prototype's extra "Allergene" and "Ernährung" rows are left out: the person rows already carry every concern
- [x] R5 Nutrition after the steps as a fact label "Pro Portion" (diary report "Pro Tag"). No person segment: one pot is cooked with the party's substitutes, so the values per serving are the same for everyone at the table
- [x] R5 Fixes after the 12-20 comparison: a time in a step starts a glass timer pill above the dock (tap ends it); compact serif title on the scroll edge once the title is gone; photo parallax at 0.65 of the scroll; ingredients and steps on the paper (no card, no check-off hint, no "Schritt für Schritt kochen"); struck original + yellow swap chip; grey round step numbers with hairlines; the party as the line under "Zutaten" (opens "Heute für"), no pill
- [x] R5 Comparison leftovers: verdict card with one line per person (PR 762); people stepper stays "Personen" (Marvin, 2026-12-20); adapt summary under the switch stays (names what was left out)
- [x] R5 Recipe page: amounts column (left-aligned, secondary colour, no dot on the recipe page), no-photo pot
- [x] R5 Cooking mode (`kochen`) with step progress line (one segment per screen, ink) and back/next on a floating glass pill; the timer pill was live before
- [x] R6 Week top (`woche`): title, bag button, week between arrows, day strip with today in ink, "Woche füllen" and "Überrasch mich" side by side without hints
- [x] R6 Week days: serif "Dienstag, 22.", "⋯" opens the day's sheet, 56px photo per dish, dashed "+ Abendessen"
- [x] R6 Week: one "⋯" per dish (move, cook ahead or fresh, freezer step, remove); a spot on a row in a closed "⋯" sheet points at its opener
- [x] R6 Week: party avatars beside the day (a meal names its party only when the day's meals differ)
- [x] R6 Week: budget box "Rest der Woche" with the sum on the right, budget or source below; only the button without price and budget
- [ ] R6 Shopping list with departments and swipe rows (`einkauf`), scanner, markets (`maerkte`)
- [x] R6 Diary head: report as a printer button on the title line, people segment with avatars, card "Wie geht es dir heute, …?" with "Gut · Mit Beschwerden" (marks today's answer), "+ Mahlzeit" under it; month review as a quiet link
- [x] R6 Diary body: day strip, entries with photo and verdict chip, delete and Apple Health behind "⋯", no "Ohne Beschwerden" for today in the day row (the today card has "Gut"), month review and the phase offer at the end
- [x] R6 Diary "Was sonst war" as chips on the page for today, each tap saves; earlier days keep "Spielte noch etwas mit?" in their row; in the complaint sheet the day marks and the note are folded (open when today is marked); hints panel is reworked in the overload pass
- [x] R6 Eating out (`auswaerts`): card as food label, questions folded (open in full screen and print), language chips, restaurant in one row, no sub-lines
- [ ] R6 Person page (`profil`), settings with "Unverträglichkeiten" (Histamin, Laktose, Fruktose, Sorbit) and "Allergien und mehr" (`einstellungen`), help (`hilfe`; search, "Auf dieser Seite", tours and logo with version are live since R3; a "Hintergründe" group needs an article index page first)
- [x] R6 Edit recipe body: one row per ingredient and step, "+" and "×", paste spreads lines, one hint line (back bar still with the sub-pages below)
- [x] R6 Settings: one people list (others marked "Weitere Person"), one "Person hinzufügen", person page head with avatar and accent ring for your own person, no "Das bist du", fewer hints
- [x] R6 Sub-pages with back bar: edit recipe, print, roadmap, article, households, passkeys, onboarding, guest form, occasion, receipt, leftovers (`bearbeiten` … `reste`); every one has the fixed glass back button and the compact title on scroll; on the phone the bar holds no "?" or profile button
- [x] R6 Shopping head: title "Einkauf", scanner and "⋯" (print, share) on the title line, serif department headings, square tick boxes
- [x] R6 Shopping rows: name on its own line, amount · dish (when several recipes) below
- [x] R6 Shopping: last price at the row's end (screen readers hear "Zuletzt 2.40 bei Coop"); the note under the name only for another market or other markets' prices
- [x] R6 Shopping: count line "N von M offen · ca. …" under the switch (the header subtitle goes), own-line field at the end of the list
- [x] R6 Shopping: market card on top while no trip is chosen
- [x] R6 Shopping: "Gemeinsam einkaufen" at the end of the count line (also without a market)
- [x] R6 Shopping: swipe right to tick (CSS scroll snap over a "done" underlay, js/swipe-rows.js submits the tick form)
- [x] R3 Wide layout: glass rail (from 48rem, the app's one wide breakpoint, not 700 px)
- [x] R5 Recipe split (photo left) from 1024 px: photo fixed left at 46 % next to the rail, one reading column on the right, dock under the text

**Shell and glass**

- [x] R2 Neutral ink buttons and chips, accent only for small cues and one main action
- [x] R2 Glass only on the control layer, lit rim, sheen, finger highlight; scroll edge top bar
- [x] R3 Large title on the five places, compact title once scrolled away
- [x] R3 Tab bar shrinks to one round button on scroll down, returns on scroll up (only where a tab is active)
- [x] R4 "Heute für" sheet as compared 12-20: serif sheet titles, avatars in a row with green ring and tick, "+ Person", two round guest buttons, link to invite guests (week plan); no allergy-card button (the tab leads there)
- [x] R3 Help as a sub-page (back to the page of the "?", no tab bar, title "Hilfe"): "Neu bei uns" with "Zeig's mir", "Auf dieser Seite", "Rundgänge", "Hintergründe", questions, feedback, logo and version; filled search pill
- [x] R3 Comparison 12-20: profile button with the initial (signed-in or first person), shopping bag icon, active tab as outline, "?" and profile top right on every width (rail only tabs), serif compact title and the title-line buttons leave with the large title
- [x] R8 Profile button with photo, the initial without one
- [x] R3 "?" opens context help with "Zeig’s mir" (`?from=`, HelpHere); help page searchable over tours, articles and answers
- [ ] R3 Menus (⋯) as glass menus from their button (done: MoreSheet, js/more-menu.js); toasts as glass pills with an action

**Motion**

- [x] R7 Tabs cross-fade and keep state (scroll position per tab)
- [x] R7 Tapping the active tab scrolls its page to the top (iOS convention); on a sub-page it goes back to the tab's root
- [x] R7 Push/pop slide with 28 % parallax and dim; interactive edge swipe back (35 % or flick; installed app only, the browser has its own; the page before does not show under the finger, only the background)
- [x] R7 Card photo grows into the recipe photo; "Kochen" grows into cooking mode
- [x] R7 Sheets and menus spring from their origin; sheets drag down to close with velocity (sheets rise with the prototype spring and drag down; ⋯ menus grow out of their button, js/more-menu.js)
- [x] R7 Segment knob slides (js/seg-knob.js, in the live page also across pages); tab indicator pill and knob lead with the edge in the direction of travel; press springs on glass buttons (css/glass.css)
- [x] R5 Photo parallax 0.35×, overscroll zooms evenly anchored at the bottom, never a gap
- [x] R7 Reduced motion: every move becomes a short cross-fade; reduced transparency: solid glass
- [x] R7 A short confirm pulse on every copy (js/app.js, css/motion.css)
- [ ] R7 Micro-motion, platform first (View Transitions, CSS), each off under reduced motion: recipe cards reflow when a filter changes; checkmarks draw themselves (done: shopping, cooking mode; left: diary); swipe to delete with an undo toast instead of a question (done: `SwipeRemove`; a person or an account keeps its confirmation); counting numbers (people, shopping total, budget); details glide open (`interpolate-size`); dark mode spreads from its switch; timer progress ring; shake on a refused input (import link, passkey); the empty state glides in when the last line is ticked; a progress line fills to the next dot
  Done: recipe cards after a filter, chip and shopping check marks, copy pulse, dark mode from the switch, shake on a refused import link, counting numbers (people, shopping list, rest of the week). The rest runs as pipeline rows R7a to R7e (`docs/automation/ideas.md`).

**Texts** (Locales, all languages)

- [ ] R6 "Unverträglichkeiten" with short rows; "Allergien und mehr" kept
- [x] R4 "Zeigen: Passende · Alle" (first in the filter sheet); "Angepasst" kept
- [x] R6 "Gut · Mit Beschwerden"; `Diary.Report` = "Tagebuch-Bericht"
- [ ] R6 No sub-lines restating a control; disclaimer only under "So bewerten wir"

**Extras**

- [x] R8 Profile photos: "Foto ändern", "Foto entfernen", initials fallback, shown in profile button, "Heute für" and household list, and wherever else an avatar stands (diary, week, "Warum?")
- [x] R8 Opening "Heute für" fans the avatars out of one place
- [x] R9 Basket rolls through when the shopping list is fully ticked
- [x] R9 Steaming pot at the bottom of the recipe list
- [x] R9 Pull to refresh grows the logo, blooms on release (only in the app installed on an iPhone or iPad; browsers and Android have their own)
- [x] R9 Shake on the week plan rolls a dice for a free evening (iOS asks for motion once per start with "Woche füllen" or "Überrasch mich", never again after a no)
- [x] R9 "Mitternachtssnack" in "Heute für" after midnight
- [x] R9 Chef's hat on the avatar after 100 cooked recipes
- [x] R9 DAO enzyme in CSS 3D (7 taps on the version in Hilfe, or the drawing in "Was DAO macht"): turn, tap, feed histamine
- [x] R9 Glass tint from the recipe photo, tilt sheen (iOS: only after the yes to the dice's motion question, no question of its own), card lift, timer chime
- [x] R9 Reorder by drag (SortableJS) where lists are ordered by hand: a market's walking order, ingredients and steps in the recipe form (dishes on the week plan keep "Verschieben": a day is a choice, not a place in a list)

**Documentation**

- [ ] R10 Design README, `/design`, ADRs, glossary, help and tour texts, articles, README screenshots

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
  behaviour. Checked on the maintainer's installed PWA after R7.
- **Performance:** blur on many layers costs on older phones; glass stays on few, small
  surfaces and the scroll edge uses one mask, not stacked blurs.
- **Library updates:** vendored files are not seen by Dependabot; the design README lists
  each library with version and source so a run can update them.

## Out of scope

- VoiceOver pass (later).
- The native app's frame: tab bar, bars, sheets and menus are the system's own there
  (ADR 0088); the redesign covers its content.
- The prototype's "Versteckte Extras" list and its demo buttons.
- A birthday easter egg (would need a birth date).
