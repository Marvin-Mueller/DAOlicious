# DAOlicious design system

What the app looks like and why. Applies to every UI change; the skill
`.claude/skills/ui-design` turns it into a checklist for agents.
Living catalog of all building blocks: **`/design`** in the running app (light and dark).

## Direction

Goal: the most beautiful and fitting design for our case, an inviting,
very intuitive, elegant recipe app with character, whose core is the precise
assessment of intolerances. Apple's apps, Airbnb and Chefkoch serve as
orientation, not as a template. For DAOlicious this means:

- **Like a native phone app, not like a website.** Large page title,
  bottom tab bar, lists with dividers, segmented control, switches, 44px tap targets.
- **Calm and warm.** Warm off-white or warm near-black instead of pure white/gray,
  a single accent at a time (herb green, or one of a few the person picks). Photos and
  content carry the color, not decoration.
- **Character through typography, not effects.** Fraunces (a serif with personality, its
  SOFT axis fixed at 100 for rounded, cookbook terminals; chosen 2026-12-19 over
  Inter and Newsreader pairings) only for page titles, recipe titles and step numbers;
  Hanken Grotesk for everything else. One variable woff2 per face, instanced and subset to
  latin with fontTools (`fontTools.varLib.instancer`, SOFT 100, WONK 0, wght 300–800).
- **The traffic light is the core.** It is the only loud color on a page and
  always carries text (never color alone).
- **Do a lot, show little.** The feature set grows from A to Z (plan,
  shop, cook), the interface not to the same degree: one main task per
  page, the rest one level deeper, guidance through the flow instead of menus. Guiding
  principle "breadth with guidance" in `docs/product/feature-map.md`.
- **Small until tapped.** Side information (the market, a budget, a hint, a setting) is one
  line in the normal case: symbol, name, at most one value. Everything else about it (address,
  hours, further actions, how it works) opens on a tap. If a control needs an explaining
  paragraph, the control is wrong or the text belongs into help.
- **Show, don't write.** Everything a picture, symbol, bar, ring or motion can say is shown,
  not written. Words that stay: names (dishes, people, foods, places), numbers with their unit,
  the label of a control whose symbol is not known to everyone, errors with their next step,
  help and recipe text. **What protects someone** always keeps clear words, never a symbol or
  colour alone, and none of the limits below apply to it: verdicts and their reasons (also "nothing
  suits"), allergens, warnings, the disclaimer, substitutes and what to do without one, "not fully
  checked", estimates, the line that says what a health setting does (`People.UpTo.Hint`), what
  happens to someone's data (privacy, consent) and what a deletion does.
  Everywhere else a page has no sentences that tell a state ("This week is still free"), no
  instructions ("Tap on a day to …") and no explanations. An empty page shows its picture, a title
  of a few words that says which kind of empty it is ("No recipes yet", "No hits") and the button
  for the next step. A symbol must be understood without its words (cart, clock, camera); if it is
  not, it gets a label of one or two words. Screen readers always get the words (`aria-label`,
  `.visually-hidden`). What happens is shown as a motion (section "Motion").

## Building a screen

Start from what exists; most screens need no new CSS at all. `/design` shows every block with
its code (fold "Code" under a block).

1. **Frame:** a page is `<div class="narrow">` (text and forms) or the full `--page-max` width
   (lists, recipe). The tab bar, top bar and glass come from the layout.
2. **Title:** `<h1 class="page-title">` (large title). Sections: plain `<h2>` (title-3), rows:
   `<h3>` (headline). Running text needs no class.
3. **Groups:** related content in `<section class="group">` (a card, level 1); lists as
   `.list` / `.row`; settings as `<SettingsRow>`.
4. **Actions:** at most one `btn--primary` per screen, the rest
   `btn--secondary` / `btn--quiet`; rare actions behind "⋯" (a menu or a sheet, see Building blocks). Icons via `<Icon Name>`.
5. **Assessment:** only `<VerdictBadge>` and the verdict tokens carry traffic-light colours.
6. **New block, if nothing fits:** its own file in `wwwroot/css/` (picked up automatically),
   tokens only (Stylelint fails on raw values), a demo on `/design`, a row under Building blocks.

```razor
<div class="narrow">
    <header class="page-header"><h1 class="page-title">Einkauf</h1></header>
    <section class="group">
        <h2>Heute</h2>
        <ul class="list">@foreach (var item in Items) { <li class="row">@item.Name</li> }</ul>
    </section>
    <button class="btn btn--primary">Liste teilen</button>
</div>
```

## Tokens

All values are in `src/DAOlicious.Web/wwwroot/css/tokens.css`. In every other stylesheet and in
components use only `var(--…)`, no raw colors, pixel sizes or durations. The CI enforces
this (see Enforcement below).

### Enforcement

You do not have to remember the system; the defaults apply it and the CI catches the rest.

- **Defaults:** `body`, plain `h1`–`h3`, `small`, links, buttons, inputs, cards and sheets
  already carry their tokens in `css/base/` and the shared components (`DAOlicious.UI`). New
  markup that uses them needs no CSS at all.
- **Stylelint** (`scripts/stylelint.sh`, config `.stylelintrc.json`, part of
  `scripts/check.sh` and the CI guardrails job) fails on a raw value in any CSS file:
  colours (hex, `rgb()`/`hsl()`/`oklch()`…, named colours), `font-size`, `font-weight`,
  `font-family`, `font`, `border-radius`, `z-index`, spacing (`margin`, `padding`, `gap` and
  their `scroll-` forms), `box-shadow` and the times of `animation` and `transition`. Only
  `tokens.css` and vendored `wwwroot/lib/` hold raw values. `0`, `1`–`9` (local z-index),
  `50%`, `inherit`, `currentColor` and friends are allowed, and so are the system colours
  `css/forced-colors.css` needs (`Canvas`, `CanvasText`, `GrayText`, `Highlight`, `HighlightText`).
  Spacing also allows a hairline (`1px`), `em` that follows the text, and the size of a thing
  inside `calc()`: `calc(1.25rem + var(--space-2))` keeps room for an icon.
- **Guardrails** fail on a `var(--x)` that no token defines (`scripts/guardrails.sh`).
- A real exception (an alpha mask is not a colour) names its reason in place:

```css
/* stylelint-disable-next-line color-no-hex, function-disallowed-list -- alpha mask, not a colour */
--hero-fade: linear-gradient(to bottom, #000 50%, transparent);
```

What a failing line looks like, and its fix:

```text
css/base/07-recipe.css  12:5  ×  Use a design token from css/tokens.css for "border-radius", not the raw value "6px".
```

```css
.tag { border-radius: 6px; }                  /* fails */
.tag { border-radius: var(--radius-small); }  /* passes */
```

Not linted (judgement): sizes and positions (`width`, `inset`, `translate`), and whether the step
you picked is the right one.

| Group | Tokens | Rule |
|---|---|---|
| Surface color | `--color-bg`, `--color-surface`, `--color-surface-2` | bg = page, surface = inputs/groups, surface-2 = inset areas |
| Text color | `--color-text`, `--color-text-2` | text-2 has ≥ 4.5:1 on every surface |
| Lines | `--color-line`, `--color-line-strong`, `--color-control-line` | hairlines between list rows; strong for decorative borders; control-line (≥ 3:1, WCAG 1.4.11) for the edge of a control that is only recognisable by its edge: text field, stepper, empty tick box |
| Ink | `--color-ink`, `-hover`, `--color-on-ink` | neutral primary buttons and chosen chips (ADR 0085); dark on light, light on dark |
| Accent | `--color-accent`, `-hover`, `-soft`, `--color-on-accent` (mapped from the palette `--accent-<name>`, `-hover`, `-on`, `-soft`) | links, switches, checks and small selection cues, and the one main action a screen is about (`.icon-btn--accent`); never large fills, the herb green sits too close to "Passt" (ADR 0085); components only use `--color-accent*`, never a palette name (exception: the swatches of the accent picker) |
| Traffic light | `--color-ok/-warn/-stop` + `-bg` + `-dot` | only for assessment and error/success, never as decoration |
| Type roles | `--type-large-title` 34 · `title-1` 28 · `title-2` 22 · `title-3` 20 · `card-title` 15 (Fraunces) · `headline` 17 · `body` 16 · `callout` 15 · `subhead` 14 · `footnote` 13 · `caption` 12 · `tab` 11 (Hanken), `--tracking-display` | `font: var(--type-…)`; see Type roles |
| Spacing | `--space-half` 2 (two lines of one thing) · `--space-1` 4 · `2` 8 · `3` 12 · `4` 16 · `5` 20 · `6` 24 · `8` 32 · `10` 40 · `12` 48 · `16` 64 | 4px grid |
| Radius | `--radius-pill` · `card` 20 · `sheet` 38 · `panel` 28 · `inner` 12 · `small` 8 | one corner system, see Corners and depth |
| Depth | `--shadow-card`, `--card-line`, `--shadow-float` | grouped content as a card (soft shadow in light, hairline in dark); floating things |
| Rings | `--ring-line` 1px · `--ring` 2px · `--ring-outer` 4px · `--ring-dim` (everything around) | only the shape, the place adds the colour: `box-shadow: var(--ring) var(--color-bg), var(--ring-outer) var(--color-accent)` |
| Motion | `--dur-fast` 120 · `--dur` 200 · `--dur-slow` 320 · `--dur-page` 280 · `--dur-tick` 1 s, `--ease`, `--ease-out`, `--ease-spring` (small overshoot, for something that pops or lands), `--ease-enter` / `--ease-exit` (the pair for things that come and go), `--ease-soft` (calm glide), `--ease-liquid` + `--dur-liquid` 550 (the glass layer's damped spring, `linear()`), `--dur-pulse` 1.6 s (a placeholder breathing), `--dur-sweep` 1.4 s (a line sweeping past), `--nav-wait` 500, `--busy-wait` 300 (no busy state before that), `--toast-stay` 3.5 s (`-warn` 7, `-action` 10), `--dur-fade` 150 | feedback, state changes and page moves (see Motion); `--dur-*` are 0 with reduced motion, except `--dur-fade` |
| Glass | `--glass-bg`, `--glass-bg-control`, `--glass-bg-sheet`, `--glass-filter`, `--glass-filter-sheet`, `--glass-line` | bars and round buttons over content or photos (see Glass); solid with reduced transparency |
| Layers | `--z-local` 10 · `--z-bar` 100 · `--z-toast` 150 · `--z-skip` 200 · `--z-overlay` 300 · `--z-alert` 1000 | `z-index` above 9 only via these (± 1 with `calc()`) |
| Mono | `--font-mono` | codes and keys only (passkey secret, version) |
| Layout | `--page-max` 76rem, `--content-max` 44rem, `--aside-w`, `--gutter`, `--tap-min` 44px | wide pages (list, recipe) up to page-max, text/form pages in `.narrow` |

### Type roles

Like Apple's text styles, a role fixes face, weight, size and line height in one token, so a
component writes one line and cannot mix them up:

```css
.plan-note__title { font: var(--type-headline); }
.page-title       { font: var(--type-large-title); letter-spacing: var(--tracking-display); }
```

| Role | Use | Example |
|---|---|---|
| `large-title` | the page title at the top of a place | „Rezepte“ |
| `title-1` | recipe title, plain `<h1>` | „Pochiertes Hähnchen mit Basmatireis“ |
| `title-2` | sub-page and sheet title | „Einkaufsliste“ |
| `title-3` | section title, plain `<h2>` | „Zutaten“ |
| `card-title` | title on a photo card | „Shakshuka ohne Tomate“ |
| `headline` | row title, plain `<h3>` | „Heute für Alex und Sam“ |
| `body` | running text (the `body` default) | a step |
| `callout` | ingredient lines | „250 g Laktosefreier Joghurt“ |
| `subhead` | meta, chips, buttons | „35 Min · 4 Personen“ |
| `footnote` | hints, plain `<small>` | „Pfeffer: nicht vollständig geprüft“ |
| `caption` | verdict on a photo | „Passt nicht“ |
| `tab` | tab bar labels only | „Woche“ |

Plain `h1`, `h2`, `h3` and `small` without a class get their role in `css/base/01-elements.css`, so new markup
needs no font rule at all; a class takes over completely and names its own role. Title roles grow
less than text at larger text sizes, so they keep their order (see Text size).

Picking a role: a line of facts (time, amount, state) is `subhead`, a sentence that explains is
`footnote`, a pill or small group label is `caption`, the title of a row, card or block is
`headline`. A component may add one line after the role: the weight (`--weight-strong` for a
small heading or a button), the face or `font-variant-numeric`; `font` resets all of them, so it
comes first. There are no loose text sizes; Stylelint refuses the old `--text-*` ones and any
`font-size` token other than `--size-*` (a title that grows on wide
screens, the full-screen allergy card). The mock-ups in `mockups/` are historical and may still
name the old sizes.

### Fallback fonts

Both faces load with `font-display: swap`. So that nothing moves when they arrive, the font
stacks name device fonts resized to the same width and line position first (`Fraunces Fallback`,
`Hanken Fallback` and so on in `tokens.css`; Georgia and Arial, on Android Noto Serif and Roboto):

- `size-adjust` = width of our face / of the device font, over a sample of the texts in
  `Locales/{de,en,es}.json`, set in the browser at the size the face is used in. The size matters:
  Fraunces has an optical size axis and gets narrower as it grows. Regular was measured against
  weight 400, bold against 600.

  | Face | Measured at | Fits |
  |---|---|---|
  | Hanken, all weights | 16 px | every size (no optical size axis) |
  | Fraunces bold | 15 to 34 px | within 3 % |
  | Fraunces regular (only on the printed menu) | 16 to 40 pt | within 2 % (13.5 pt headings at weight 500: 4 %, one line each) |
  | Fraunces italic (only menu titles) | 33 and 40 pt | within 1 % |
  | `Fraunces Fallback Hero`, upright and italic | 60 pt | the menu's cover title |

- `ascent-override` and `descent-override` = our face's `hhea` values / `size-adjust`.
- Georgia was measured on Gelasio and Arial on Liberation Sans, which have the same widths; both
  are also named as sources, for Linux.
- `unicode-range` holds only letters our files have, so arrows and ticks still come from the
  system font.
- Safari ignores the two line overrides; there only the width matches, which is what breaks lines.

Exchanging or re-instancing a face means measuring again. `e2e/tests/font-fallback.spec.ts` holds
the fonts back and checks that no text moves.

### Dark mode

The default is **Automatic** (follows the phone, `prefers-color-scheme`). In the
settings you can pick light or dark permanently: `/appearance?mode=auto|hell|dunkel`
sets the cookie `dao-theme`, `App.razor` writes `data-theme` onto `<html>`.
Every color is written once as `light-dark(light, dark)`. The root's `color-scheme` picks
the half: `light dark` for Automatic, pinned by `data-theme`, always `light` on paper. Only
values that are no colour (the map tile filter) need a dark block of their own. This needs
`light-dark()` (Safari/iOS 17.5, Chrome 123, Firefox 120); older browsers lose all colour
tokens, which is accepted for this app. The native app requires iOS and Mac Catalyst 17.5
for the same reason (`DAOlicious.App.csproj`). JavaScript must not read a colour token with
`getPropertyValue`: it returns the unresolved `light-dark(…)` text; read a computed colour of
an element instead. Dark means warm near-black (`#141311`), not `#000`,
and traffic-light/accent colors get lighter, not just inverted.

### Logo

The mark is a bowl with a spoon, together a small "d", in blueberry on paper (ADR 0087). In the
UI it is `<BrandMark>` (one colour, follows the accent and theme; `<BrandLink>` adds the name
and the link home). Every icon file comes from `scripts/icons/brand.cjs` via `scripts/icons.sh`:
flat for the favicon and small sizes, with soft depth for app icons; never hand-edit the PNGs.

### Accent colors

The person can pick the accent under Settings → Darstellung (2026-12-07, the maintainer: selectable
accents yes, whole designs no, because every feature would have to look right in every design):
**Heidelbeere** (indigo blueberry, the brand colour and default, ADR 0087), **Salbei** (herb
green), **Pflaume** (plum), **Rote Bete** (beetroot). `/appearance?accent=heidelbeere|salbei|pflaume|rande`
sets the cookie `dao-accent`, `App.razor` writes `data-accent="sage|plum|beetroot"` onto `<html>`
(none for the default), so the first paint is already right. Only the accent group changes;
surfaces, text and the traffic light stay the same, because the traffic light carries meaning. A
paprika red was left out on purpose: next to „Passt nicht“ it would read as a warning. A new accent
needs a light and a dark value in `tokens.css` (one `light-dark()` line per palette token, plus a
mapping block), a swatch class and texts in every language, and must pass the contrast checks below.

Measured contrast (light: accent on bg / surface / surface-2 / soft, white on accent; dark: accent on
bg / surface / surface-2 / soft, on-accent on accent):

| Accent | Light | Dark |
|---|---|---|
| Heidelbeere | 6.5 / 6.9 / 5.9 / 5.8, 6.9 | 9.1 / 8.4 / 7.6 / 7.6, 8.8 |
| Salbei | 5.9 / 6.3 / 5.4 / 5.4, 6.3 | 8.0 / 7.3 / 6.6 / 6.3, 7.6 |
| Pflaume | 7.3 / 7.8 / 6.7 / 6.4, 7.8 | 8.0 / 7.4 / 6.7 / 6.8, 7.8 |
| Rote Bete | 6.9 / 7.4 / 6.4 / 6.1, 7.4 | 7.8 / 7.1 / 6.5 / 6.7, 7.5 |

### Text size

Under Settings → Darstellung the person picks **Normal**, **Gross** (125 %) or **Sehr gross**
(150 %) for this device (wish 45b, [features/display-settings.md](../features/display-settings.md)).
On an iPhone or iPad there is also **Automatisch**, the default: the app follows the text size of the
iOS settings. `js/text-size.js` measures `-apple-system-body` (17 px is the iOS default) and maps
it to the three sizes (from 19 px *Gross*, from 28 px, the accessibility sizes, *Sehr gross*), so
only checked sizes appear; the cookie `dao-text-device` tells the server. It is not used as the
root size itself, because iOS goes up to 53 px and no page holds there, and
`<meta name="text-scale">` stays out for the same reason.
`/appearance?text=auto|normal|gross|sehr-gross` sets the cookie `dao-text` (`auto` removes it), `App.razor` writes
`data-text="large|larger"` onto `<html>`, and `tokens.css` raises the root size; everything in
`rem` follows, media queries keep their breakpoints. Rules for building with it:
- Size text, spacing and tap targets in `rem` (they grow); a hard minimum that must not grow
  is `--tap-floor` (44 px). Pictures without text may keep their pixel size.
- Text that is read, not a title, never takes a title role: titles grow less. The full-screen
  allergy card uses `--size-card-read`, which grows in full.
- `--size-title-1`, `--size-large-title` and `--size-far` (a cooking step on a tablet) keep their normal pixel size at every text size: they
  are large already.
- Large-text exceptions live in `css/text-size.css` under `:root[data-text]`, never on a page.
  Tab bar: labels grow only while the longest one fits (`3cqi`), below 360 px icons only, the
  label stays the link's accessible name.
- Every page must hold at 320 px with *Sehr gross* without sideways scrolling: a new main page
  goes into the list in `e2e/tests/text-size.spec.ts`.

### Contrast (checked, WCAG AA)

Text ≥ 4.5:1, large text and UI elements (switch, traffic-light dot, control edge) ≥ 3:1, in both
themes. With *Increase contrast* (`prefers-contrast: more`) glass turns solid and every line
takes `--color-control-line`, like *Reduce transparency* does for glass.

`TokenContrastTests` (Web tests) computes this from `tokens.css` for every accent, light and dark,
with and without *Increase contrast*, and names each pair that falls below. Glass is checked over
pure black (light) and pure white (dark). A new `--color-*` token fails the test until it is listed
there: with the surfaces it is used on, or as decorative with a reason. Not covered: colours mixed
in a component (`color-mix()`, opacity); measure those by hand and write the result into the PR.

**Windows high contrast** (`forced-colors: active`) replaces every colour and drops shadows and
gradients. `css/forced-colors.css` is the one place that answers it: a chosen thing is
`Highlight`, a surface gets an outline, glass turns solid, and only the traffic-light dots (and the
accent swatches) keep their own colour. A new block that shows a state or an edge **only** through
a fill or a shadow gets a line there. `forced-color-adjust: none` is inherited: a child with its own
colour inside a chosen thing needs `color: inherit`, or it is unreadable on the fill. Check it in
Playwright with `forcedColors: 'active'` (`e2e/tests/forced-colors.spec.ts`).

## Building blocks

| Building block | Where | When |
|---|---|---|
| Top bar | `Layout/MainLayout.razor` | the profile button (`.topbar__me`), which opens the settings with help as their first row. Below 48rem a sub-page (a `.back-link` in the page) does not show it: its bar holds the back button and the compact title only (`css/shell.css`); `/design` and the recipe's own bar are exempt. Help and settings (`/help`, `/profile/…`) also have no tab bar on phones (`.tabbar--sub`), the rail stays; back from help leads to the settings, back from the settings to the page they were opened from |
| Bottom tab bar | `Layout/NavMenu.razor`, `css/shell.css`, `js/shell.js` | places only (today, recipes, week, shopping); diary and eating out are rows on Today and keep it active ([features/start-page.md](../features/start-page.md)). On phones it shrinks to one round button with the active place while scrolling down a long page (only where a tab is active); it opens again near where it shrank, near the top of the page, or on a tap. From 48rem the same nav is a glass rail on the left (`--rail-w`), the page beside it. Household and settings are the round button with the signed-in person's initial at the top right (`.topbar__me`), with help as their first row; only on tab pages on phones (see "Top bar") |
| Scan button | `<ScanButton>`, `css/scan-any.css`, `css/import-activity.css` | the one way in to everything with a camera, a photo or the clipboard, and to a new recipe (ADR 0095): a plus inside viewfinder corners (`scan-plus`, drawn in `Icon.razor`), round glass, as high as the tab bar and to its right, at the foot of the rail from 48rem, above the bar with larger text or below 360 px; gives way to the recipe page's action dock and the opened search. While a recipe is added it carries a ring and leads back to it; a read recipe to check or a failure leaves a dot until it was opened |
| Open camera | `<ScanKeep>`, `css/scan-keep.css`, `js/pages/scan-keep.js` | below the picture of `/scan` (ADR 0098): the answer to the last catch, earlier ones as `.scan-keep__row`, on a walk along the shelves the stills as `.scan-film` (`js/pages/scan-film.js`: a cloud without a connection, an arc while under way or read, a tick once read, a cross past the limit), the foods as they are found and one button with their number; hidden until something is caught |
| Recipe taking shape | `<RecipeForming>`, `css/import-activity.css`, `js/import-activity.js` | the page of an import (`/import/status/…`): in pictures as they become known: the photo in a running ring, the title, time, portions and verdict as symbols that light up, each food as its ingredient icon with a short name (the name alone where no icon fits), the steps as grey lines that turn into text. At the end the check runs over the foods (a mark on each flagged one, a dot for an adaptation and a cross for what rules the recipe out, the substitute in the place of its original), then the verdict lights up. What is happening is said in words to screen readers only; opens the recipe by itself |
| Import has ended | `<ImportEnded>` in `MainLayout` | toast with the photo, a tick on it and the title, once on every device that showed the import running; nobody is taken away from their page |
| Action dock | `<RecipeSectionDock>` (its items come from the page's chrome, `RecipeChrome`), `.section-dock` (`__item`, `__cook`, `__list`, `__list--done`; `css/section-dock.css`) | the recipe page's three next steps on one floating glass pill (inset `--dock-lift`, height `--dock-h`), on every width: Kochen in ink, Einplanen opens the plan sheet (`<PlanRecipe>`), Liste submits the page's shopping form through the `form` attribute and turns into a green check once the recipe is on the list. On phones the tab bar slides away for it; on wide screens it floats right of the rail. The page gets bottom padding for it, so it never covers the last lines |
| Page title | `.page-header`, `.page-title`, `.page-subtitle` | every main page, exactly one h1 |
| Section | `.section`, `.section__title` | structure within a page |
| List/row | `.list`, `.row` (`__thumb`, `__title`, `__meta`, `__chevron`) | everything you tap to go deeper |
| Traffic light | `<VerdictBadge>` (`Chip` optional), `.verdict-panel` | dot + text; panel once per recipe page |
| Recipe facts | `.recipe__facts` with `.recipe__meta`, `<RecipeFactChips>` (`.nutri-chip`, `__letter`) | the quiet row under the fact strip: "Saison" while it is in season, the Nutri-Score letter where one is stored (ink on paper, never a traffic light colour; opens the nutrition label). Nothing stored, no chip |
| Fact strip | `<RecipeFactStrip>`, `.fact-strip`, `.fact-strip__cell` (`__value`) in css/base/16-recipe-extras.css | right under a recipe's title, one line of 44 px between hairlines: time with a clock, people with their symbol (opens "Heute für"), energy with its unit (opens the nutrition label); the words are for screen readers. A value the recipe does not have leaves no cell |
| More about this recipe | `.recipe-extras` holding `<SectionFold Sub>` rows | after the steps: everything looked up now and then and never needed to cook ("Wie war's?", versions, photos and videos, voices, note, category and source), folded, a hairline between the rows; a row without content does not show. Sheets that open from elsewhere stay outside the fold, a closed one hides them |
| One-sentence entry | `<DiarySentenceEntry>`, `.diary-sentence` (css/diary.css) | a text field with a round "Weiter" inside the "How are you?" card; answers with a filled sheet, never stores by itself ([features/diary-sentence.md](../features/diary-sentence.md)) |
| Diary day strip | `<DiaryDayStrip>`, `.plan-strip.diary-strip`, `__day--empty`, `__mark` (css/diary.css) | the last seven days, always: today in ink, a dot for complaints; days with entries jump to them, days without are plain dates in `--color-text-2` |
| Score badge | `<ScoreBadges>`, `.score-badge` (css/score-badge.css) | nutrition score in a list row's meta line ("Nutri B", "Teller 2/3"), only for scores a person of "Today for" chose on their person page; outlined pill in `--color-line-strong`, never a traffic light colour or a fill; "*" with hidden text when computed without the party's substitute (wish 12e, ADR 0031) |
| Button | `.btn` + `--primary` / `--secondary` / `--quiet` / `--danger` | neutral (ADR 0085): primary is ink (`--color-ink`), secondary paper (`--color-surface-2`), quiet plain text; max. one primary per screen |
| Icon button | `.icon-btn` (paper), `.icon-btn--accent` (accent fill) | action of a page next to the title (share icon on the shopping list); accent only for the one main action, always with `aria-label` |
| Glass button | `.glass-btn` (round, `--glass-bg`, `--color-line-strong` border, `--shadow-control`; `css/glass.css`) | a control that floats over content or a photo (save, more, the back button). Back is `.back-link`: the same round glass button with the chevron only, the label stays in the markup as its accessible name; top left on every detail page |
| Nutrition table | `<NutritionTable>`, `.nutri__table` | the eight values with "vom Tag" (share of the reference intake), hairlines, "davon …" sub-rows in `--color-text-2`, no colour on the share; recipe page (sheet behind the energy under the title, `section.nutri` on paper) and the diary report |
| Number row | `dl.number-row` (css/number-row.css), each `<div>` holds `<dt>` label and `<dd>` count | up to three large plain counts with a label under each (monthly review card in the diary, [features/monthly-review.md](../features/monthly-review.md)); zero counts are left out, never traffic-light colours; later totals (budget, nutrition) reuse it |
| Day total | trailing `<span>` in `.plan-day__title` (`.diary-day__energy`) | a quiet sum for the day in regular weight and `--color-text-2`, right-aligned (diary energy "1 840 von 2 000 kcal") |
| Segmented | `.segmented` (`--fill`) | 2–3 equivalent views/options, as links without JS |
| Row with the why in place | `<details>` with `.menu-dish__head` as its summary in a `.row` (`css/menu-photo.css`): name, answer badge (`.verdict` dot + text) and one reason line in the summary, more on tap | estimates that need a short reason and an optional detail (menu dishes); no sheet, works without JS |
| Question row | `fieldset.plate__question` with a `.segmented--fill` of Ja / Nein / Weiß nicht (`css/pages/plate-dish.css`) | a yes-or-no question whose answer may stay open (likely ingredients of a photographed dish); the tap submits the form |
| Scheme picker | `.scheme-picker` (css/settings-look.css) | light, dark or automatic as three small drawn screens with their name, as links without JS; the chosen one has a ring and `aria-current` (only under Settings → Darstellung) |
| Portion plate | `.portion-plate` (css/portion-plate.css, js/pages/portion-plate.js) | a person's portion beside an adult's (dashed ring), with its fraction; grows and shrinks with age and appetite on the person page |
| Accent picker | `<AccentPicker>`, `.accent-picker` | color swatches with name, as links without JS; the chosen one has a ring, a check and `aria-current` (only under Settings → Darstellung) |
| Selection chips | `<AudiencePicker>`, `.audience__pill`, `.chip` (`--group`, `--quiet`), `aria-pressed` | „Heute für“ ("Today for"): one pill („Für Haushalt ▾“) in the page toolbar or the traffic-light panel opens a sheet with every choice (groups, household, others, guests); multi-select with one tap per chip, as submit buttons without JS; form with `data-enhance` so nothing reloads and the sheet stays open; someone with an intolerance is added by "+ Person" on the person page, which leads back with them chosen. The allergy card's pill (`<CardPartyPicker>`) shows the same avatar stack, its chosen language is filled with the accent |
| Day strip | `ol.test-strip` of `li.test-strip__day` (`__label`, `__amount`, `__state`), state in `data-state`, today's cell `aria-current="step"`; `css/diary-test.css` | a few days of one running plan side by side with a state per day (the guided test in the diary: three test days and the pause, [features/reintroduction.md](../features/reintroduction.md)); state colours only `--color-ok` and `--color-warn` on text, never traffic-light fills; later the week plan or the month review can reuse it |
| Stepper | `.stepper`, `.stepper__btn`, `.stepper__value`, `.stepper__input` (typed number without the browser spinner) | small count with − and + as submit buttons (guests under "Today for", people beside the ingredients, where the count shows at the tap: `data-instant="count"`); minus disabled at 0; inside a form as `type=button` with a typed value (freezer portions, "tolerated up to" grams: `ToleratedAmountStepper` on the person page and in the diary's ingredient offer) |
| Bottom sheet | `[popover].sheet`, `.sheet__head`, `.sheet__title`, token `--color-scrim`; grabber, rise and pull-down in `css/page-motion.css` and `js/page-motion.js` | short input without a page change (e.g. adding a guest); open via `popovertarget`, after an enhanced submit `App.razor` closes it; rises from below and closes when pulled down by its top 56 px (touch; the grabber shows only on touch screens). Never taller than the screen: `.sheet` itself has the maximum height and scrolls, a sheet adds none of its own |
| Choice tiles | `.add-ways__tiles`, `.add-way` (`css/import.css`), on `/scan/{id}` | two to four equal answers as tiles with icon and one to two words; a tile starts at the tap |
| Paste preview | `.paste-preview` in `<ScanEntry>`, `css/scan-any.css`, `js/pages/paste-preview.js`, `js/pages/clipboard.js` | what was pasted, in place of the camera and the ways in: picture, site, title, facts or first lines; the primary button exists only here, „Etwas anderes“ leads back (ADR 0095); missing where nothing is added, only checked (`CheckAt`, the host's page) |
| Settings row and sheet | `<SettingsRow>` (`.settings-row`, `__tile` with a line icon, or with `Person=` their round `<Avatar>`, `--add` dashed for "add one"), `<SettingsSheet>` (`[popover].sheet.settings-sheet`: grabber, `__head` with the title centred and × right, or with `Mark` the title at the left and a chip beside it, as in "Warum?"; `__body`) in `css/settings-sheets.css` | every row of the settings (wish 49l, [features/settings.md](../features/settings.md)): icon tile, title, the current value in grey, chevron; a short setting opens as a sheet (`Sheet=`), a longer one as a page (`Href=`). A choice inside is a plain link back to `?sheet=<id>`, which reopens the sheet (`data-open`), so the check mark moves in front of the person. On the person page the sheets sit inside its one form and "Speichern" stays under the rows (stage 3) |
| Settling in | `<ShowEverything>` (`.show-everything`, `__parts`, `__part--in`) in `css/today-card.css` | only while a new household settles in ([ADR 0099](../adr/0099-new-households-settle-in.md)): one round symbol per area that joins later, accent = joined, grey = to come, and the quiet button "Alles zeigen"; the names are in the `aria-label` and behind a tap on the symbols (areas page, where the switches say it and only the button is left). What joined today: badge `news-hint__badge settling-new` in a row, dot `nav-item__new` on a tab |
| Filter group with counts | `<details class="filter-group">`, `.filter-group__mark`, `.filter-chip__count`, `.filter-toggle__count`, `.is-none` (`css/filter-sheet.css`, `js/filter-sheet.js`) | a group of choices in a sheet that folds, marks with a dot when something in it is chosen and shows per choice how many results it leaves; the primary button counts too ("12 Rezepte anzeigen"); recipe filter sheet ([features/filter-counts.md](../features/filter-counts.md)) |
| More sheet | `<RecipeMoreSheet>` (rows `<RecipeMoreRow>` from the page's chrome, `RecipeChrome`: add an action there, not in the markup): round `.more-btn` (icon `more`, 44 px) opens `[popover].sheet.more-sheet` with a recipe header (`__photo`, `__title`, time, verdict), `.more-sheet__list` of `.more-row` (icon + label, 44 px, one per action) and `.more-sheet__danger` for destructive rows; `css/recipe-more.css`, `js/recipe-more.js` | the rarer actions of a detail page (wish 49i: share, note, rate, print, original, edit, delete); only the page's main actions stay on the page. A row that opens another sheet carries `data-more-then` and hands over (this sheet closes, the other rises alone); a row that leaves carries `data-more-close` |
| Voice recording | `<VoiceRecorder>`: `.recorder` with `data-state` (`none` without script, `idle`, `recording`, `paused`, `done`), one round `.recorder__button`, `.recorder__time`; the form's `.recorder-save` button waits until a recording has ended; `<RecipeVoices>`: `.voice` card with avatar, name and, with a recording, the browser's own player; `css/family-voices.css`, `js/pages/voice-recorder.js`; on `TellPage` without a form, above the words (`.tell`) | who a recipe comes from, and their voice; telling a new recipe ([features/family-voices.md](../features/family-voices.md)) |
| Photo strip and viewer | `<RecipeGallery>`: `.gallery__strip` of square `.gallery__thumb` buttons (step number in `.gallery__step`, `.gallery__add` tile) and `[popover].viewer` (full screen on `--color-media`, `.viewer__track` swiping `.viewer__slide`s, `.viewer__bar` with label and actions); `css/recipe-gallery.css`, `js/recipe-gallery.js` | the household's own photos of a recipe ([features/own-photos.md](../features/own-photos.md)): thumbnails carry no buttons, actions live in the viewer's bar; any element with `popovertarget="photo-viewer" data-viewer-index` opens it at that photo (hero, a step's camera mark) |
| Glass menu | `<MoreSheet>` (`[popover].more-menu`, rows `.more-row` in `.more-sheet__list` / `.more-sheet__danger`); `css/more-menu.css`, `js/more-menu.js` | the "⋯" of one line or section (planned dish, week day, diary entry, shopping list): up to a handful of short actions, right at the button, closed by a tap outside or Escape. The "⋯" of a whole page with a header, many rows or a verdict (recipe page) opens the More sheet instead |
| Facts list | `dl.facts` (`css/substitute-sheet.css`): term in `--color-text-2` left, value right, one row per fact | a few named facts in a sheet (substitute sheet, [features/substitutes.md](../features/substitutes.md)); rows without data are left out, never filled with a placeholder; later sheets (techniques, restaurants) reuse it. `<Facts Rows>` is the small variant (`.facts--small`) in the size of the text around it, for a note or a card |
| Invitation code | `<InviteCode Id Link What ShareTitle>` (`css/invite-code.css`, `js/invite-code.js`): the link as a large QR code on a tile that stays light in the dark theme, below it one button (share, or copy where the browser cannot share); `What` names the code for screen readers; `Watch` and `Joined` for a one-time link: the code gives way to a check mark and the name once somebody came in, and closes like a removed row once it has ended; `LinkId` lets a form with `data-ends-link` next to it close it first and then send; what comes back in its place carries `data-after-code` and opens the same way | every invitation: guests of a meal, a person, a device, a household, the host page. No explaining text, no visible link |
| Share as a bar | `<ShareRow Symbol? Name Count Value Of From Roll?>`, inside a list `<ShareBar Value Of From>` (`css/share-bar.css`): name left, numbers right, a thin neutral bar below; `From` marks where a goal range starts | a part of a whole or progress towards a goal (diary hints, test phase, common causes). Never without its numbers, never in a verdict colour |
| Cheaper by kind | `<ShopKindPrice Department Lines Named IdPrefix>` (`css/shop-line-price.css`): the lines' `.price-gap` arrow with the shop's name as a 44 px text button; its sheet has a `ShareRow` per compared item | beside a department's heading through `ShopDepartments` `Note`; `Named` adds the department where no heading names it; shows nothing while the lines answer it themselves |
| Money at the border | `<BorderScale Value Currency>` (`css/shop-abroad.css`): a bar with the export slip's limit and the value limit as marks, neutral, then `--color-gain`, then `--color-duty`. The value limit shows a figure per person up to five, above that the number and one figure; a reached slip gets a check; marks too close together keep only the last label. Bar and marks glide to a new value | the price of a trip abroad, once per page, with the sum above it and the warning in words. Not a `ShareBar`: that one has one goal and no colour |
| Ring of a limit | `<FillRing Symbol Percent Over Reached>` (`css/shop-abroad.css`) | a limit in one symbol where a row would be too much (allowances on the shopping list; with `Reached` a goal, like a shop's way to the export slip); the caller names it for screen readers and writes the amount once it is passed |
| Step of a thing | `.chip.slip__step` with `aria-pressed` (`css/shop-slips.css`) | something that happens in the real world and is confirmed with one tap (stamped, redeemed, packed); a second tap takes it back, the symbol tilts like a stamp coming down |
| Substitute sheet | `<SwapTarget SheetId>` (`.swap-link`: the substitute's name as a 44 px text button) opens `<SubstituteSheet>` (`[popover].sheet.swap-sheet`: facts, product hint, "Andere Möglichkeiten" with fit per candidate) | the "why" rows on the recipe page and "Check an ingredient" (wish 36b); print, share text and shopping list keep the plain name |
| Switch | `.toggle` + `input.switch[role=switch]` | on/off settings |
| Input | `.field`, `.input`, `.field__hint` | forms; font ≥ 16px (otherwise iOS zooms) |
| Group | `.group` | settings that belong together |
| Settings overview | `Pages/Profiles.razor`, `css/settings.css` (`.settings`, `.settings__add`, `.settings__group`) | `/profile` is a short list: one row per person with a one-line summary, opening its own page (`/profile/person/{id}`, `neu` adds); short settings (language, appearance, "So bewerten wir") open as sheets. Household, people, groups and other households are **one section** under the household's name (heading opens the household group): one list with the household people first, then those who only eat along now and then, marked „Weitere Person“ in their meta line (`li[data-other]`), one „Person hinzufügen“ row (household membership is the switch on the person page), then „Gruppen“ (`/profile/groups`, `Pages/GroupsPage.razor`, the extra circles, each opening `/profile/group/{id}`), then one row „Weitere Haushalte“ (an invited household: „Dein Haushalt“) to `/profile/households` (`Pages/HouseholdsPage.razor`, links, list, delete). Guests of one meal and „Zugang“ show below only while something needs them. Access (passkeys, invitations, sign out) sits on each person page (`Access/PersonAccess.razor`), the overview shows „Zugang“ only for setup, "that's me" or access without a person (`Access/AccessOverview.razor`); a key marks people who sign in themselves. Two columns from 1024px |
| Avatar | `<Avatar Name Photo>`, `.avatar` (`--small`), `<AvatarStack People>` in `css/recipe-list-head.css` | a person wherever one stands beside a name: profile button, settings list, "Heute für", diary, week, "Warum?". The photo lies over the initial, so a photo that cannot load leaves the initial. Under "Heute für" the people fan out of one place when the sheet opens (not with reduced motion, not again after a tap); someone not eating along is grey |
| Person head | `.person-head`, `.person-head__avatar` (`--me`) in `css/settings-sheets.css` | top of a person page (`/profile/person/{id}`): the round photo or initial (116 px) with the glass button "Foto hinzufügen" / "Foto ändern" on its lower edge, which opens the sheet "Profilbild" (`<PersonPhoto>`; "Foto aufnehmen" only where there is no mouse), the name below; your own person carries the accent ring (screen readers hear „Du“, forced colours draw it as a `Highlight` outline). Not on a new person or an unknown id |
| Form rows | `<RecipeDraftFields>`, `.rows`, `.rows__list` (`--steps` numbered in the display face), `.rows__row`, `.rows__remove`, `.rows__add` in `css/recipe-rows.css`, `js/recipe-rows.js` | editing a recipe (own recipe, our version, import check): one ingredient or step per row; "×" removes and keeps the focus in place, "+" adds at the end, Enter starts a row right below (Shift+Enter too, since a step is saved as one line), pasting several lines spreads them over rows. Names `Rows[n]` without gaps; spoken names numbered („Zutat 2“, „Zutat 2 entfernen“). The grip in front moves a row (see Reorder). Without script one empty row at the end adds a line |
| Reorder by drag | `[data-reorder]` list with `[data-reorder-grip]` per row, `.reorder-grip`, `.is-lifted`, `.is-gap` (`css/reorder.css`, `js/pages/reorder.js`, SortableJS in `lib/sortable/`) | a list the person orders by hand: a market's walking order, the form rows. A drag is never the only way: the walking order has up and down, form rows take arrow keys on the grip or a tap on two grips (the first tap marks the row and lights up every grip as a place for it). While a drop is being saved the list takes no other drag; one that cannot be saved goes back. A list the server stores names its form in `data-reorder-form` |
| Learned taste | `<LearnedTasteField Foods>`, `.taste-map`, `.taste-food` (`data-size` 1 to 3, `__disc`, `__mark`) in `css/taste-map.css` | what the app worked out about a person's taste ([features/rating.md](../features/rating.md)): ingredient icons on round discs, the clearer the larger, liked ones in the soft accent, the others on paper; each is a ticked box, a tap shrinks it to a dashed outline and turns its cross into a plus. No icon: the first letter. Never the traffic-light colours |
| Why a dish is offered | `<OfferedWhy LikedBy New Several>`, `.offered-why` in `css/plan.css` | a sign at the end of the dish's row, away from the traffic light: a heart with the faces of those who probably like it (alone: only the heart), a sparkle when nobody had it yet; the words are for screen readers. Nothing without a reason |
| Star row | `<StarRow>`, `.star-row` (`__star`, `__star--on`, `__words`) in `css/star-row.css`, icon `star` | how much one person liked a dish ([features/rating.md](../features/rating.md)): five 44 px submit buttons with `aria-pressed` and a label per star, filled up to the chosen one, the words beside them say "cook again?" („gern wieder“, „geht so“, „lieber nicht wieder“); the chosen star again clears. Plain form with `data-enhance`; never next to the traffic light |
| Word chips | `<ChipInput>` + `<IngredientSuggestions>`, `.chip-input`, `js/chip-input.js` | free words a person adds and removes ("Mag nicht", "Verträgt trotzdem", "Verträgt nicht"): ticked chips with x, field with "+" and `<datalist>` suggestions; Enter or a picked suggestion adds, a tap removes. Works without JS |
| Word tags | `.word-tag` (+ `__gloss`) in `css/label-words.css` | a foreign word to read, not to tap (label words under the kitchen card, [features/travel-packs.md](../features/travel-packs.md)): static pill on `--color-surface-2`, the word with its `lang`, an optional muted gloss after a middle dot; never a `.chip` (chips are tap targets), never a traffic-light colour |
| Verdict sentence + why sheets | `<VerdictSentence>` in the `.verdict-panel`, `<RecipeWhySheet>` (`[popover].sheet.why-sheet` holding the `.why` row, `FlagText`), `<LineWhy>` (`.ingredients__why`) | the panel says the verdict in one sentence, the tricky ingredients named as `.swap-link` buttons (red: only the blocking ones); each opens its sheet with name (> substitute), reason, notes and product hint. The same sheet opens from the chip at the end of the ingredient line, so the reason is said once, where the ingredient is. On paper every sheet prints in order |
| Left-out fold | `<LeftOutFold Foods Reasons>`, `.left-out` (`css/adapted.css`) | one quiet line under the adapted ingredient list ("Weggelassen 4"), folded; open it names what the list goes without, each name opening its reason. The list itself holds only what goes into the dish |
| Ingredient list | `.ingredients__item`, `--stop` when nothing can stand in (`IngredientMarks`; `--warn` is written too, without a style of its own) | dot + the short action as a chip at the row's end (`<LineWhy>`: the substitute, "Weglassen"; 44 px tall to the finger, below the name when both do not fit) that opens the reason, while the rest of the row ticks; only marks if every tricky ingredient finds its row, otherwise not at all |
| Ingredient icon | `<IngredientIcon Id>` via `<AmountLine Icon>`, sprite `img/ingredients.svg`, with `InColour` the filled twin `img/foods.svg` (same ids), css/ingredient-icons.css | a small drawn ingredient (1.25em, stroke 1.5, `--color-text-2`) in a column between amount and name, on the name's first line; only in the cooking mode ([features/ingredient-icons.md](../features/ingredient-icons.md)). A list without any icon gets no column. Decorative (`aria-hidden`), never a target, dims with a ticked line, hidden on paper. A swapped line shows the substitute's icon. Not `<Icon>`: those stay the UI's control icons |
| Food tile | `<FoodTile Name Href Icon Note>` in `.food-tiles`, `.food-tile` (`__name`, `__note`, `__initial`) in `css/food-overview.css` | foods to look through: the drawing in colour, the name, one short note in words; the first letter when there is no drawing |
| Rating in pictures | `<RatingInPictures>` (css/rating-pictures.css) | what the four answers mean, one drawn example each with the real `<VerdictBadge>`; the full text folds below it |
| Section that folds | `<SectionFold Id HeadingId Title KeepOpen Value>` (`details.fold`, `.fold__summary`, `.fold__value`, `.fold__chevron`) in css/base/16-recipe-extras.css | a part of a page that is looked up now and then: the heading is the toggle, `Value` says the gist while closed (a number of entries, the start of a note); `Sub` for a row of a list with its own heading. Used by "Mehr zum Rezept", the groups of the help page and older days in the news. A link into it opens it and it stays as left for the session (`js/hash-fold.js`); a news spot inside a closed one points at its heading. Never for anything that says something does not suit or was not checked |
| Opener list | `<OpenerList Names End>` (`.opener-list__name`) | several ingredients in running text or a value, each opening its reason; the comma or full stop never starts a line of its own |
| Fact label | `<FactLabel Title Foot>` (`.fact-label`, `__title`, `__rows`/`__row` or a table, `__value--ok/warn/stop/gap`, `__foot`) in css/fact-label.css | direction D, only for fact boxes: ink border, bold title over an 8px rule, rows split by 1px rules with a 4px first one, tabular numbers. Used by the "Warum?" sheet (`<RecipePeopleRows>`: no title, the page behind says which recipe; one row per person eating along (none for one person alone whose verdict the chip already says) with their verdict in its colour, or the ingredients behind it as `<OpenerList>` where the changes below do not name them; then `<RecipeContentsRows>`: "Allergene" and "Ernährung" of the recipe, whoever eats along, with what a written version adds, `__maybe` for what depends on the product or was not checked, green only when nothing is in it or open) and nutrition. Never on content cards |
| Nutrition label | `<RecipeNutrition>` holding `<NutritionTable Title>` | a sheet that the energy in the fact strip opens (ADR 0031), on paper after the steps (`section.nutri`): a fact label "Pro Portion" (diary report: "Pro Tag") with the eight values, „davon …“ sub-rows indented in `--color-text-2`, a „vom Tag“ column never coloured, the note on what was counted as the foot. Below 80 % counted lines the strip says "? kcal" and the sheet names in one `.hint` line what is missing. Never traffic-light colours |
| Market section | `<ShopMarketSection>`, `.market-section__head` (`__title` as `headline`, `__count` in `--color-text-2`), `.market-section__off` (css/trip.css) | shopping list with two or more markets on the trip (48b): one section per market above its department headings; a market off the trip says so and offers "Zur Runde hinzufügen" |
| Market in one line | `<MarketLine Market Household>`, `.market-line` (css/market-line.css) | a market by its chain's logo when the installation has one ([features/market-logos.md](../features/market-logos.md)), else by its short name; nothing else. Only with two markets of one chain the branch stands beside the logo. A logo too dark for the dark page stands on a light plate there. While it is shut a small no-entry sign (before the name, at the logo's lower corner clear of its letters) and when it opens behind it ("ab 08:00", "morgen 08:00", "Mo 08:00"), left out when a holiday makes that uncertain; open is not mentioned |
| Top line of the shopping list | `.shop-head` (css/market-line.css, css/trip.css) | one line without a surface: the open count, the market with the swap symbol (`<TripMarketCard>`, a tap anywhere on it unfolds the rest below; "choose a shop" in grey while none is), and a symbol for shopping together |
| Market tiles | `<MarketTiles>`, `.market-tiles`, `.market-tile` (css/market-line.css) | the household's markets by logo or short name like the line, one tap goes there and folds the part again; the chosen one leads with a ring and a check, "no market" and "+" end the row |
| Opening hours as a week | `<MarketWeek>`, `.market-week` (css/market-line.css) | seven narrow columns, today on a surface; each day stands for its next date, "–" is closed (also on a public holiday), "?" is not certain |
| Asked once in place | `<InStoreAsk>`, `.in-store-ask` (css/market-line.css) | symbol, one short question, yes and a cross, in the flow below what is being tapped so nothing moves under the finger |
| Numbered stops | `<TripNextStops>`, `.trip-stops`, `.trip-stop` (`__number`: small round number on `--color-surface`, `__meta`, `__actions`) (css/trip.css) | the next markets of the trip on the trip card ("Danach"), numbered from 2, each with "Jetzt hier" and a way off the trip |
| Check-off row | `.shop-item` (`--done`, `--absent`, `__check`, `__note--swap/--warn`) as a submit button | shopping list: tap the whole row = check off; substitute hint in yellow, "no substitute" in red; `--absent` ("Zu Hause"): a staple not at home, name in `--color-text-2` (AA), never lower opacity |
| Cooking mode | `css/cooking.css`: `.cook`, `.cook-step`, `.timer-chip`, `.cook-timer` | `/recipe/<id>/cook` ([features/cooking-mode.md](../features/cooking-mode.md)): one step per screen, large type, back/next at the thumb, times in the step as tappable timer chips, running timers above back/next; ingredient rows reuse `.shop-item`. Motion: the next step slides in from its side, a started chip pops and stays filled while it runs, a new timer rises into the tray, its ring empties second by second (`--dur-tick`), a finished one closes the ring with a drawn check and breathes three times |
| Step scene | `<StepPicture Scene Foods Temperature Heat>`, `.step-picture`, sprites `img/cook-scenes.svg` and `img/foods.svg`, css/cook-picture.css | cooking mode: what a step does (board, bowl, pan, pot, oven with its temperature and, where the step says how it heats, a fan or two bars in it, dish, fridge, plate) with up to three of its ingredients, above the words, beside them from 64rem on, gone on a phone on its side. Decorative (`aria-hidden`); a step that says nothing certain has none, since a wrong picture misleads |
| Step chip and oven tiles | `.step-chip` (base of a tappable word in a step; `.timer-chip` is the timer's), `.oven-chip`, `<OvenSheets>` with `.oven-tile` (`__degrees`, `__name`, `__recipe`); css/cooking.css, js/kitchen.js | cooking mode and recipe page: an oven temperature whose mode the recipe names is a chip with the mode's symbol; its sheet offers each way to heat as a picture tile with its temperature, the recipe's own marked, the household's outlined. A tap is the whole answer: the sheet closes and the changed chips pop once (`.step-chip--changed`, no pop with reduced motion). Pattern for later "your kitchen" choices: pictures, never a form |
| Timer in its step | `.step-timer` (`__left`) above the words, `.is-timed` on the step, `.step-picture__time` in the oven scene; css/timer-hero.css, js/timer-hero.js | cooking mode: while a step's own timer runs, its time in large digits (a tap opens the large view) with +1 min beside it; in an oven scene the window's rim empties as its ring. Its tray row is hidden on that step only |
| Ingredient tile | `<CookLine Tile>` in `.cook-step__tiles` (css/cook-picture.css) | laying out in the cooking mode: one tile per ingredient with its drawing in colour, amount and name; a tap anywhere on it ticks it off, the info button in its corner opens the substitute |
| Amount in the sentence | `<AdaptedText Amounts>` (`StepAmounts`), `.step-amount`, `.adapted-open` (css/cooking.css) | cooking mode: "**200 g Kartoffeln** schälen" in the accent, only where the whole line surely goes in there. At a replaced ingredient the yellow chip carries the substitute with its amount; with the info icon at its end (44 px tall) it opens the substitute's sheet, without it is only a mark |
| Cooking together | `<CookTogetherBar>` (`.cook-other`, `--waits` in the accent, `--ask`), "Wer macht was" (`.cook-share`), `<CookTogetherRest>` (`.cook-rest`), `<CookTogetherJoin>` (`.cook-join`) in `css/cook-together.css` | cooking mode of two people ([features/cooking-together.md](../features/cooking-together.md)): one line about the other person, never taller than a line, so the step below does not move |
| Go on cooking here | `<CookMoveCard>` (`.cook-move`, `--large` in place of the step) in `css/cook-move.css` | start page and cooking mode ([features/cooking-on-another-device.md](../features/cooking-on-another-device.md)): photo, title, device icon (`phone`, `tablet`, `computer`), a bell when timers ring there, an arrow; no sentence, the label is for screen readers |
| End of cooking | `<CookFinishCard>` (`.cook-finish`, `__ask`, `__answers`, `__except`, `__group`), `<CookedNotice>` in `css/cook-finish.css`; `<TodayLeftovers>` (`.today-left`) in `css/today-leftovers.css` | the cooking mode's last screen ([features/after-cooking.md](../features/after-cooking.md)): "Alles gut" beside "Nicht ganz", which unfolds chips and makes "Fertig" the main button; afterwards a toast names what was stored and undoes it, later the history does |
| Served dish | `<CookDishServed ImagePath>` (`.dish-served`, `__plate`, `__dish`) in `css/cook-finish.css` | the finished dish on a plate on the cooking mode's last screen: the plate lands each time the screen opens, then the dish, decorative (`aria-hidden`), nothing waits for it; no photo, no plate. The plate sits in a wrapper, because the step's slide animates the step's own children |
| How-to on a step | `<CookHowTos>` (`.howto-links`, `.howto-link`: pill with the book icon, 44 px) and `<CookHowToSheets>` (`[popover].sheet` with the article body) in `css/howto.css` | cooking mode ([features/techniques.md](../features/techniques.md)): "So geht's: Anschwitzen" under the step text opens the kitchen how-to as a bottom sheet, rendered once per page so it works offline and timers keep running; the slot later step helpers (step media, wish 41) reuse |
| Step picture | `<CookStepMedia>`: `figure.cook-step__media` with `.cook-step__picture` (full width, `--radius-card`, at most 40vh, `object-fit: cover`, tap opens the file) and `.cook-step__caption` ("Bild: chefkoch.de" or "Euer Foto" with a remove `.icon-btn` in `--color-text-2`, `.cook-step__video` link with the external icon); "Foto zu diesem Schritt" as a quiet `.upload` button under the step; `.steps__media` camera mark in `css/step-media.css` | cooking mode under the step text, on the last part of a split step ([features/step-media.md](../features/step-media.md), wish 41b); videos are never embedded. On the recipe page only the camera mark at the start of the step, so the page stays a reading view |
| Step tag | `<CookKidsHelp>`, `.step-tag` (+ `.kids-help__hint`) in `css/kids-help.css` | a static fact about a cooking step, not a tap target ("Kinder können mithelfen", [features/kids.md](../features/kids.md) point 5): pill shared with `.word-tag` (`--color-surface-2`) with an accent icon, under the step text; never a `.chip`, never a traffic-light colour; a one-line muted hint only on the first tagged screen |
| Search and filter | `<RecipeFinder>`: `.finder`, `.search` (`__icon`, `__input`), `.finder__toggle` with counter, filter sheet, `.active-filters` with `.chip--remove` | recipe list: the search field searches while typing (`data-live-search`, replaces the history entry), rare filters in the sheet, active filters as tappable chips to remove |
| Segmented as selection | `.segmented.segmented--radio` with `label.segmented__item` + hidden radio | 2–5 short values in a form (e.g. time in the filter sheet, portions left) |
| Selection chips | `.chip-choices` with `label.chip` + hidden radio or checkbox | many values to tap (category in the filter, categories of a recipe) |
| Grouped picker | `<TraitFields>`: `.traits`, `.traits__label`, `.traits__all` (a `details.more`) with `.traits__search` (`.search` inside the disclosure, `js/trait-picker.js`), `.traits__group` + `.traits__heading`, `.traits__family` (indented members with a hairline) | long choice lists (allergies and more, ADR 0029): chosen first, common next, everything else by group behind "All N"; the search filters while typing and hides empty groups, a word for an allergy that is no choice ("Milben") shows the choices it can cross-react with and one `.traits__lead` line with its source (`TraitLeads`), Enter never submits; without JS the field stays hidden and all groups show. Every value renders exactly once, so one checkbox reaches the form |
| Categories | `<RecipeCategories>`: `.recipe-tags__list` (chips as links to the filtered list, pencil chip opens the sheet) | recipe page, folded row "Kategorie und Quelle" of "Mehr zum Rezept" |
| Note | `<RecipeNote>`: `.recipe-note` (`__text` with line breaks), sheet with `.input--area` | folded row of "Mehr zum Rezept", only when there is a note; "Add a note" is a row of the more sheet |
| Photos and videos | `<RecipeGallery>`: photo strip and viewer (`.gallery__strip`, `.viewer`); in it `<RecipeMedia>`: `.media__videos` (`details.media__player` loads the player only when opened, otherwise `.media__link`), upload as `.upload` with `input[data-resize]` | folded row of "Mehr zum Rezept" |
| Row that can go | `<SwipeRemove Form=… Value=…>` around the row's one element, in an `<li>`; the form carries `data-removable` | swipe left over a red underlay removes it at once with a „Entfernt · Rückgängig“ toast, no question (`js/remove-undo.js`, works offline); the row's sheet always has a named remove row too, and with a mouse only that. What cannot be taken back (a person, an account) keeps its confirmation |
| Toast with an action (glass pill) | `<Notice Toast>` holding one `.notice__action`: a form that does something (`<UndoNotice>` for undo, class `notice--undo`) or a `div` with a link that goes there („Zum Wochenplan“) | one follow-up such as „Rückgängig“ after deleting: tappable, stays 10 s and holds while a finger, the pointer or the focus is on it (`css/calm-loading.css`); with larger text the action goes below the words; replaces confirmation dialogs |
| Favorite | `.icon-btn.fav-btn` with `aria-pressed`, heart filled when on | one tap on the recipe page |
| Camera viewport | `.scan-view` (`__video`, `__frame`, `__found`, `__still`, `__hint`, `__torch` with `aria-pressed`) in `css/scanner.css`, tokens `--color-media`, `--color-on-media` | `<ScanCamera>`: live camera image (product scanner `<ProductScanSheet>`, and `/scan` with `.scan-view--any`, taller and with `.scan-view__shutter`; both `js/pages/scanner.js`): 4:3, rounded, a wide frame where the code goes; when one is read the picture stands still and the frame with a tick (`data-found`) snaps around it before the answer opens; the hint (`Hint`) appears on the image only after 5 seconds without a code, the torch only when the camera offers one; the area is always there: `data-state` says whether the picture runs, and `.scan-gate` shows why it does not (waiting, refused, blocked by the phone, no camera) as a camera sign, struck out where there is no picture, with a button that asks again; the area keeps its size and grows only where a message in larger text needs it |
| Added message | `.added-note` (`__part`, `__open`) in `css/added-note.css` | `<AddedNote>` on the camera page: what was just added as symbol and count per kind, each with its undo; a toast with an action that grows instead of a second one |
| Several things from one scan | `<ScanThings>`: `.scan-things__row`, `__name` on a `.scan-keep__row` in `css/scan-keep.css` | `/scan/{id}?things=1` ([features/scan.md](../features/scan.md), item 10): per thing its photo, the icon of its kind, its name and one sign (clock, tick, question mark, arrow); what was added has its undo beside it. `data-focus-after` on the undo form names where the keyboard goes on |
| History | `.history__row` (`--undone` struck through and muted) on `/history`, `<HistoryPicture>` (photo, up to four drawn foods, or a symbol), `<HistoryLast>` (`.history-last`) in `css/history.css` | one thing the app added per row, its undo beside it as a symbol, a count with a symbol instead of a sentence, the whole row leads there; the last one as a small picture bottom right, level with the shutter, hidden while the camera shows a find |
| Went home | `<ShopWentHome>`: `.went-home` (`__what`, `__count`) in `css/shop-add.css` | the shopping page for a few hours after a trip: the drawn foods, a small house with "+3" and the undo as a symbol, gone once it can do nothing; no visible words, the sentence is for screen readers. After the undo "Erledigt" opens and its rows grow back in |
| Market map | `<MarketMap>`: `.market-map` (`__canvas`, `__search` floating at the bottom), popups `.market-pop`, `js/pages/market-map.js` loads Leaflet only on this page | markets page: markers from the server, "Search this area" after moving the map; dark tiles via `--map-tiles-filter` |
| World map | `<JourneyMap Cooked Week>`: `.journey-map` (`__rest`, `__stop`, `--week`, `--cooked`, `__count`) in `css/journey.css` | the culinary journey ([features/journey.md](../features/journey.md)): one picture, not tappable, cooked countries in the accent, never in a verdict colour; the lists below carry the links |
| Day row | `li.diary-day__row` (css/diary-no-complaints.css, css/diary-day.css) at the top of a day's list, `<DiaryDayRow>` (`.day-marks`, `__mark`, `__note`, `__open`) with its sheet and `<DiaryDayChips>` | day-level marks of the diary: "Ohne Beschwerden" on the left, "Spielte noch etwas mit?" or the marks as quiet chips with "Zählt nicht für Hinweise" and "Ändern" on the right; later day-level marks go here too |
| Paper sheet | `.menu-paper` (`__photo`, `__art` or `__numeral`, `__main`, `__kicker`, `__folio`) in `css/pages/menu-cover.css`, what only the printed pages need in `menu-booklet.css` | the preview of a printed page, first used by the menu ([features/menu-booklet.md](../features/menu-booklet.md)): always light (`color-scheme: light`), one A4 layout in mm and pt (`--type-paper-*`), scaled down on screen; photos and drawings run to the edge; no gradients, masks or transparency, they break in some PDF viewers |
| Cover tile | `.cover-tile` (with the look's classes) around `<CookbookCover Preview>` or `<MenuCover Preview>` in `css/pages/menu-cover.css`, `<MenuTile>` | the first sheet itself as the picture of the way to it: cookbook card, menu of a day or an occasion in the week; hidden from screen readers, the link says where it leads |
| Look picker | `<MenuDesignPicker>` in `css/pages/menu-designs.css` | the looks of a printed page as its own first sheet, small, in a row to swipe; radio buttons underneath; the one that suits is already chosen. The looks are data (`MenuDesign`): palette, ornament (`wwwroot/img/menu/*.svg`) and lettering from fixed sets, `--paper-*` colours only |
| Design sentence | `<MenuOwnDesign>` in `css/pages/menu-designs.css` | one field right below the preview, an example as placeholder and chips that send themselves; light passes over the preview while it works, and the result comes in moving |
| Timeline list | `ol.timeline`, `.timeline__line` (`__time`, `__text`, `__title`, `__meta`) in `css/plan-occasion.css` | steps against the clock: a fixed time column with tabular figures and the text beside it, grouped by short headings ("Am Vortag", "Am Tag"); a line without a clock time keeps the column empty; first used by an occasion's "Ablauf" ([features/occasions.md](../features/occasions.md)), reuse for meal prep or the cooking mode |
| Book on its way | `.cookbook-bound` (css/pages/cookbook.css), `data-state="working"` / `"done"` | `/cookbook/order`: a small book with its name breathes while it is laid out, then stands still and a tick draws itself; the state in words only for screen readers |
| Notice | `<Notice Kind="info|success|warn|error">` | warnings, errors; success only where the changed thing cannot show it: it is not on the screen, or there is an action such as „Rückgängig“ |
| Status pill | `.status-pill` (`role="status"`, css/connection.css) | a short floating "what just happened" that needs no action: the server is restarting, a voice command was heard in the cooking mode (`.cook-voice__pill` sits below the cooking bar); never for errors that need a next step (Notice) |
| Empty state | `<EmptyState>` with `<EmptyArt>` (css/character.css) | no data, error, not found: a small line drawing (pot, basket, map, shelf, cloud, link, people, favourites, days; picked from `IconName`), otherwise the logo itself (`<BrandMark>`), cracked for an error, a title of a few words + next step as a button; the explaining line only for an error, a missing page or a statement about the rating ("nothing suits") |
| Empty place on a page | `<EmptyPicture Label IconName>` (css/base/06-verdict-notices.css) | part of a page that has other content (the week without dishes): the drawing alone and at most one button; the words are for screen readers |
| Icon | `<Icon Name="…">` | Phosphor icons, see Icons; add new icons only there |
| Progress | `progress.progress` with `value` and `max` | work with a known count (recipe 3 of 8); never as an indeterminate spinner |
| Loading shape | `<LoadingShape Shape="recipe|rows|lines">` (`css/calm-loading.css`) | something is being made or read (import, reading a receipt or plate photo, looking up a product, writing our version): a placeholder in the shape of the result, breathing slowly (still with reduced motion), next to the waiting text in an `aria-live` region; photos on their way show the same calm fill and fade in once, never again in the same tab (`js/calm-loading.js`); a list being refreshed (`[data-results]`) keeps its old entries and dims until the new ones are there |
| What's-new hint | `<NewsHint>`, `.news-hint` (`__badge`, `__close`) | only on the start page, when something is new since the last visit; a first visit gets no card |
| Tour | `data-tour="name"` on the target, steps in `News/Tours.cs`, `js/tour.js`, `.tour-spot`/`.tour-tip` | short guided walk through a feature, see below |
| Guide steps | `.guide-steps`, `.guide-step` with `<GuideArt Name="…">` (css/guide.css) | setup guides (`/guide/share`, `/guide/timer`): numbered steps, each with a drawn phone detail; tap spot in the accent with a dashed ring; no screenshots, no third-party logos, no animation |
| Kitchen card | `/eating-out`, `css/eating-out.css`: `.allergy-card` (`__title`, `__heading`, `__list`, `__traces`, `__thanks`, `__note`, `--full`), `js/allergy-card.js` | text for third parties (restaurant staff): calm surface, large type, high contrast; "Vollbild zeigen" fills the screen and keeps it awake; sentences from reviewed templates, never UI keys (ADR 0033) |
| "More on this" line | `<ArticleLinks Topics=…>` (topics from `ArticleTopics`), `.articles-more` (css/articles.css): label plus short article titles as underlined links, each at least `--tap-min` high, wrapping like words, at most three | one quiet line linking background articles (ADR 0041): end of the verdict panel (`<RecipeArticles>`), ingredient check, a person's settings (after the form, never inside it: a tap would drop unsaved changes), kitchen card |
| Article | `/knowledge/{id}`, `.back-link`, then `.article__body` (paragraphs, lists, bold from `ArticleMarkup`), `.article__disclaimer`, `.article__sources` (numbered, small, muted, with the "reviewed" month) | sourced background text; reuse for travel packs, techniques and course paths |
| Step list | `.steps-list` (css/course-paths.css): `ol` with a numbered accent circle per item, a plain `<div>` holding the step's content (list rows, `<Notice>`), with a `.steps-list__why` line first where a step gives its reason, `.path-progress` (`--warn`) for quiet per-person lines | ordered "do this, then this" content in the article family: the cooking course path `/knowledge/course/{id}` ([features/course-paths.md](../features/course-paths.md)) |
| Today card | `<TodayCard>`, `.today-card` (css/today-card.css), vote inside `<TodayVote>` (css/today-vote.css: `.vote`, `.vote__row`, `.vote__pick` with `aria-pressed`, `.vote__swap` icon link, `.vote__share` share row) | start page "Today" under "Today for": today's dishes, fresh-buying hints and the vote on tonight's dish ([features/dish-vote.md](../features/dish-vote.md)). Card variant on the soft `--color-accent-soft` surface: `btn--secondary` and chosen chips take `--color-surface` (chips with an accent outline), so they do not vanish into the card; reuse it for any control on a soft card |
| Place cards | `<PlaceCard>` in `.place-cards` (css/filter-sheet.css): slim paper cards side by side, icon, name and one line, or a small picture of the place and its name | top of the recipe list: the culinary journey, and the printed cookbook once there is a favourite ([features/printed-cookbook.md](../features/printed-cookbook.md)) |
| Questions | `.faq`, `details.faq__item` | short answers on „Hilfe und Feedback“ (`/help`) |
| Roadmap board | `/roadmap`, `css/roadmap.css`: `.roadmap__col`, `.roadmap-item`, `.roadmap-tag` (`--wish`, `--you`, `--rework`) | glanceable status columns: one per segment on phones, side by side from 64rem; a title and one tag per row |

## News and tours

ADR 0010. The sources are `Locales/changelog/de.md` (German, source of versions and keys), `CHANGELOG.md` (English) and `Locales/changelog/es.md`, plus one file per new entry in `changelog.d/` (ADR 0023; `tour: <id>` there links a tour).

- **Hint:** subtle, once, only on the start page. Lists at most three new
  features by title, the rest as a number. „Zeigen“ ("Show me") walks through what is
  new (`Tours.NewsHref`, `?tour=a,n-1f2e3d&new=1`, at most six changes, new features
  first, grouped by page): a change with a tour adds its tour, one with a spot a single
  step with the change's own title and text, so every new feature can be shown.
  „Alle Neuigkeiten“ ("All news") sits in the hint and at the top of every step. Only
  when no unseen change has either, „Ansehen“ ("View") opens the news page. A tap on either or ✕ hides it.
  Never as a modal, never start a tour automatically (2026-12-07: people open the app
  to cook; one tap is little, an uninvited spotlight is in the way).
- **Tour** only for features you wouldn't find or understand on your own (e.g.
  „Heute für“, shopping list), not for obvious things (dark mode). 2 to 5
  steps, per step one title (2 to 4 words) and at most two short sentences from
  the person's point of view. Mark targets with `data-tour`, not via CSS classes. A target
  that can be missing (no recipes, empty list) is skipped.
- **Spot** (every item under New that has no tour): `<!-- spot:/path target -->` on the
  item in `de.md` (translations take it from there). `target` is an optional `data-tour`
  name; without it, or when the element is missing (empty list), the step points at the
  page title. `/recipe/*` opens the first recipe from the list. Tests check that every
  new feature has a tour or spot and that pages and targets exist.
- **Adding a new tour:** steps in `News/Tours.cs` (`Tour` with name, start page,
  steps), texts `Tour.*` in all languages, `data-tour` on the targets,
  `<!-- tour:id -->` on the changelog item. It then appears under „Neuigkeiten“ ("News") and
  on „Hilfe und Feedback“ (`/help`). Tests check that markers and targets exist.

## Motion

All in `css/motion.css` (plus the tour, toasts and page transitions in their own files).
Motion answers something the person just did or where they are going; it never decorates
(revised 2026-12-10 with the maintainer, wishes 49a to 49l, [ADR 0077](../adr/0077-page-transitions-and-glass.md)).

- **When something happens, it moves.** Added, removed, ticked, saved, finished, changed: the
  thing itself shows it (it slides into the list, the ring closes, the number rolls), not a
  sentence. Short and calm, one movement per event, never in the way of the next tap. No made-up
  progress: a bar or ring moves only with real steps. A verdict or warning is there at once and
  never waits for a motion.
- **Yes, feedback:** press feedback (`.btn`, `.chip`, `.icon-btn`, heart), switches and chips
  changing state, collapsed sections (`<details>`) gliding open and shut, toasts, a
  tour step rising into place, "all done" rising in after the last tick on the shopping list,
  progress (the cooking mode's line fills a segment with "Weiter" and empties it with
  "Zurück", never when the page opens). A number a tap changed rolls to its new value, up when
  it grew and down when it fell: mark its element `data-count-roll="<what it counts>"`
  (`js/count-roll.js`; the number stands in the element's first text). A list a form changed
  shows what changed: the new row grows into place, the others glide aside or close the gap.
  Mark the list `data-moves="<name>"` and every row or group in it `data-row-key="<key>"`
  (`js/list-motion.js`; only after the person's own post, never on load or on someone else's
  change; with reduced motion the new row only fades in). The check of a success toast draws
  itself, a word added to a chip list lands and the others close the gap of a removed one
  (`js/chip-input.js`), and a switch that depends on another folds away with it. A loading placeholder
  (`<LoadingShape>`, a photo on its way) breathes slowly while it waits: the one loop allowed,
  it ends with the content.
- **Yes, a recipe taking shape** (`<RecipeForming>`, `css/import-activity.css`): what the import
  finds out arrives once, in the order it is known: the photo sharpens out of a blur, the title
  glides in, the foods pop up one after another, and the steps stand as grey lines with a sheen until
  each turns into its text in the same place. At the end the ring around the photo closes and
  the verdict lights up for a second before the recipe opens. Going on shrinks the card into the round
  button (type `stow`), whose ring runs until the import has ended, closes and becomes a tick; the
  message grows out of the button. A tap on the ring opens the card again (`unstow`), and the
  finished recipe takes its place (`land`). The ring says that something runs, never how far it is.
- **Yes, navigation:** a page answers the way the person moves, like a native app.
  Going deeper (list to recipe, recipe to cooking mode) slides the new page in from the
  right over the old one, which drifts 28 % left and dims; back does the reverse. Sheets rise
  from below with the glass spring (`--ease-liquid`) and close by swiping down; "Kochen" grows
  into the cooking mode and the cooking mode shrinks back into it (type `cook`/`uncook`). A
  thumbnail may grow into the photo it opens. A "⋯" menu grows out of its button and shrinks
  back into it (`js/more-menu.js`). The knob of a segmented control and the tab pill glide to
  the new choice under the labels, the edge in the direction of travel first, without overshoot
  (`js/seg-knob.js`; a segment of links cross-fades the page around it, type `seg`; in an open
  sheet only the knob moves, except light or dark: the new look spreads in a circle from the
  finger over the whole screen, type `theme`). After a filter or another order the
  recipe cards that stay glide to their new place, dropped ones fade out, new ones fade in
  (type `filter`, plus `from-sheet` when the choice was made in a sheet: they wait for it).
  Bars stay still while the page moves. Tabs
  cross-fade and keep their scroll place; tapping the tab you are on scrolls to the top. In
  the installed app a swipe from the left edge goes back (`js/swipe-back.js`, 35 % or a
  flick); the browser keeps its own gesture there.
- **Yes, scrolling:** a scroll-linked effect is allowed where it says where you are, e.g. a
  recipe photo that gives way to the title while the bar turns to glass. Never on text the
  person is reading.
- **No:** fly-ins or staggered lists on page load (the forming recipe above is the one
  exception), loops, decorative parallax, a slide on a tab change (tabs are places: only a
  short cross-fade), motion of the whole page when only something on it updates (forms, search
  while typing, "Heute für": just the changed thing moves), a cross-fade of the whole page
  (text ghosts).
- **Curves:** something that arrives takes `--ease-enter` (fast, then settles), the same thing
  leaving takes `--ease-exit` (gathers speed); a state change in place `--ease`, a glide
  (accordion, reflow, counting number) `--ease-soft`, a landing `--ease-spring`.

```css
.toast            { transition: transform var(--dur-slow) var(--ease-enter); }
.toast--leaving   { transition: transform var(--dur) var(--ease-exit); }
```

- **Rules:** only `transform` and `opacity`; durations only from the tokens. With
  `prefers-reduced-motion` they are 0 and nothing moves, but a change of place still
  cross-fades (`--dur-fade`, Apple's advice): pages use the view-transition type `fade`,
  sheets fade in place instead of rising. Transitions instead of
  keyframes where the state can already be there on load, so a page never animates just
  by being rendered. A page move never waits longer than `--nav-wait` for the next page:
  then it is skipped and the page simply appears (ADR 0077). Browsers without view
  transitions or transition types (Safari before 18.2) keep today's behaviour.
- **How (49d):** `js/page-motion.js` picks the move and starts the transition with it as the
  type; `css/page-motion.css` draws it with `:active-view-transition-type(…)`. Never mark the
  move as an attribute on `<html>`: the enhanced patch rewrites its attributes mid-move. The
  cooking mode's close link carries `data-swipe-close`, the target of its pull-down.
- **Back and forward** keep the scroll position themselves (`history.scrollRestoration =
  'manual'`, spot per path in sessionStorage): the browser's own restoration scrolls the
  leaving page before its picture is taken, so the photo vanished and the page slid in the
  wrong place. The page group never morphs up or down between two differently scrolled
  pages; only the sideways move is animated.
- **Long pages** put `data-skip-far` on the container of their rows (`li` or `section`): the
  browser skips style and layout of rows far off screen (`content-visibility`, css/base/05-lists.css). The
  container sets `--skip-size` (a typical row height) and, for rows with a shadow or a bleed,
  `--skip-below` and `--skip-side`, because a skipped row is clipped at its edge. The spot
  kept for the way back includes the real row heights.
- **Edges and bars:** slides travel by the viewport width (`100vw`), so a narrower page
  column on wide screens still leaves at the window's edge. Bars and the photo: the bars stay
  on top of everything that moves. On phones the tab bar and the recipe page's pill take
  turns: the leaving one goes in the first half of the move, the coming one in the second.

## Glass

Two layers (ADR 0085, redesign "cookbook under glass"): content is opaque paper, glass is
only the floating control layer. Glass is for things that float over content, never for
content.

- **Where:** the floating pill tab bar, round buttons on photos (back, save, more), the
  recipe page's dock, sheets, menus, the timer, toasts with an action; full list in
  [features/redesign.md](../features/redesign.md). Not cards, lists, panels, top bars or
  toasts without an action (opaque in their notice colour).
- **Top bars are a scroll edge, not a slab** (iOS 26): the bar itself is transparent; under
  its controls the page colour is solid and below them it fades out over `--space-6`, where
  the content blurs slightly as it slides under (`.topbar::before`, a mask). Titles and
  buttons in the bar keep full contrast, the edge has no hard line.
- **Two tints** (sheets have their own, below): `--glass-bg` (88 % of the page colour) meets AA for `--color-text`,
  `--color-text-2` and every accent over the worst backdrop, pure black in light and pure
  white in dark (text-2 5.1:1 and 5.3:1, Heidelbeere 4.9:1 and 6.6:1, Salbei 4.5:1 and 5.7:1); every glass surface with
  secondary or accent text uses it. `--glass-bg-control` (62 % light, 68 % dark) is only for surfaces that
  carry nothing but `--color-text` and icons (the tab bar: 7.2:1 light, 5.3:1 dark). So the
  tab labels are all `--color-text`; the active tab is marked by a neutral pill
  (`--glass-pill`) and a stronger weight, not by colour. Browsers without
  `backdrop-filter` need no special case.
- **Liquid look without refraction** (WebKit cannot refract a live page): blur and
  saturation (`--glass-filter`), a rim lit bright upper-left and soft lower-right
  (`--glass-rim`), a sheen from the top (`--glass-sheen`), one soft shadow, a soft light
  that follows the finger and, without one, the tilt of the phone (`--glass-spot`,
  `js/glass-sheen.js` sets `--gx`/`--gy`; the only script; iOS sends the tilt only after the
  yes to the week plan's motion question, the shimmer never asks by itself) and a press that swells and springs back on `--ease-liquid` (a `linear()` spring).
  Reduced transparency turns tint, rim, sheen and spot solid or off.
- **Photo tint:** on a recipe the dock and the round buttons take 26 % of the photo's stored
  colour (`--photo-tone` on `.recipe`, `--glass-tint`, `--glass-tint-share`). Its lightness is
  capped per theme (at least .6 light, at most .5 dark), so `--color-text` stays above 4.5:1 over the
  worst backdrop (light over black: dock 12.2 plain, at least 8.0 tinted; round buttons 6.7 and
  4.9; dark over white: dock 10.9 and 8.9, lowest value found 4.78); off with reduced transparency and more contrast.
- **Sheets** (`.sheet`) float as glass: inset from the edges, every corner round. They are as
  thin as the prototype's (`--glass-bg-sheet`, 62 % light, 58 % dark) and still carry every
  text colour at AA, because `--glass-filter-sheet` narrows what shines through: light glass
  lifts the darkest spot behind it, dark glass dims the brightest. Measured on the painted
  sheet over black, white and pure colours in `e2e/tests/sheet-glass.spec.ts`; change tint and
  filter only together. A bar that sticks inside a sheet is `--glass-bg`, never a solid slab.
- **Toasts with an action** are a glass pill (`--glass-bg-control`): words in `--color-text`,
  the action in ink. Verdict-like colours never sit on glass, so the kind of message is the
  icon on its opaque round chip in the notice colour.
- **Built (49b, revised R2):** the tab bar is glass, the top bar a scroll edge; `.glass-btn` and `.back-link` are the round
  glass buttons (`css/glass.css`). Icon-only round buttons use the thinner
  `--glass-bg-icon` (65 %): no text sits on them and the icon keeps 6.6:1 (light, over
  black) and 4.8:1 (dark, over white). On the phone the back button sits in the top bar
  in place of the logo, never on a row of its own; the recipe page has no top bar at all
  (below). The cooking mode's top bar and its
  back/next bar are glass too (same 88 % tint, they carry text).
- **Built (49c), photo first:** the recipe page has no top bar (decided 2026-12-10). The
  photo (`RecipeHero`, `css/recipe-hero.css`) runs edge to edge up to the top edge on the
  phone (square, under the status bar) and is a card on wider screens. Back, save and "⋯"
  float on it as round glass buttons (`.recipe__bar`): fixed at the top on the phone, where
  a glass band fades in behind them once the photo has scrolled away, on the photo's
  corners on wider screens. Its lower part fades into the page colour (a mask, so it
  meets any page tone) and the title sits where the photo is almost gone. Until the photo is
  painted its place shows the photo's own colour (stored by the ingest, `recipe_image_tones`);
  without a photo the `pot` drawing stands in. On scroll the photo gives way a little
  (scroll-driven CSS, off with reduced motion). In `/design` under "Rezeptfoto".
- **Built (49e, floating tab bar 2026-12-19):** two kinds of bottom bar tell where you are,
  both floating, fully round glass pills, inset from the sides and lifted off the bottom by
  `--dock-lift` (room kept for it: `--tabbar-space`). On the four places it is the tab bar;
  on the recipe page the tab bar slides away and `.section-dock` rises in
  with the page's own places (`css/section-dock.css`).
- **Prototype alignment (2026-12-19, the maintainer):** no logo row; on a page that opens with its
  large title, the title shares the line with the profile button (round paper button); on wide screens it sits at the bottom of the
  rail. The scroll edge only shows once the page scrolls. The active tab carries its own
  pill (`.nav-item__pill`), which slides to the new tab while the page cross-fades (view
  transition type `tab`). Tab bar 64px, glass blur 18px, control tint .62 (light). The
  shrunk bar reopens only near where it shrank, near the top or on a tap, and a round search
  floats beside it (`.fsearch`).
- **Built (R3, 2026-12-19), shell:** the page's large title moves into the top bar as a
  centred compact title once it scrolls under it (`.topbar__title`, `html[data-edge-title]`,
  the logo steps aside on phones); the tab bar shrinks while scrolling down; wide screens get
  the nav as a glass rail on the left instead of links in the top bar (`css/shell.css`).
- **Built (49h), photo shelves:** at the top of the plain recipe list (no search, no filter,
  default order) a few rows of large photo cards scroll sideways and snap (`RecipeShelves`,
  `css/photo-shelves.css`): "Passt heute", "Schnell gemacht", "Jetzt Saison", "Zuletzt
  gekocht", each only with two or more photos, never "Passt nicht"; a chevron leads to the same
  filter on the full list. The photo carries a glass chip with the time, the traffic light
  keeps its own opaque chip inside it; the title sits below the photo, never on it. Categories
  follow as square photo tiles with a glass label. While a photo loads its card shimmers in
  the photo's stored colour (still with reduced motion); `js/photo-shelves.js` stops the
  shimmer once the photo is painted. In `/design` under "Fotoregal". "Aus dem Netz"
  (`WebRecipeHits`) uses the same cards as buttons with a plus, the first letter under the photo.
- **Never** verdict text or a traffic-light dot directly on glass: they keep their own
  opaque chip. With `prefers-reduced-transparency` glass becomes the solid page colour.

## Icons

One set: [Phosphor](https://phosphoricons.com) (MIT), weight **Regular**, drawn by
`<Icon Name="…">` (`DAOlicious.UI`) at `1.25em` in `currentColor`. All icons are on `/design`.

- **Add one:** a line in `scripts/phosphor/map.json` (our name → Phosphor name), then
  `scripts/phosphor.sh` regenerates `IconPaths.cs`. No SVG copied by hand, no second set.
  `"tab": true` also writes the icon as an image for the native app's tab bar, `"bar": true`
  for its other bars and menus.

```json
"heart": { "icon": "heart", "fill": true },
"check-strong": { "icon": "check", "weight": "bold" }
```

- **Filled = chosen.** An entry with `"fill": true` also ships the filled variant; CSS
  (`css/icons.css`) shows it for the active tab, a pressed toggle (`aria-pressed="true"`), a
  favourite and `.icon--filled` (given stars). A component never switches icons itself:

```razor
<button class="icon-btn fav-btn" aria-pressed="@(IsFav ? "true" : "false")"><Icon Name="heart" /></button>
```

- **Icons a script inserts** come from a `<template data-icon="x"><Icon Name="x" /></template>`
  in the component and are cloned (`js/pages/market-map.js`, `js/cooking.js`), never SVG strings.
- Food marks Phosphor lacks (milk, peanut, bean) are drawn in `Icon.razor` on a 24 grid with
  Phosphor's stroke (1.5). The ingredient sprite (`img/ingredients.svg`) is a separate,
  illustrative set and stays as it is.

## Corners and depth

One corner system (tokens `--radius-pill`, `-card`, `-sheet`, `-panel`, `-inner`, `-small`; applied across all pages in stage 49g, shown on `/design`):

| Shape | Radius | For |
|---|---|---|
| Pill | `--radius-pill` | primary and secondary buttons, search field, chips, segmented control, floating controls and docks, round icon buttons (50 %) |
| Card | 20 px | photo cards, grouped sections (ingredients, verdict panel), the recipe hero below the bars |
| Sheet | 38 px | sheets and centred dialogs, all corners |
| Panel | 28 px | menus, the rail on wide screens, the recipe panel over its photo |
| Inner | 12 px (card minus 8 px padding; with more padding use `--radius-small`) | anything nested in a card (thumbnail, inner box, option): concentric corners |
| Small | 8 px | tags, inputs inside rows |

Photos are clipped by their card, never rounded on their own inside it.
`corner-shape: squircle` where the browser supports it (cards, sheets, inner shapes, listed in `css/shapes.css`; never pills, a squircle pill has flat ends), the plain radius elsewhere.
Multiline text fields take the card radius, single-line fields the pill.
Depth has four levels. Each has one surface, one shadow and one layer; nothing in between.
In dark mode a level lifts by a lighter surface and a hairline, not by shadow (a shadow does
not read on the near-black page, as in Material 3).

| Level | What | Surface | Shadow (light) | Dark | Layer |
|---|---|---|---|---|---|
| 0 Page | the page itself, lists | `--color-bg` | none | `#141311` | normal flow |
| 1 Card | grouped content: ingredients, verdict panel, photo cards | `--color-surface` | `--shadow-card` | `#1E1C19` + `--card-line` | normal flow |
| 2 Glass | floating controls: tab bar, jump pill, round buttons; toasts with an action; one without floats here too, but opaque (`<Notice Toast>`) | `--glass-bg*` | `--glass-rim`, `--shadow-float` | same glass, rim | `--z-bar`, `--z-toast` |
| 3 Sheet | sheets, dialogs, the cooking mode | glass sheet over `--color-scrim` | none, the scrim separates | scrim 55 % | top layer (`popover`), never a z-index |

Above the levels only system things: the skip link (`--z-skip`), tour and connection status
(`--z-overlay`), the error bar (`--z-alert`). A control inside a level (`--shadow-control`:
selected segment, switch knob) is not a level. Section headings (`.section__title`) are one
step larger and strong, instead of lines.

## Character

Character (decided 2026-12-07) comes from small, consistent things, not from decoration
(the hard rules of the `ui-design` skill still hold):

- **Drawings, not stock art:** empty and error states show a kitchen thing drawn like the
  icons (round line ends, the accent for one detail, a soft tint, a soft shadow below),
  `<EmptyArt>`. Static. New scenes only in that component and in `/design`.
- **Things feel physical:** what lands (a check box, a switch knob, a started timer chip)
  uses `--ease-spring`, a small overshoot; what leaves or fades uses `--ease`. The check mark
  itself draws from left to right (`--ease-out`) on the tap; a tick put back as the page
  opens is simply there (`.shop-item--restored`). Pages and
  sheets have weight too: they slide and rise instead of popping, and a sheet follows the
  finger when swiped down (Motion, Glass).
- **Space, not lines:** content floats on soft cards over a slightly deeper page tone, and
  bars let it shine through; character comes from that depth, never from gradients or
  decorative shapes.
- **Time is visible:** a running timer is a ring that empties (`--dur-tick`). Tapped, started
  or finished, it opens large (`.timer-hero`, js/timer-hero.js): a ring across the screen with
  the time in Fraunces digits, readable from across the kitchen. In the last minute the ring
  turns warm (`--color-warn-dot`) and breathes, the one loop we allow, because it says "soon";
  at the end it closes, a check is drawn and steam rises three times, then it rests.
  On its own cooking step it stands in the step (`.step-timer`): large digits, and the rim of the
  oven's window empties as its ring.
- **Easter eggs** (`css/eggs.css`): rare, silent, never in the way, and never
  announced in the app or the news. What moves over the page plays on `.egg-stage` (MainLayout,
  takes no taps, survives a page patch) and stays away with reduced motion: the basket after the
  last tick, the dice after a shake on the week plan, the blooming logo (`<LogoBloom>`: pull to
  refresh, bottom of help). In place: the pot at the end of the recipe list (steams only while in
  view), "Mitternachtssnack für" until 04:00, the chef's hat (`<ChefHat>`) from 100 cooked dishes
  in the diary, the DAO enzyme (`<DaoEnzyme>`, the one place with shaded spheres).
- Words stay plain; character is not jokes in labels.

## Widths (responsive)

| Width | Navigation | Recipe list | Recipe page |
|---|---|---|---|
| < 768px (phone) | bottom tab bar | photo cards, two columns | one column, ingredients before the instructions |
| ≥ 768px (tablet) | glass rail on the left | photo cards (auto-fill, min. 13rem) | one column at reading width (44rem), hero 16:9 |
| ≥ 1024px (desktop) | rail | photo grid, 4 columns at 1440px | split like an open cookbook: the photo stands still on the left, the recipe scrolls on the right |
| ≥ 1600px (wide) | rail | photo grid on up to 96rem (`--page-max`), five to six columns | as desktop, no overall limit: the photo takes 46 % of the width beside the rail, the text column at most 47.5rem |

Forms and text pages (import, settings, status, `/design`) stay at
reading width (`.narrow`), on desktop too: wide input fields read poorly.

## Copy (UX writing)

Copy is part of the design. Every visible text is reviewed like a layout.
The UI is German; the examples below are the German UI strings, with English glosses.

**Ground rules**
- **From the person's point of view, not the app's.** Settings describe the person or thing:
  „Histaminintoleranz“ ("histamine intolerance": do they have it?), not
  „Histaminintoleranz berücksichtigen“ ("take histamine intolerance into account":
  what does the app do with it?).
- **As short as possible.** Switches and labels 1 to 3 words. Hints at most one
  short line. Explanatory texts at most two sentences and 140 characters in every
  language, help answers 660 (`LocalizationTests.Texts_StayShort_InEveryLanguage`). Every word must do something; „bitte“
  ("please"), „einfach“ ("simply"), „hier“ ("here"), „jetzt“ ("now") can usually go.
- **One piece of information per element.** Several facts in one text are slow to take in. Give
  each its own element: a row with label and value (`Facts`), a chip, an icon with a word, one
  person or ingredient per row; tappable where there is more to see. Running text is for one
  thought only; longer explanations (help answers) are one short paragraph per thought.
  Separate elements need space, not more boxes: no extra borders or cards around them.
- **Show, don't write** (section "Direction") comes before every rule here: first ask whether the
  text is needed at all. A share or progress is a thin neutral bar (`ShareRow`, `ShareBar`) next to
  its numbers and replaces the sentence.
- **Buttons say what happens:** a verb, with an object if needed („Hinzufügen“, „Neu bewerten“,
  „Gruppe anlegen“, „Alex löschen“: import, re-assess, create group, delete Alex).
  Never „OK“, „Absenden“ ("Submit"), „Klicken Sie hier“ ("Click here").
- **Informal "du", sentence case, otherwise normal spelling.** No ALL CAPS, no
  exclamation marks, no emojis. `de.json` is Standard German with ß; the Swiss
  spelling („heisst“) is produced automatically in `de-CH`.
- **Feedback:** the changed thing shows a success itself ("Motion"); only where it cannot (not on
  the screen, or an undo is offered) a short toast („Gespeichert.“, "Saved."). Errors say what's
  going on and what helps now („Import hat nicht geklappt“, "Import didn't work", + reason +
  „Nochmal versuchen“, "Try again"). No blame, no technical details as the main text.
- **Dependent options** sit directly below what they depend on, and are only
  visible while it is switched on (example: „Auch „Unsicher“ meiden“, "Also avoid
  'uncertain'", only when histamine intolerance is on; „Fisch und Fleisch ganz frisch“,
  "Fish and meat very fresh", only when "uncertain" is avoided). Indented; values are
  kept when hidden.
- **Same thing, same word,** everywhere (see glossary). No synonyms for
  variety.

**Glossary**

The "Say" and "Don't say" columns are the German UI words. `GlossaryTests` fails on the unambiguous "Don't say" words in `de.json` and
`de-CH.json` (exceptions there by key) and on Swiss «…» quotes: German texts quote with „…“.

| Say | Don't say | Meaning |
|---|---|---|
| Bewertung, Ampel | Urteil, Verdict, Score | result per recipe (assessment, traffic light) |
| Passt / Mit Anpassung / Passt nicht | Grün / Gelb / Rot, verträglich | the three levels ("fits / with adjustment / doesn't fit", from `VerdictText`); „passt“ covers intolerances **and** diets |
| Passt / Je nachdem / Besser nicht (Zutat) | Erlaubt, Verboten, Mit Anpassung (for a food) | how a single food suits a person, without a recipe ("suits / depends / better not", [features/food-overview.md](../features/food-overview.md)) |
| Ungeprüft (Rezept) · „Pfeffer: nicht vollständig geprüft“ | Mit Anpassung, Selbst prüfen (als Label) | a yellow recipe whose only reason is a line no list knows, or only one of them (ADR 0074): same colour as „Mit Anpassung“, nothing to replace |
| Kochbuch | Rezeptbuch, Sammlung | the printed book of the favourites (`/cookbook`); a book a recipe comes from is a „Buch“ |
| Menükarte | Speisekarte | the printed card of one occasion's courses; a restaurant's menu is a „Speisekarte“ |
| Ersatz, ersetzen | Substitution, Alternative | swapping an ingredient (substitute, substitute for) |
| Ohne Ersatz: weglassen | kein geeigneter Ersatz bekannt, „oder sparsam“ | no swap ingredient in the list ("no substitute: leave out"); what fits a person's own limit never counts, so there is nothing to weigh up |
| Zu meiden / Unsicher | problematisch, fraglich | rating of an ingredient in the list ("avoid" / "uncertain") |
| wenig Laktose | laktosearm, Spuren | "little lactose", e.g. butter, hard cheese |
| tragende Zutat | Strukturrolle, defining | load-bearing ingredient: makes the dish (tomato in shakshuka) |
| Person | Profil, Nutzer, User | someone with their own intolerances |
| Gruppe | Haushalt-Profil, Audience | saved selection of people (group) |
| Heute für | Bewertet für (as a control) | "Today for": who is eating today |
| Gäste | Besuch, Gast-Profil | guests: extra people at the table without their own settings, count for the amounts only |
| Person und Stimme, Aufnahme · „Von Oma“, „Oma erzählt“ | Audio, Voice, Memo, Tonspur, Autor | who a recipe comes from; the recording of them telling it is an „Aufnahme“ and optional |
| Portionen, „Für 3 Personen“ | Servings, Ausbeute, Yield | portions: what the recipe's amounts are for; amounts are shown "for" the people under „Heute für“ |
| Unverträglichkeit, Histaminintoleranz, Laktoseintoleranz | Allergie, HIT | intolerance, histamine intolerance, lactose intolerance: a property of a person |
| die Liste, Verträglichkeitsliste | SIGHI, Wissensbasis, DB | "the list", tolerability list: basis of the assessment |
| Allergiekarte | Küchenkarte, Allergiepass, Chef-Card | card for restaurant staff: what to leave out and what to ask, in the restaurant's language (ADR 0033). The one place "Allergie" is used for intolerances too: the term guests and staff know (decided 2026-12-09) |
| Allergiepass | | only the document a doctor or clinic hands out, which the app reads (`People.Words.*`, privacy page); never the app's own card |
| Eher nicht / Nachfragen | Grün, passt (for menu dishes) | the only two answers for a dish on a photographed menu or on a photo of the plate; a menu dish never „passt“ (ADR 0033) |
| Hinzufügen, Rezept hinzufügen | Importieren, Scrapen, Einlesen | add recipe: link, photo, text or written by hand |
| Alles Erkannte | Alles vom Foto, Ergebnisse, Treffer | the list of several things from one upload or picture ("everything found") |
| Neu bewerten | Aktualisieren, Refresh | re-assess: reload a recipe with an old rating from its page and assess it |
| Einstellungen | Profile, Settings | settings: page `/profile` |
| Suchen | Durchsuchen, Finden | search: recipe list by title and ingredient |
| Filter | Einschränkung, Facette | time, category, favorites (later diet) |
| Kategorie | Tag, Label, Schlagwort | category: soup, dessert … or a custom word |
| Favorit, Favoriten | Lieblingsrezept, Merkliste, Gemerkt | favorite(s): recipe with a heart |
| Sterne, „hat geschmeckt“ | Bewertung, Rating, Note (for taste) | how much a person liked a dish, one to five stars per person; never the traffic light ([features/rating.md](../features/rating.md)) |
| Ersatz hat geklappt | vertragen, bewährt (for this answer) | the dish worked with the substitute (taste, texture, cooking), one answer per household; tolerance stays „vertragen“ ([features/substitutes.md](../features/substitutes.md)) |
| Anderes Gericht | Tauschen, Ersetzen | puts the next fitting dish in the place of a planned one ([features/week-fill.md](../features/week-fill.md)) |
| Kochkurs, Schritt, gekocht | Lektion, Challenge, Level, Abzeichen | a guided series of articles and kinds of dishes; a step counts as "gekocht" once the person answered "Vertragen?" on a matching recipe ([features/course-paths.md](../features/course-paths.md)) |
| Weltreise, „gekocht“ | Challenge, Sammlung, Stempel, Abzeichen | the culinary journey: one dish per country; a country counts as "gekocht" once someone answered "Wie war’s?", gave stars or noted it in the diary ([features/journey.md](../features/journey.md)) |
| Gemeinsam einkaufen, dein Teil | Team, Session, Gruppe (for this), Aufgabe | two or more people split the trip by departments in walking order (or by market); each sees their part, ticks are live; ends with „Beenden“ or after 6 h ([features/shopping-together.md](../features/shopping-together.md)) |
| Zu zweit kochen, Am Herd, Bereitet vor, Übernehmen | Team, Session, Partner, Koch 1/2, Aufgabe | two people cook one recipe on two phones, each sees their own steps; ends with the last step, „Beenden“ or after 6 h ([features/cooking-together.md](../features/cooking-together.md)) |
| Einkaufsrunde, Danach, Egal wo | Tour (means a guided tour, „Rundgang“), Route (for the stops), Filiale, Store, irgendwo | the trip's markets in order („Einkaufsrunde“), the next stops („Danach“), a line without a market („Egal wo“, bought at the current stop) ([features/multi-market-trip.md](../features/multi-market-trip.md)) |
| Über die Grenze, Ausfuhrschein, Freimengen | Ausfuhrkassenzettel, Freigrenze, Tax-free | shopping in another country: what may come home without duty („Alle Freimengen“) and the form that brings the foreign VAT back („Ausfuhrschein“) ([features/shopping-abroad.md](../features/shopping-abroad.md)) |
| Neuigkeiten | Changelog, Release Notes, Was ist neu | news: page `/news`, hint after updates |
| Rundgang | Tour, Tutorial, Onboarding | tour: guided step-by-step explanation |
| Kochmodus, Schritt für Schritt kochen | Kochansicht, Step-Modus | cooking mode: page `/recipe/<id>/cook`, one step per screen |
| Timer | Wecker, Countdown, Kurzzeitmesser | timer started from a time in a step |
| Uhr-App, Sperrbildschirm, Kurzbefehl | Wecker-App, Lockscreen, Shortcut | Clock app, lock screen, Shortcut: Apple's own German names |
| Nährwerte, „Pro Portion“ | Nährstoffe, Makros, Kalorien (as a heading) | nutrition values of one serving, one person's plate; never per recipe or per party (ADR 0031) |
| vom Tag | RI, Referenzwert, Tagesbedarf | share of the reference intake for one day (EU 1169/2011), a neutral number, never coloured |
| Nutri-Score-Methode; short „Nutri B“ in the list badge, „Nutri-Score“ as the name of the choice | offizieller Nutri-Score, Nutri-Score-Logo or its colours, gesund/ungesund | the letter computed with the Nutri-Score method; never presented as the official label |
| Selbst gemacht, „Selbst gemacht für …“ | Grundrezept, Basisrezept, Unterrezept, verknüpftes Rezept | a household recipe that stands in for an ingredient (stock, pesto) in every recipe; not „Grundzutaten“, which are salt, oil and flour ([plans/base-recipes-fit.md](../plans/base-recipes-fit.md)) |
| Portion abnehmen, „{Name}s Portion“ | aufteilen, splitten, Extraportion, separat kochen | one pot, and the affected person's portion is taken out before a late line goes in; the others keep the original ([features/split-portion.md](../features/split-portion.md)) |
| Test, Testtag, Pause; „ging gut“, „Beschwerden danach“ | Challenge, Provokation, bestanden, durchgefallen | one food or FODMAP group eaten over three days in rising amounts, then a pause; the person chooses the result ([features/reintroduction.md](../features/reintroduction.md)) |
| „Spielte noch etwas mit?“, „zählt nicht mit“; Alkohol, Schmerzmittel, Sport, Periode, Stress, Krank | Kofaktor, Auslöser (as a claim), Risiko, „wegen“ | a day mark in the diary: that day's meals are left out of the hints and the threshold offers ([features/day-marks.md](../features/day-marks.md)) |
| Geschätzt, „ca. 600–900 kcal“ | erkannt, berechnet, a single number | a dish and its values from a photo: always a range and always called an estimate |
| Teller | optimaler Teller, Tellermodell | the balanced-plate check (vegetables, protein, starch) |
| Texte: Normal / Einfach | Leichte Sprache, Plain Mode | the device setting for plain language ([features/display-settings.md](../features/display-settings.md), point 4) |

**Plain language (`Key.Plain`)**

With "Texte: Einfach" on, `Texts` shows a key's `.Plain` version where one exists. Only the
texts that decide what is safe to eat have one: the verdict meanings, the "why" lines, the
substitutes (sheet, short actions next to a line, step notes, also in cooking mode), the
disclaimer, "So bewerten wir" and the recipe list's empty states (the set is listed in
`PlainLanguageTests`; a new key there needs its `.Plain` in de, en, es, gsw-zh and gsw-be;
Swiss Standard German shows German plain with Swiss spelling). The notes of the substitutes come
from the knowledge base: their plain versions (`de.Plain`, `en.Plain`, `es.Plain`) sit next to the
translations in `names.json`, required for every note in `substitutions.json`; the dialects show
the German ones. A note without one is shown as it is. Rules for a plain version:
- One idea per sentence, about twelve words at most; split rather than join with commas.
- The app's own words (Ampel, Ersatz, die Liste, Passt / Mit Anpassung / Passt nicht); the
  verdict labels themselves never get a plain version.
- Everyday words for technical terms („Stoffe ähnlich wie Histamin“, not „biogene Amine“),
  numbers always with their unit.
- The same meaning: never drop a cause, a person or a limit; the disclaimer still says that
  "Passt" is no medical promise.
- Keep the placeholders of the normal text (CI checks it); "why" fragments stay lower case and
  without a full stop, `FlagText` joins them.
- A key that merely ends in `.Plain` would be picked up as a plain version: name other keys
  differently (`.Only`, `.Short`).

## Decisions (2026-12-06)

Approved direction: inviting, very intuitive, elegant, with character.
The unique selling point is the precise detection of intolerance problems per person
(histamine and lactose first, allergens, diets and more since),
so **the assessment is the heart of the UI**:

1. **Traffic light as the defining element.** In every list row directly below the title
   (dot + plain text; since the declutter of 2026-12-10 a card shows only photo, title,
   verdict and time, plus the scores a person chose and what is at home; the ingredients,
   taste notes and "Tolerated it?" wait on the recipe page). On the recipe page as the only
   colored panel right below the title, before ingredients and instructions.
2. **Plain text instead of color names.** „Passt / Mit Anpassung / Passt nicht“ instead of
   „Grün / Gelb / Rot“: says what it means for me, and also covers diets
   (vegan, vegetarian), for which „verträglich“ ("tolerable") would sound wrong.
3. **Substitutes at a glance.** For „Mit Anpassung“ the panel immediately shows „Sahne → laktosefreie
   Sahne“ ("cream → lactose-free cream") and which ingredients have no known substitute;
   for „Passt nicht“ the blocking ingredient. The detailed reasoning
   per ingredient („Warum diese Bewertung?“, "Why this assessment?") follows directly
   below, never hidden.
4. **For whom?** is always visible (page subtitle, panel); switching profile is
   one tap at the top right (native picker), the assessment per person is in the panel.
5. **Default filter „Passende“ ("Fitting").** The list first shows what I can eat;
   „Alle“ ("All") is one tap away.
6. **Calm stage.** Warm off-white/near-black, one accent (green unless the person picks
   another), typography with character (Fraunces), no decoration. Photos and traffic light carry the color.
7. **Native instead of website.** Bottom tab bar, large title, lists with hairlines,
   segmented control, switches. Dark mode automatic, selectable in the settings.
8. **Use the width.** On tablet and desktop the list becomes a photo grid and the
   recipe page two columns with an ingredient list that scrolls along (feedback:
   on desktop the width was barely used).
9. **Notice instead of a permanent footer.** "No medical promise" lives under
   settings → „So bewerten wir“ ("How we assess") and is linked in the traffic-light panel
   of every recipe page (feedback: don't always show it at the bottom). As soon as the app
   goes public: have it confirmed once on first start (CLAUDE.md, disclaimer requirement).
10. **Usable without JavaScript** (static SSR): filter, theme and profile are links
   or GET forms.
11. **Calm like an app (2026-12-07, the maintainer: "no flicker").** No click visibly reloads
   the page:
   - Every `<form>` carries `data-enhance`; Blazor then swaps only the changed part.
     The guardrail in the CI checks this.
   - `wwwroot/js/app.js` keeps the scroll position when you stay on the same page.
     It shows a subtle waiting state and prevents double submission.
   - The status page refreshes without reloading (`data-autorefresh`, no meta refresh); while a
     recipe is added it asks first and renders again only when there is more to see
     (`js/import-activity.js`).
   - Feedback the changed thing cannot show itself (section "Copy", "Feedback") appears as a notice
     at the bottom (`<Notice Toast>`), because the top of the page is often out of view then.
   - Fonts are preloaded. Page moves inside the app follow "Motion" (ADR 0077): they
     never wait for the server longer than `--nav-wait` and never fade the whole page.
12. **Navigation shows places, not actions (2026-12-07).** Tabs/top navigation only for
   areas where you spend time (recipes, settings; in future shopping, weekly plan,
   at most five). Adding a recipe is the round button beside the tabs (`.scan-btn`). Ratings follow
   updates on their own; „Neu bewerten“ ("Re-assess") only appears in the notice of a
   recipe whose rating is still old. A tab stays active on its subpages. Next step: PWA share target, so you can
   share from the Chefkoch app directly to DAOlicious.

Possible next steps: the ingredient list marks problematic rows directly (needs
the canonical name in `flags_json`, an ingest change); cooking mode with large type
and an awake screen (readability while cooking).
