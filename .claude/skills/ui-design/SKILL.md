---
name: ui-design
description: Required for every change to the DAOlicious web UI (Razor pages, components, CSS). Design system, hard rules, phone screenshots light and dark with self-critique before the PR.
---

# UI design for DAOlicious

Goal: the app should feel like a well-made native phone app: inviting, intuitive,
elegant, with character. Apple's apps, Airbnb and Chefkoch serve as orientation, not as a
template; the result must not look like a generic UI kit. The rating (traffic light,
reasoning, substitute) is the centre of every screen. Most use is on the phone.

First read `docs/product/principles.md`: the product principles apply to every change.

## 1. Before the first stroke

1. Read `docs/design/README.md` completely (direction, tokens, building blocks, language).
2. Start the app and look at `/design`: does the building block already exist? Then use it.
3. Only if nothing fits, build a new building block: in its own `css/<feature>.css`, a shared
   element in the matching file in `css/base/` (tokens only), and,
   if it needs markup, as a component under `Components/UI/`. Add it to `/design`
   and enter it in the building block table in `docs/design/README.md`.
4. **Fit, not bolted on** (principles item 3, `docs/automation/developer-build.md` section
   4b): where does the feature belong in the flow recipe → shopping → cooking? If it
   does not fit the existing pages, navigation or building blocks, adapt those first
   (restructure, extend the design system) instead of adding a page, button or
   settings section alongside. If a menu item, page or header button is added, look at
   the navigation as a whole.

## 2. Hard rules

Every rule is a review finding when violated.

**Values**
- Only tokens from `wwwroot/css/tokens.css`. No hex colors, `px` font sizes,
  free spacing or durations in any other stylesheet, components or `style=""`; `scripts/stylelint.sh`
  fails the CI on raw colours, type, radii, z-index and durations. Text: a type role
  (`font: var(--type-…)`), or nothing at all for plain `h1`–`h3`, `small` and body text.
- Every color must work in light **and** dark. New color = new token in `tokens.css`
  as `light-dark(<light>, <dark>)`.

**No decorative effects**
- No gradients as backgrounds or on buttons/text. No glows, no glassmorphism on
  content: glass (`backdrop-filter`) only where `docs/design/README.md` "Glass" allows it (bars,
  round buttons over content or photos, docks; ADR 0077), no neon shadows, no noise textures.
- No purple/violet as decoration, no blue-purple gradient, no rainbow accents. There is
  exactly one accent at a time (herb green by default, or the one the person picked under
  Darstellung) plus the traffic light colors. Components use `--color-accent*` only, so
  every page must look right in every accent: check one other accent in the screenshots.
- No emojis as icons or decoration in the UI. Icons only via `<Icon>` (line, 24px).
- No colored side stripes on cards ("left border accent"), no stacked shadows.
- No marketing phrases ("Discover…", "Welcome to…", "✨"), no hero section
  on working pages. The start page is "Today": tonight's dish first.
- No letter-spaced ALL CAPS for navigation or buttons (only small group labels).
- Animation only as feedback (press, event, state change, progress), never as a
  fly-in/stagger show. `prefers-reduced-motion` is respected via the tokens.

**Structure and hierarchy**
- Not everything in cards. Lists are rows with hairlines (`.list`/`.row`). A
  surface with a background only when it groups something by content (traffic light panel,
  substitute suggestion, settings group).
- One clear main thing per screen: one `h1`, at most one primary button.
  Maintenance actions are quiet and placed at the end, or only shown when needed.
- Hierarchy through size, weight and color (text vs. text-2), not through borders.
- Fraunces only for page titles, recipe titles, step numbers. Otherwise Hanken Grotesk.
- Spacing: small within a group (`--space-1…3`), large between sections
  (`--space-8…10`). The same things have the same spacing everywhere.

**Phone first, feel native**
- Design at 390px width, then extend for tablet/desktop (table "Widths" in
  `docs/design/README.md`): wide pages use the space (grid, second column),
  forms/text stay in `.narrow`. No desktop page as a narrow phone strip
  in the middle. No horizontal scrolling, nothing cut off.
- Tap targets ≥ 44px (`--tap-min`). Navigation at the bottom (tab bar), back at the top left.
- Native patterns instead of web patterns: segmented control instead of tab links, switch instead of
  checkbox for on/off, native `<select>`, `inputmode`/`type` matching the keyboard.
- Input fields ≥ 16px font (otherwise iOS zooms). Respect the safe area (`env(safe-area-inset-*)`)
  for fixed bars.
- Long words (German recipe titles!) must not overflow: `overflow-wrap`.

**States**
- Every list has an empty state (`<EmptyState>`): a picture, a title of a few words that says
  which kind of empty it is, and the next step as a button; an explaining sentence only for an
  error or a statement about the rating. Every error says what the user can do now; no stack traces,
  enum names or IDs as the main text.
- Feedback after an action: the changed thing moves; a `<Notice>` only where it cannot show it
  (not on the screen, or with an undo). Ongoing work with a counted `progress.progress`
  ("3 of 8") or, when the end is unknown, a `<LoadingShape>` in the shape of the result.
  No spinners, no empty boxes; a refreshed list keeps its old entries (`data-results`).

**Recognizability and calm** (principles: `docs/product/principles.md`)
- Every control is recognizable as such without explanation: switches with a knob and
  a clearly distinguishable off state (≥ 3:1), buttons with a fill or border, links as
  links. States visible: on/off, selected, disabled, focus. Platform conventions
  instead of custom builds. Check in the screenshot: would someone know what they are tapping without explanation?
- No flicker: no visible full reloads, no layout jumps (fixed
  image sizes, reserved space), no flash when switching themes.
  Every `<form>` with `data-enhance` (the CI checks this). No `data-enhance-nav="false"`,
  no meta refresh (pattern: `data-autorefresh`). Feedback that needs words (section "States") stays on
  the page as a `<Notice Toast>`. Details: `docs/design/README.md`, decision 11.

**At a glance, without duplication**
- Every statement appears once per view, where it is needed. A view is everything readable at
  the same time: the page, an opened sheet, an unfolded section. Typical duplications: a summary
  and the same list below it; the same ingredients once per person and again per substitute; a
  value or hint that repeats its label ("Amount: same amount"); a button that repeats the title
  of its sheet ("Save occasion"), unless the sheet has a second button to save; a word beside its identical translation.
- A repetition stays only for one of these reasons: it leads to details that open with a tap; it is
  the value of a closed section; it warns right where overlooking it could make someone ill; it
  is only for screen readers; the same thing sits in two lists with a different purpose (today's
  dish and all recipes). Test: cover one of the two places. If nothing is missing, remove it.
- **Small until tapped** (docs/design/README.md, "Direction"). Check on the phone screenshot of every
  changed page, with typical data:
  - Side information (not the page's main task) is one line, at most 56px high, until it is tapped.
  - The first item of the main content (first dish, first shopping line) starts in the upper half.
  - No running text over two lines outside help, notices of a problem and recipe content.
  - A state or amount that a dot, bar, icon or picture can show is not written as a sentence.
- Sheets and folds are invisible on ordinary screenshots: check them with `repeats.cjs` (section 3).
- Only what is relevant to the decision: no details such as "Lactose: none", no role or
  category that does not explain the verdict. Anything that is only detail is collapsed.
- Status and reasoning in one line instead of a label plus an explanatory sentence.

**Show, don't write** (the rule and what keeps its words: `docs/design/README.md`, "Direction")
- A changed screen is one where the PR adds or changes a text, a control or the layout. A fix that
  does none of that needs no lists; it says so in one line. For a change in one sheet or section,
  the lists cover that sheet or section.
- Go through every visible text of each changed screen, also empty, loading and success states,
  sheets and folds. For each one: can a picture, symbol, bar, ring or motion say it? Then replace it.
- A state ("3 of 8 are done") becomes a bar; an instruction ("Tap on a day to …") goes, and the
  control itself shows it.
- The PR lists what stays, per changed screen, under "Visual check": the words on the first
  phone screen (390 × 844, demo data) before and after, then one row per own text of the app
  with the reason it is not shown instead. Names, numbers and recipe text need no row.
  | Text | Why words |
  |---|---|
  | "Kochen" (button) | label of the main action |
- It also names the events of each changed screen (added, removed, ticked, saved, finished,
  changed) and how each is shown in motion, normally and with reduced motion
  (`docs/design/README.md`, "Motion"):
  | Event | Motion | Reduced motion |
  |---|---|---|
  | Item ticked | tick draws itself | short fade |

**Texts** (details and glossary: `docs/design/README.md`, section "Texts")
- From the person's point of view: settings describe the person ("Histamine intolerance"),
  not the function ("… take into account").
- Short: labels 1 to 3 words, hints one line, explanations max. two sentences
  and 140 characters (checked by a test).
- Buttons = verb (+ object). Success brief, errors with the next step.
- Only terms from the glossary; enter new terms there before they go into the UI.
- Dependent options directly below their switch and only visible when it is on.
- Read every new or changed text aloud: does it read like a well-written native app?

**Multilingual UI** (ADR 0008, `docs/adr/0008-multilingual-ui.md`)
- No visible text in markup or C#: create keys in `Locales/de.json`
  (`Area.Key`, placeholder `{0}`) and use `@T["…"]`. This includes `aria-label`,
  `placeholder`, `alt`, `Title=` parameters and texts for JS (`data-text-*` on the `<body>`).
- Enter the same key in **all** languages: `en`, `es`, `gsw-zh`
  (Zurich German), `gsw-be` (Bernese German). `de-CH` only when a Swiss term
  differs from Standard German (ß → ss happens automatically). Quantities with
  `T.Plural("…", n)` and `.one`/`.other`; lists with `TextRef.List`.
- Translating means phrasing equally well, not word for word: same brevity, same
  informal address (es: tú; en: neutral), glossary terms consistent per language.
  Write dialects the way people speak there (Zurich: "nöd", "händ", "chasch";
  Bern: "nid", "hei", "aui", "viu"), not Standard German with dialect words.
- Keep longer languages in mind: Spanish is often 20–30 % longer. For new labels
  also take the screenshot in Spanish (cookie `dao-lang=es` or `/language?code=es`).
- `LocalizationTests` must be green: missing keys, placeholder mismatches,
  unused keys and hard-coded texts are caught in the CI.

**Accessibility**
- Contrast: text ≥ 4.5:1, UI elements ≥ 3:1, in both themes. For new colors
  calculate it and state it in the PR.
- Traffic light never by color alone: always dot + text (`<VerdictBadge>`).
- Visible focus ring (`:focus-visible`), labels for all inputs, `aria-current`
  for active navigation/segments, icons `aria-hidden`.

**Domain (from CLAUDE.md)**
- Never optimize away the reasoning ("Why this rating?", `FlaggedIngredient`) or
  hide it behind interaction that does not work without JS. Pages are static SSR.
- The "No medical promise" notice lives in Settings → "How we rate"
  (`/profile#bewertung`) and is linked from the traffic light panel of every recipe page. The link
  stays; do not build it back in as a permanent footer.

## 3. Required before every UI PR: screenshots and self-critique

1. Start the app with demo data and take screenshots as described in the skill `check-ui`
   (demo DB via `ingest/seed_demo.py`, `ASPNETCORE_ENVIRONMENT=Development`).
   Required set (the script does it automatically): phone 390x844 @2x **and** desktop
   1440x900, each **light and dark**, for every changed page plus `/` and `/design`;
   one screen shot (first screen) and one full-page shot each.
2. Look at every screenshot yourself (Read tool on the PNGs) and check it against this list:
   - Does it match the quality of the reference apps? What looks generic?
   - Desktop: is the width used sensibly? No huge empty areas, no
     overlong lines (> ~80 characters), grid cleanly aligned.
   - Does anything violate section 2? Inconsistent spacing? Too many surfaces/borders?
   - Hierarchy: can you tell the main thing within 2 seconds?
   - Dark: is everything readable, nothing too glaring, no light leftovers (white surfaces, images
     with a hard edge, system controls in the wrong scheme)?
   - Empty and error states: look at at least one of them if you touched them.
   - Text: overflows, cut-off words, line breaks in the middle of numbers/units?
   - Wording: check every visible text against the "Texts" section and the glossary.
     What can be said more briefly? Does it read from the person's point of view?
   - Recognizability: is every control recognizable as such without explanation, in
     both states (switch on and off, with knob)? Also check that all
     tokens used are defined (a missing `var(--…)` makes parts invisible).
   - Said twice? Run `.claude/skills/check-ui/repeats.cjs` on the changed pages: it opens every
     sheet and fold, photographs them and lists repeated texts. Look at these pictures too. For
     every repetition: remove it, or name its reason from section 2 in the PR.
   - Interaction: operate changed switches/forms once via Playwright and
     photograph the state afterwards; nothing flickers or jumps. Add new click paths to
     `.claude/skills/check-ui/interaction.cjs` and run it: every line
     must show `fullReload=false` and `cls=0`.
3. Fix the problems found and photograph again until the list is clean.
4. In the PR text, a section **"Visual check"**: which pages/themes were photographed,
   which sheets were opened, what the self-critique found and what you changed, which
   repetitions stay and why, contrast values of new colors.
   Do not commit screenshots (guardrail: no images in the repo); attach images the maintainer
   should see to the project thread.
