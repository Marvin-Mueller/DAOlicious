# Look "cookbook under glass"

The app's look since the redesign (stages R1 to R10, December 2026). The structural decision
and the libraries are in [ADR 0085](../adr/0085-redesign-cookbook-under-glass.md), which extends
[ADR 0077](../adr/0077-page-transitions-and-glass.md). The tokens, components and rules for
new work are in [docs/design/README.md](../design/README.md) and on `/design`. This document
records what that design is for and what it deliberately leaves out.

## Where it came from

The maintainer compared four directions on a design canvas and chose A, "cookbook under
glass", plus C's full-bleed recipe photo and D's food-label table. Then they clicked through
all of it in a phone prototype and corrected texts, glass, motion and edge cases. The app
follows the prototype's **behaviour** exactly. Where the two differ, the decisions below
win. One stylesheet serves the web, the installed PWA and the Blazor Hybrid app (ADR 0084).
The native app's frame (tab bar, bars, sheets, menus) is the system's own (ADR 0088).

## Rules that are not obvious from the code

1. **Two layers.** Content is opaque paper (`--color-bg` warm paper, white cards with one
   soft shadow, a hairline in dark). Glass lives on the floating control layer: the pill tab bar
   (a rail on wide screens), the round glass buttons, sheets, menus, the recipe finder, the
   floating search, the recipe dock, the timer pill, and the cooking mode's top bar and back
   and next pill. Cards and reading text are never glass; the one exception is a small label
   on a photo (the chip on a photo card, the label on a photo tile, the caption of the today
   card, "Foto ändern"). Toasts with an action ("Rückgängig") are glass pills with the
   notice colour only on the icon's chip; toasts without one are opaque in their notice colour. Tint and filter come from the `--glass-*` tokens; most rules
   that use them are in `css/glass.css`, the cooking mode's pill in `css/cooking.css` and
   "Foto ändern" in `css/settings-sheets.css`. No automatic check guards this, so review it. With
   `prefers-reduced-transparency`, glass becomes the solid page colour.
2. **Neutral buttons.** Primary is ink, secondary and chips are paper (ink when chosen).
   The accent colour is only for small cues and the one main action of a screen. Verdict
   colours are the only loud colours: the herb-green accent sits too close to "Passt" to
   fill large areas.
3. **Top bars.** These use the iOS scroll edge effect: no slab, just one mask that blurs and
   fades the content under the bar. The five places have a large title that turns into a
   compact one once it has scrolled away. Sub-pages have a compact bar with a round back
   button that is always visible. Help and settings are sub-pages too: they have no tab bar on
   phones (the rail stays), and back leads to the page they were opened from. Pages with the tab bar or rail have no logo row. The logo
   appears only on first start and sign-in, on pull to refresh, in empty and error states
   without a drawing of their own, at the bottom of the help, and with the app name in the
   top bar of pages without a tab bar or rail.
4. **Tab bar.** It shrinks to one round button when you scroll down. It comes back only near
   the point where it shrank, at the top of the page, or on a tap, as the prototype does,
   not on every short scroll up. Tapping the active tab scrolls to the top. From 48rem the
   tab bar becomes a glass rail at the side.
5. **Recipe page.** The photo reaches the top edge and moves slower than the content, never
   faster (so no gap opens). Pulling down zooms it evenly, anchored at the bottom. The panel
   slides over it. The dock holds "Kochen · Einplanen · Liste", and "Kochen" grows into the
   cooking mode. From 1024 px the page splits into photo and text. A yellow verdict shows
   only the label with "Warum?". Everything else is in the why sheet: the
   verdict chip beside the title, then a food-label table (the only hard-edged element, used
   for facts only) with a row per person (their verdict; the ingredients stand once, in the list of changes below, or in the row for the text as written), the EU allergens and the diet of the recipe. Red and "Ungeprüft" keep their reason
   on the card.
6. **Motion.** Tabs cross-fade and keep their scroll. Push and pop slide with the old page
   drifting 28 % and dimming. A swipe from the left edge goes back in the installed app.
   Sheets and menus spring out of the control that opened them. Small motions use platform
   features first (view transitions, CSS): filter reflow, self-drawing checks, swipe to
   delete with undo, counting numbers, the dark mode spreading from its switch, a shake on
   a refused import link. With reduced motion, every move becomes a short cross-fade. Every
   motion has an E2E spec: it runs on the tap, runs again on a second tap, and does not run
   on load or reopen.
7. **Texts.** Labels are as few and as short as possible. There is no sub-line that restates
   a control, nothing jokey, and one fact per element. The maintainer decided these
   (Locales): "Zeigen: Passende · Alle", "Angepasst", "Gut · Mit Beschwerden",
   "Tagebuch-Bericht", "Unverträglichkeiten" with "Histamin · Laktose · Fruktose · Sorbit",
   and "Allergien und mehr".
8. **Help.** The first row of the settings opens the help for the screen they were opened from
   (`/help?from=`), with "Zeig’s mir" for its tours. The help page is searchable. Tours never start by themselves.

## Deliberate deviations and limits

- The ingredients counter counts **Personen** (household plus guests via "Heute für"),
  not the prototype's free "Portionen" stepper (maintainer, 2026-12-20).
- Your own person is shown first with an accent ring on the avatar, not with a
  "Das bin ich" text.
- Dishes on the week plan keep "Verschieben" instead of drag: a day is a choice, not a
  place in a list. Drag (SortableJS) is only for hand-ordered lists (walking order,
  ingredients and steps in the recipe form).
- Swiping a shopping row to the right ticks it off. Only a line someone typed in can be
  swiped away to the left (with undo); the others belong to a recipe.
- There is no shake on a refused passkey, because that dialog belongs to the system.
- The prototype's "Versteckte Extras" list, its demo buttons and a birthday easter egg
  (it would need a birth date) are not built. The easter eggs that are built are described
  in [docs/design/README.md, "Character"](../design/README.md#character).
- The VoiceOver pass is still open. Keyboard focus and AA contrast are required.
- Older iPhones without typed view transitions (Safari before 18.2) keep plain page changes.

## Keeping it up to date

The only vendored library of the redesign is SortableJS in `wwwroot/lib/sortable/` (licence
there, entry in `THIRD_PARTY_NOTICES.md`). Dependabot cannot see it: to update it, follow
`src/DAOlicious.Web/wwwroot/lib/sortable/README.md` (new file, version and SHA-256 there),
update the version in `THIRD_PARTY_NOTICES.md` and run the E2E specs `reorder` and `walk-order`.
Motion and the dotLottie player, which ADR 0085 planned, were not needed: CSS and small
scripts cover the swipe back and the drawings.

## Rejected alternatives

- Evolving the old look page by page: it would keep the mixed details.
- Directions B (expressive market) and C (dark kitchen) as a whole.
- A UI kit or a refraction library for the glass (ADR 0085).
