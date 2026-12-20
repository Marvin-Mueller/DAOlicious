# Small ingredient icons (wish 51a)

Status: stage 1 live (51b: ingest stamp and the first 40 icons); stage 2 (51c, icons 41 to 93) in review, 51d open, 2026-12-20. Origin: automatic, backlog entry 51a
`ingredient-icons-fit` (decided 2026-12-11).
Mock-up: [`docs/design/mockups/ingredient-icons.js`](../design/mockups/ingredient-icons.js)

## Problem and benefit

While cooking, a person looks for "the garlic" in a list of eight lines that all look alike:
a number, a unit, a word. A small drawing of each ingredient lets the eye find a line by its
shape before reading it, above all in the cooking mode where the phone lies on the counter.
Commercial recipe apps reviewed hands-on (2026-12-10) do this with photos; we draw our own line icons, in the style of the setup guide
art, so they fit the app and work in light and dark.

## Stages

| Stage | Slug | What | State |
|---|---|---|---|
| 0 | `ingredient-icons-fit` | This plan and the mock-up with phone screenshots | done (#608) |
| 1 | `ingredient-icons` | Ingest stamps `icon` per line and per substitute; sprite with the first ~40 icons; icon column in `AmountLine` on the recipe page and in the cooking mode; design catalogue entry | done (#625) |
| 2 | `ingredient-icons-more` | Icons 41 to ~100 (vocabulary and sprite only, contact sheet light and dark) | in review |
| 3 | `ingredient-icons-rest` | Icons ~101 to ~150, coverage check on the demo and fixture recipes | open, after 2 |

Stages 2 and 3 change no code: a new stem list and new symbols. The ingest's rules stamp
hashes its JSON files, so every stored recipe is re-stamped on the next start (`rerate`,
ADR 0019), with no backfill of its own.

## Fit

- **Flow:** no new place. The icon is part of an ingredient line wherever a line is read
  while cooking: the recipe page's ingredient list and the cooking mode (prepare screen
  "Zutaten bereitlegen" and each step's "Dafür brauchst du"). Both already render lines
  through `AmountLine` (49f), so one change serves both.
- **Not** on the shopping list (rows are grouped by department and merged across recipes;
  the department heading already does the finding), the week plan, recipe cards, the diary
  or paper (print hides the column). Decided here so the decluttered pages (`ui-declutter`,
  2026-12-10) stay calm; can be revisited after the maintainer has used it.
- **Concepts:** no new term, setting or store. The icon is one more field the ingest stamps
  on a line, exactly like `department` (ADR 0024): the same stem vocabulary rules (head of
  the compound decides, longer stem wins), the same per-substitute stamp. No switch to turn
  icons off: they are quiet and carry no meaning of their own.
- **Design system:** a new building block "Zutaten-Icon": a third column in `AmountLine`
  between amount and name, the drawings in their own sprite (not in `Icon.razor`, which
  stays the UI's control icons). Added to `docs/design/README.md` and `/design` in stage 1.
- **Architecture:** ingest-side matching, runtime only reads a stored id (CLAUDE.md core
  principle). No new project, dependency or store kind: an optional field in
  `ingredients_json`, documented in `docs/data-contract.md` like `department`, `basic` and
  `tastes`; no schema bump, no ADR (no structural decision).

## Design

### Look (from the mock-up screenshots)

- **Size 1.25em** (20 px on the recipe page, larger with the cooking mode's type), on the
  24 grid of `<Icon>` but with **stroke 1.5** (1.75 looks heavy at 20 px), round caps and
  joins, **no fill**, `currentColor` in `--color-text-2`. One colour only: the icon never
  competes with the traffic-light dot, the substitute mark or the accent.
- **Placement:** a fixed column between the amount and the name
  (`grid-template-columns: <amount> 1.25em 1fr`). The names still start at one edge; the
  flag dot stays at the amount column's left edge as today. On a line with a second row
  (substitute note "statt Rahm", "Weglassen oder sparsam") the icon sits on the name's
  first line (`align-self: start`, centred on `1lh`), not in the middle of the row.
- A list where no line has an icon gets no icon column at all (class on the list), so a
  recipe without matches looks exactly as today. A line without an icon in a list with
  icons keeps an empty slot, so names stay aligned.
- **Ticked line** in the cooking mode: the icon dims with the line (opacity of the done
  state), it is not struck.
- **Swapped line** (adapted view, ADR 0034): the substitute's own icon ("Kokosmilch": can),
  never the original's; no icon when the substitute has none. A left-out line is not shown,
  so it has no icon.
- **Decorative only:** `aria-hidden="true"`, `focusable="false"`, no title; the text
  carries the meaning. Never a tap target.

### Drawing rules

- Draw what a person picks up in the kitchen, recognisable at 20 px: tomato with calyx,
  garlic bulb, cheese wedge with holes, butter block, cream carton, crème fraîche tub, oil
  bottle with a drop, egg, onion, potato with eyes, farfalle for pasta.
- An icon may serve a family when the things look alike in the hand (one wedge for hard
  cheeses, one sprig for leafy herbs, one can for canned goods), never a generic jar for
  all spices (it would not help to find a line): only salt and pepper get icons there.
- Own drawings only (like `GuideArt.razor`): no photos, no third-party icon sets or art.
- About 150 icons for the most common ingredients; the rest stay plain.
- Every new batch is checked on a contact sheet at 20 and 40 px, light and dark (mock-up
  state `sheet`), before it ships.

### Data

- The vocabulary lives in the ingest package (not in `data/`),
  `ingest/daolicious_ingest/ingredient_icons.json`: `{ "icons": { "<id>": ["<stem>", …] },
  "none": ["tomatenmark", …] }` (`none` holds stems that must win over a shorter stem but get
  no icon: "Tomatenmark" is not a tomato).
- The matcher reuses the department matcher's stem logic (moved to a shared helper; head of
  a German compound, plural endings, short stems whole words only). It reads the line's
  canonical name, then the head of the raw text (up to the first comma, bracket or joining
  word such as "und", "für", "in", so a preparation note like "in kaltem Wasser eingeweicht"
  never picks the icon). A generic canonical name (`gemüse allgemein`, found on "Zwiebel" and
  "Zucchini" in the demo data) is skipped when there is a raw line, so the line's own word
  decides (and gives no icon when it matches nothing). A bare "Paprika" measured in spoons or
  pinches is the spice and gets none.
- Stamped as optional `icon` (string id) on each line in `ingredients_json` and on each
  substitute (suggestion and alternatives) in `flags_json`, also on written variants and own
  versions (both are written by the ingest). The id is language-independent, so a translated
  line keeps its icon.
- Runtime: `RecipeIngredientDto.Icon` and `SubstitutionDto.Icon` (nullable); a reader that
  ignores them shows the line as before. No lookup, no matching at runtime.

### Assets

- One SVG sprite, `wwwroot/img/ingredients.svg`, one `<symbol id="…">` per icon, drawn with
  `stroke="currentColor"` (the colour comes in through `<use>`). About 150 × 300 bytes, a
  few KB gzipped, loaded once, cached by the service worker for offline mode.
- `IngredientIcon.razor` renders `<svg class="amount-line__icon" aria-hidden="true"><use
  href="img/ingredients.svg#<id>"/></svg>`; `AmountLine` gets an `Icon` parameter.
- A test keeps the sprite and the vocabulary in step (every id in the JSON has a symbol,
  every symbol is used).

## Test strategy

- Python: golden tests for the matcher (compound heads, `none` stems, generic canonical
  names skipped, substitutes stamped), the vocabulary loads and has no duplicate stem.
- C#: bUnit-style render test of `AmountLine` with and without an icon (column class,
  `aria-hidden`, empty slot), the sprite/vocabulary test above.
- E2E: no new control, so no interaction test; the existing recipe page and cooking mode
  specs must stay green (names, ticks, adapted view).
- Visual: phone screenshots light and dark of the recipe page and the cooking mode with a
  swapped and a flagged line, one other accent.

## Risks

- **Clutter:** icons on every line could undo the declutter. Mitigated by one muted colour,
  20 px, no icon on other pages, no column when nothing matches.
- **Wrong icon** (a stem catching the wrong compound) is worse than none: the vocabulary
  prefers precision, `none` stems block known traps, golden tests cover them.
- **Drawing quality:** 150 drawings by hand vary. Contact sheet per batch, one stroke rule.

## Acceptance criteria

- A recipe with common ingredients shows a drawn icon beside most lines on the recipe page
  and in the cooking mode, light and dark, at 390 px without horizontal scrolling.
- Names stay aligned; flag dots, substitute marks and notes look as before.
- A swapped line shows the substitute's icon; a recipe without matches looks as today.
- Screen readers read the line exactly as before.

## Out of scope

Icons on the shopping list, week plan, cards or print; colour or filled icons; a setting to
turn them off; photos; icons for steps or techniques.

## Mock-up screenshots (2026-12-12, demo data, 390 px)

Recipe page light (gratin, swapped "Laktosefreier Rahm") and dark (pasta), cooking mode
light (pasta, swapped "Kokosmilch", flagged garlic) and dark (gratin), contact sheet of the
22 draft icons light and dark. Self-critique applied in the mock-up: the zucchini first read
as a paper clip (redrawn rounder with a stalk); the icon sat in the middle of two-row lines
(moved to the name's first line); the matcher caught "Crème fraîche" from the "statt …"
note of a swapped line (shipped stamps avoid this by design: the substitute's own icon).

## Stage 1 as built (2026-12-12)

- 40 icons: the 21 mock-up drafts (the crème fraîche tub became `tub` and serves quark,
  yogurt, cream cheese and sour cream) plus milk, flour, sugar, bread, apple, banana,
  mushroom, fish, meat, bell pepper, cucumber, broccoli, leaf (salads, spinach), chili,
  avocado, pea pod, nut, wine and water.
- The column is pure CSS: `.list:has(.amount-line__icon)` gets the third column and the name
  always takes the last one, so no list has to know whether its lines have icons.
- No `item` fallback: lines carry no German shopping term at ingest time. Canonical name,
  then raw text; a `none` stem on the canonical name ends the search ("Paprikapulver" never
  falls back to "1 TL Paprika").

## Stage 2 as built (2026-12-20)

- 53 new icons (93 in all): orange, berry, cherry, grape, pear, stone fruit (peach, apricot,
  plum), pineapple, mango, melon, kiwi, fig, pomegranate, coconut; ginger, leek (also spring
  onions), celery, eggplant, pumpkin, cabbage, kohlrabi, bean, lentil, beetroot, radish,
  asparagus, fennel, artichoke, olive, corn; sausage, bacon, shrimp, mussel, tofu, mozzarella;
  grain (oats, spelt, millet, couscous, polenta), seeds, yeast, dough (rolling pin),
  chocolate, cocoa (pod), vanilla, cinnamon; coffee (bean), tea, juice, beer, broth, vinegar,
  sauce bottle (soy, fish and Worcester sauce), mustard, jam, syrup.
- Existing icons gained stems: plant drinks and kefir (milk), margarine and ghee (butter),
  turkey (chicken), ham (meat; no icon of its own, it would look like the steak), anchovies
  (fish), feta and halloumi (cheese), ricotta (tub), almonds, cashews, pistachios and pine
  nuts (nut), chives, wild garlic and cress (herb), parsnip (carrot).
- "Mais" moved from the can to the corn cob; "Granatapfel" and "Kokosnuss" left `none` for
  their own icons.
- New `none` traps found by running the matcher over every name of the full SIGHI list:
  Kirschwasser (no water), Wacholderbeeren (a spice, no berry), Meerrettich, Pflanzenkohle
  (E 153, no cabbage), Gelborange (E 110, no orange).
- Spices stay plain apart from the cinnamon stick and the vanilla pod, which a person picks
  up as such; no generic spice jar.
