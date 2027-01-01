# Small ingredient icons

A small drawing beside each ingredient line in the cooking mode ("Zutaten bereitlegen" and each step's "Dafür brauchst du"), so the eye finds "the garlic" by
its shape before reading it. 124 own line drawings in one sprite; lines that match none stay
plain. Mock-up: [`docs/design/mockups/ingredient-icons.js`](../design/mockups/ingredient-icons.js).

## Where it lives

- Only where a line is read while cooking: `AmountLine` renders the icon column for the
  cooking mode, and the shopping list shows it between the box and the name (`ShopItem`), where the
  eye looks for the next item on the shelf. **Not** on the recipe page, whose ingredient table stays amount and name (redesign), nor on the week plan, recipe cards, the diary or printed lines
  (print hides the column). One exception: the overview of a printed menu
  ([menu-booklet.md](menu-booklet.md)) shows up to seven of its ingredients' icons under the
  title, as an ornament. There they replace a photo, which costs ink and not every recipe has; they
  mark no line, so none of the reasons against them in lists applies. Two more: the learned taste on
  the person page ([rating.md](rating.md)), where the picture is the content and grows with the liking, and the history
  ([history.md](history.md)), which shows up to four as the picture of a row that has no photo. No setting to turn it off: the icons are quiet and carry no
  meaning of their own.
- A list where no line has an icon gets no column (`.list:has(.amount-line__icon)`); a
  line without an icon in a list with icons keeps an empty slot, so names stay aligned.
- On a two-row line (substitute note) the icon sits on the
  name's first line. A ticked line dims its icon with the line.
- A swapped line (adapted view, ADR 0034) shows the substitute's own icon, never the
  original's; none when the substitute has none.
- Decorative only: `aria-hidden`, no title, never a tap target. Screen readers read the
  line as before.

- **In colour** (`img/foods.svg`, same ids and drawings, filled): only where the drawing is the picture itself, in the
  cooking mode's tiles and step pictures ([cooking-mode.md](cooking-mode.md)). A new icon needs both files.

## How it is stamped

- Ingest only (CLAUDE.md core principle): `ingredient_icons.py` matches the line against
  `ingest/daolicious_ingest/ingredient_icons.json` and stores an optional `icon` id on each
  line in `ingredients_json` and on each substitute in `flags_json` (data contract:
  `docs/data-contract.md`). The runtime only reads the id; no matching, no lookup.
- Stem rules of the department matcher: the head of a German compound decides, the
  longest stem wins, stems of one or two letters and stems marked with "=" match whole words only. The canonical
  name decides, else the raw line's head (up to the first comma, bracket or joining word,
  so "in kaltem Wasser eingeweicht" never picks the water). A generic canonical name
  ("gemüse allgemein") gives way to the raw head. A bare "Paprika" measured in spoons or
  pinches is the spice and gets none.
- `none` stems win like any other but give no icon: they block known traps ("Tomatenmark"
  is no tomato, "Kartoffelsalat" no lettuce, "Demi-glace" no ice cream, "Pflanzenkohle"
  E 153 no cabbage). A `none` stem on the canonical name ends the search.
- The rules stamp hashes the JSON, so a vocabulary change re-stamps every stored recipe on
  the next start (`rerate`, ADR 0019) without a backfill.

## On the shopping list

- The list holds names, not recipe lines, so a line takes the icon stored for the same name:
  canonical name, the recipe's own wording, its translations and the substitutes
  (`IRecipeQuery.IngredientIcons`, one read of stored columns, kept until the database changes;
  `ShoppingIcons`). That covers typed items and restocked staples too, and nothing is stored on the list.
- Whole names only, plus "Bio" in front and the plural in "-n": "Milchreis" is no milk, "Kohle"
  no cabbage. A name whose lines carry different icons, or none, gets no icon.
- Without an icon (household goods, rare foods) a small dot keeps the place, so the names line up.
- The box stays what is ticked and the whole row is its target; the drawing is no control.

## Drawing rules

- 24 grid, stroke 1.5, round caps and joins, no fill, `currentColor` in `--color-text-2`;
  1.25em (20 px on the recipe page). One colour only, so the icon never competes with the
  verdict dot, the substitute mark or the accent.
- Draw what a person picks up in the kitchen, recognisable at 20 px. One icon may serve a
  family that looks alike in the hand (one wedge for hard cheeses, one sprig for leafy herbs,
  one can for canned goods, stone fruit, grain, "sauce bottle" for soy, fish and Worcester
  sauce, "jar" for pesto, nut butters and mayonnaise, "sachet" for baking powder and vanilla
  sugar). Herbs that sit side by side in many recipes are split so the lines stay apart:
  basil (also mint, sage), rosemary (also thyme), dill, chives, the parsley sprig for the rest.
- Never a generic spice jar: spices stay plain apart from those picked up as such (cinnamon
  stick, vanilla pod, star anise, bay leaf), plus salt and pepper.
- Own drawings only: no photos, no third-party icon sets.
- Every batch is checked on a contact sheet at 20 and 40 px, light and dark, before it
  ships. Look-alikes that failed there and were dropped instead of shipped: a rhubarb
  (read as a lollipop, rhubarb joins the celery stalks), a lettuce head (read as a bowl,
  salads stay on the leaf), a separate ham (would look like the steak).

## Coverage and limits

- `test_ingredient_icons.py` keeps the sprite and the vocabulary in step and pins at most
  5 % plain lines over the demo recipes and the golden recipe fixtures; what stays plain
  there is spice powders, pastes and generic "Gemüse".
- Before a vocabulary change ships, run the matcher over every name of the full SIGHI list
  and the knowledge base names and read the diff: that is how the false friends above were
  found (Kirschwasser was no water, "-ente" caught "Kamillentee").
- Some families share an icon by design; a wrong icon is worse than none, so the
  vocabulary prefers precision.

## Rejected

- Photos per ingredient (commercial recipe apps do this): own line drawings fit the app's
  style, work in light and dark and need no third-party images.
- Icons on the week plan, cards or printed lines (the ornament on a printed menu is
  the exception above), colour or filled icons, icons for
  steps or techniques, a switch to turn them off.
