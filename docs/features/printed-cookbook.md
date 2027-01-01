# Printed cookbook

`/cookbook` turns the household's favourites into a book to print or keep as a PDF: a cover, the
contents by chapter and one sheet per recipe. A card with the book's name and its real cover, small (`CookbookCard`), leads there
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
   with a drawing has it on the cover, otherwise the cover shows a photo of at least 800 px
   (`RecipePhotoFiles.FillsASheet`; the page, the bound book and the card on the recipe list ask the same): the chosen one, else the
   first the household took itself, else the first there is. Only a chosen one is stored, so a later
   own photo can still become the cover. Without such a photo the
   book suggests the festive drawing, so the cover is no empty sheet unless somebody picks the plain look by hand. A gift that may not print the chosen photo shows the usual one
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

## One sentence
"For Grandma's 80th, lavender, our summer recipes" fills in the whole book: title, dedication, look, whether it is a
gift, which favourites go in and whose photo is on the cover ([menu-booklet.md](menu-booklet.md) point 11 has the field).

1. **It chooses, it does not write recipes or layout.** `menu_design.py` picks the look from the fixed sets and the
   recipes from the numbered titles of the favourites; everything else is dropped.
2. **What it does not mention stays** (`CookbookStore.Follow`), so the same field takes changes: "without desserts".
3. **A gift stays a gift.** A sentence can turn "For us" into a gift, never back: only a person decides to print
   notes and verdicts again.
4. **One tap goes back** to the book before the sentence (`Cookbook.Before`), until something is changed by hand,
   also after the day's last sentence. A field that was being changed while the sentence was answered saves only
   itself: the forms carry what they showed (`CookbookEndpoints.ShownPrefix`), so the rest of the answer and the
   way back stay. Without an answer in between the whole form counts, so a choice taken back at once is the last word.
   A dish named only for the cover joins the recipes that are in the book by then (`BookWish.Joins`).
5. **Type only needs a photo.** When the look a sentence made has no drawing and the cover has no photo it may
   print, as in a gift of recipes from the web, the drawing that suits the title stands in
   (`Cookbook.MadeDesign`). It is not stored: "For us", or a photo of one's own, brings the photo back.
6. **Sent to Claude:** the sentence, the title, dedication and look in use, and only when the sentence asks for
   certain recipes also the favourites' titles. No verdicts, notes, people or photos.

## Ordering
"Order as a book" (`/cookbook/order`) makes a PDF a book printer accepts and leads to printers of the
household's country. The household orders and pays there itself: the app has no account, contract or
payment with any of them, and the links pay nobody.

1. **The server lays it out** (ADR 0100): `CookbookSheets` renders the sheets of `/cookbook`, the job
   `CookbookPdf` runs `daolicious_ingest.book_pdf` over them. A4 upright with 3 mm bleed on every side, fonts
   embedded, one recipe per sheet as on `/cookbook`, page numbers in the contents. The page count is a
   multiple of 4 and at least 16, which all listed printers bind; the pages that adds are for notes.
2. **One book per household** (`DraftStore.Cookbook`): the next one replaces it, and it goes with the other
   drafts after their lifetime. Ordering the same book again keeps it, finished or in the making; a changed
   one, such as the gift instead of "For us", replaces it, so nobody gets notes they meant to leave out.
   Tapped right out of an option, the order waits until that option is saved (`data-after-options`).
   The page shows a small book, with the name printed in it, that breathes while it is laid out and gets a tick when it is done.
   Photos that cannot be printed (too large to decode, or damaged) leave their place empty; the page says how many before the download.
3. **The printer reads the book.** For "For us" the page says so before the links, and names "To give away"
   as the way without notes and what somebody does not tolerate.
4. **Printers** (`BookPrinters`): the suggested one first. The country comes from the language of the app and
   the region the device names (`de-CH`); without either, both countries show. Printers that cannot bind
   that many pages stay out. Prices are "from about": read on the printers' pages on 2026-12-25.

| Printer | Countries | A4 hardcover | Pages | One copy | Shipping | Cover |
|---|---|---|---|---|---|---|
| [Bookfactory](https://pdf-to-book.bookfactory.ch/de) | CH (suggested) | glued | 16 to 400 | from CHF 34.10 | CHF 5.90, from CHF 50 on 8.90 | designed online |
| [epubli](https://www.epubli.com/buch/kochbuch-drucken) | DE (suggested), CH | glued | 36 to 980, adds blank pages itself | 17 to 18 € for 40 to 60 pages, 20 of them in colour | 2.95 € in Germany, 9.95 € abroad | designed online |
| [viaprinto](https://www.viaprinto.de/hardcover-buch-drucken) | DE | glued or sewn | 28 to 300 | shown when ordering | included | a file of one's own |

Left out: CEWE (takes only its own InDesign template, no plain PDF), BoD (5 mm bleed), WIRmachenDRUCK
(from 80 pages), drucks.ch (from 48), printu.ch (from 200 copies), print24 (from 40), myBuchdruck and Lulu (a cover file with
a spine width of one's own). Ordering inside the app would take a partner contract and payment.

A book for the household itself and those close to it is private use, also when a printer makes the copies
(Swiss Copyright Act, art. 19); selling it is not, and the page says so. The gift keeps its stricter rule
from point 6 above.

## Not built
- **A photo-only page per recipe:** doubles the paper; more own photos stand below the text instead.
