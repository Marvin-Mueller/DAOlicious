# Menu to print

`/week/menu` turns the week plan into paper (or a PDF through the print dialog): an overview
by day, one sheet per recipe and the shopping list.

## How it works
1. **The menu is the plan.** Dishes come from the planned meals of the chosen days; there is no
   second list to keep. The printer button of `/week` opens the week, cut to the days that
   have dishes (from today on, while any are left). "Menu card" on an occasion
   ([occasions.md](occasions.md)) opens only that meal as a card with its courses; the link shows that
   card itself, small (`MenuTile`). A day with several dishes at one meal has the same tile for the
   whole day, lunch and dinner alone do not.
2. **The address holds the choice** (`from`, `to`, `occasion`, `title`, `show`, `design`, `tolerance`). A menu
   covers at most 14 days (`MenuRange`). When the two days cross or lie too far apart, the one
   just changed stays and the other moves along (`was` carries the first day shown before).
   Without a typed name it takes the first occasion's, shown as a placeholder only, so the
   name keeps following the days. The shopping list belongs to its area (ADR 0078).
3. **One sheet per cooking.** Leftovers and the same dish for the same people share a recipe;
   another party gets its own, because substitutes and amounts differ. The overview names
   recipes by number, not by page: a long recipe may run onto a second page, and
   browsers cannot fill in page numbers.
4. **Same words as the recipe page:** substitutes in place with "instead of …", left-out
   lines, lines without data, an old rating. An accepted written version prints its lines and
   steps, but the verdict stays the recipe's own and a note names what was replaced. The page
   never asks for a written version. A dish that does not suit everyone eating from its
   cooking, leftovers included, says so while the verdicts print (point 9): on its recipe sheet, and on the overview when it has none there (no recipes printed, or cooked on a day outside the menu). The shopping list keeps the notes of
   `/shopping`, above all "buy it on the cooking day", with the day's name instead of "tomorrow",
   but not the lines the sheets leave out (`ShoppingEntry.LeftOut`). In a step the substitute comes first, "coconut milk (instead of cream)": an arrow as on the screen reads like two things to add.
   A portion taken out for one person ([ADR 0076](../adr/0076-split-point-per-line.md)) is said at the step that adds the
   line; no written version prints then ([split-portion.md](split-portion.md)). A substitute that
   helps only some of the table is named with whom it helps.
5. **Whole portions:** a sheet names the portions its amounts make, rounded up like the
   shopping list; for a recipe without known portions it says how many times to cook it. Who eats twice from one cooking counts twice. A dish from an earlier
   cooking says so on the overview, and the sheet of a cooking that is partly kept says how to
   freeze and thaw it when someone eating it is histamine-sensitive.
6. **Paper:** a sheet is laid out once, at A4 in millimetres and points, and the preview is that
   sheet scaled to the screen, always light. The page has no margins of its own (`@page`), so photos and
   drawings run to the edge; a printer that cannot print there crops or shrinks the
   sheet, which only leaves a white frame: text keeps 10 mm from every edge, also on the pages a sheet runs onto (`box-decoration-break: clone`; not checked in Safari, which may print the next page of a very long overview or ingredient list from the edge). No sheet has a full-page fill, and
   nothing uses CSS gradients, masks or transparency: Apple's PDF viewer showed such a fade as solid pink.
7. **Saved menus** (`saved-menus.json`, `SavedMenuStore`): "Save" keeps the shown dishes under a name,
   as days after the first one, with the occasions' names and times. "Plan" puts them into the
   week from a chosen day on, for the people cooked for right now (its sheet names them): a menu stores no people, so
   substitutes always fit who is at the table. Meal-prep and freezer links are not kept, those
   dishes come back as cooked fresh. The first day can be chosen so that
   the whole menu lies in the plan's window. A dish whose recipe is gone or in the trash, or whose
   day is full, is named as not planned. An occasion only comes along when one of its
   dishes was planned, so it never names a dinner that was there before. The same name replaces.
   The week's button also shows for an empty week once a menu is saved.
8. **Designs** (`MenuDesign`): plain, festive, Christmas, birthday and summer. A design is
   data only, picked from fixed sets: palette, ornament and lettering. The layout, the
   text, the verdict and the substitutes stay the same in every one, so nothing gets hard to
   read, also in black and white. The name of the menu suggests the design, then the
   occasion's day; only a design picked by hand stands in the address, so the suggestion keeps
   following the name. The picker shows the first sheet of this very menu or book in every look, not a
   symbol for it. That sheet also opens the page: a tap on it leads to what can be changed by hand,
   which stays folded away ("Adjust").
9. **Verdicts on paper are a switch** (`tolerance`): on with the recipes, off on a card for the
   table. The disclaimer prints once and only with verdicts: on the first recipe, at the end of its text when that runs over several pages, or on the overview when no recipe follows. Substitutes and
   left-out lines always print, or someone cooks the wrong version. With the switch off, the
   page (not the paper) names dishes that do not suit everyone. The address carries the
   default that was shown, so only a switch moved by hand counts as a choice.
10. **One picture per sheet, and it leads:** a recipe opens with its photo, edge to edge at the top,
    taking the height the text leaves free, and melts into the paper towards the text. The fade is drawn into
    the picture itself (`js/menu-photos.js`) and ends in the paper's white. A dark photo (its lower
    corners decide) would turn to grey fog on the way: it runs into its own dark instead, and the name stands on it in white; on a book's cover, where the name stands below on the paper, it keeps its straight edge. A long recipe (over 20 lines) has photo and ingredients on
    one sheet and the steps on the next. A photo narrower than 800 px takes the top right
    corner instead of blurring, and melts towards the name beside it as well; the overview takes the next dish with a large one (`RecipePhotoFiles.FillsASheet`, so the tile in the week agrees). Without a photo the design's drawing takes the corner, in the plain
    design the recipe's number, large; short recipes get larger text. The overview has the drawing, or
    in the plain design the first dish's large photo. The card for the table has no photo, in the plain
    design its day as the number. Printing waits up to four seconds for photos still loading or melting. Without script a photo ends in a straight edge.
11. **One sentence designs it** (`MenuOwnDesign`, `menu-designs.json`, `MenuDesignStore`): the field right below the
    first sheet takes "Grandma's 80th, lavender" and later changes such as "less playful"; examples are there to
    tap. A background job (`DesignMenu`, `menu_design.py`) asks Claude for a title, a palette, an ornament, a
    lettering and a short name; the look comes from the fixed sets only, so it prints as safely as the app's.
    Sent are the sentence, the title and the look in use, and the job's folder is deleted afterwards. The
    address names the design before it exists: the page waits with light passing over the sheet, then shows
    it, or says that it failed and keeps the look there was. "Undo" goes back to the look and title before. The address
    carries the look before (`before`) as long as the job (`designing`).
    The job's id stays in the address while the options are changed or the menu is saved. A household keeps
    the latest five (the page names the one the next replaces) and sends at most ten sentences a day, menu and
    cookbook together. Without a Claude key, or once the ten are used up, there is no field;
    what became of the last sentence and "Undo" stay.
    In the cookbook it fills in more: [printed-cookbook.md](printed-cookbook.md), "One sentence".

## Rejected alternatives
- **Freely generated page layouts:** too easy to end up unreadable or cut off by the printer.
- **A server-made PDF:** the print dialog already saves a PDF on every platform. Only a book from a
  printer needs one ([printed-cookbook.md](printed-cookbook.md), "Ordering", ADR 0100).
- **A boxed photo with rounded corners:** looks like a web card on paper.
- **A straight edge between photo and paper:** too hard next to the quiet type.
- **A fade as CSS mask or gradient:** depends on the PDF viewer (point 6).
- **A dark photo fading to white:** a grey veil over the dish.
- **A torn or cloudy edge:** compared on four photos; it draws the eye away from the dish.
