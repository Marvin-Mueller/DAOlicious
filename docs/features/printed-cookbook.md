# Printed cookbook

`/cookbook` turns the household's favourites into a book to print or keep as a PDF: a cover, the
contents by chapter and one sheet per recipe. A card with the book's name (`CookbookCard`) leads there
from the top of the recipe list as soon as there is a favourite, and from the list with only the
favourites filter; a search or another filter hides it.

## How it works
1. **The favourites are the book.** There is no second list to keep. `cookbook.json` stores only
   what differs (`Cookbook`): name, dedication, look, purpose, the cover's recipe and the favourites
   that stay out. A new favourite is in the book at once, also when the choice was open on another phone.
2. **Chapters are the categories** (`CookbookBuilder.ChapterOf`): the app's own in their usual order,
   then the household's words, recipes without one last; by title within a chapter. A gift uses only the
   app's own: a household's word can name a person or an intolerance. The contents name
   recipes by number, not by page, for the reason in [menu-booklet.md](menu-booklet.md) point 3.
3. **Same paper as the menu.** Sheets, looks, own designs and melting photos are the menu's
   ([menu-booklet.md](menu-booklet.md) points 8 to 11); `PaperRecipes` makes the recipe for both. A look
   with a drawing has it on the cover, otherwise the cover shows a photo: the chosen one, else the
   first the household took itself, else the first there is. Only a chosen one is stored, so a later
   own photo can still become the cover. A gift that may not print the chosen photo shows the usual one
   and keeps the choice for "For us"; a recipe taken out of the book loses it with the next save.
4. **"For us"** prints for the default group, not for "Today for": today's guests must not change a
   book. Substitutes stand in place, with verdict, note, up to three more own photos and the source.
5. **"To give away"** says nothing about the household's health: no verdicts, no substitutes, no
   notes, no categories of its own; amounts and ingredients as written.
6. **Other people's recipes in a gift** (imported from a web address, or with a printed book named as
   source) keep only title and ingredients, those of the original. Their steps and photos belong to
   others and stay out: the sheet shows a QR code and the address, or names the book. A photo the
   household took itself prints. A recipe another household sent brings that household's photos along
   (`RecipeExtras.SharedFrom`), so none of its photos print; without an address or a book nothing leads to
   its steps either, so it stays out of the gift and the page says so.
   That also holds for a recipe of one's own that another household sent back, because the mark does not
   tell the two apart. At home such a recipe prints whole, like the recipe page does.
7. **At most 60 recipes** (`PrintedCookbook.MaxRecipes`), because a phone holds every photo at once
   to print it. The photos melt one after the other (`js/menu-photos.js`), and the print button waits
   for them (`js/print.js`). The page says when more were chosen.

## Not built
- **Ordering a bound book** through a print service: needs an account and costs money. The PDF can be
  taken to any print shop.
- **Page numbers:** browsers cannot fill them into the contents.
- **A photo-only page per recipe:** doubles the paper; more own photos stand below the text instead.
