# Cookbook pages: design (wish 40a)

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 40a
(`cookbook-design`), direction 40 of [big-directions.md](big-directions.md#40-cookbook-pages).
Decision: [ADR 0059](../adr/0059-book-source-as-a-household-detail.md).
Mock-up: [`docs/design/mockups/cookbook.js`](../design/mockups/cookbook.js).

## Problem and benefit
Many of a household's safe dishes come from its own cookbooks. Photographing a page
already gives a rated recipe (ADR 0011), but afterwards the recipe has no source: the
"Original" button is missing, the print has no source line, and a month later nobody
remembers which book and page it was. Naming the book where the link would be closes that
gap, and it marks the recipe as book text that stays in the household.

## Alternatives considered
- **Book as a column in `recipes.db`**, **a pseudo URL in `source_url`**, **an ISBN
  catalogue**, **the LLM filling title and author**: see ADR 0059, "Rejected alternatives".
- **A note instead of fields:** works today ("aus Ottolenghi, S. 42" in the note) but is
  not shown where the source belongs, not offered again for the next page of the same book
  and cannot keep the recipe out of 17e.

## Fit (developer.md 4b)
1. **Flow and navigation:** the book is entered where a photographed recipe is checked
   anyway (draft check page, after the times and servings) and changed on the edit page;
   it is shown where the "Original" link sits on the recipe page and in the print foot. No
   new page, tab, header button or settings section.
2. **Concepts:** no new store or list: `RecipeExtras` (ADR 0012) gains `Book`; "earlier
   books" are read from the same file. The source line replaces the link for exactly the
   recipes that have no link. 17e's household share checks one more condition.
3. **Design system:** `.field`, `.input`, `.field__hint`, the `details.more` disclosure, the
   `book` icon and `.recipe__meta` exist. The title field uses a native `datalist` for the
   earlier books (no new component). The source line is a `.recipe__meta` line with an
   icon, as the translation hint above it. Nothing new for the catalogue.
4. **Code architecture:** fields as a component `RecipeBookFields.razor` next to
   `RecipeTimesFields` (both pages use it); the line as `RecipeBookSource.razor`; a pure
   `BookReference` record (clean, limits, display text) in `Recipes/`; the save job writes
   the extras after the import (`ImportJobs` already knows the recipe id). The ingest only
   adds an optional `book_page` to the read-out; `import_draft` ignores `book`. Runtime
   stays read-only, no network.

## Design
- **Draft check page** (photo and PDF drafts; text and social drafts too, a pasted text can
  come from a book): below servings a collapsed `details.more` "Aus einem Buch?" with
  fields "Buch" (required once the group is used, datalist of earlier titles), "Autorin
  oder Autor" (optional), "Seite" (optional, text so "42–43" works). If the read-out found
  a printed page number, the group opens with "Seite" filled in and a hint "Von der Seite
  gelesen, bitte prüfen."
- **Edit page:** the same group, open when a book is stored; clearing the title removes it.
- **Recipe page:** in the actions row, instead of the "Original" button (which only shows
  for a link), a quiet line: book icon, "Aus «Titel»" + " von Autor" + ", S. 42" as far as
  known. Not a link.
- **Print:** foot "Quelle: Titel, Autor, S. 42". **Share text:** title, ingredients and
  "Aus «Titel» …, S. 42. Die Zubereitung steht im Buch." instead of steps and link.
- **17e:** the household section of the share sheet shows "Rezepte aus Büchern bleiben in
  deinem Haushalt." instead of the target picker; the endpoint refuses such a recipe too.

Texts (draft wording, de): "Aus einem Buch?", "Buch", "Autorin oder Autor", "Seite",
"Von der Seite gelesen, bitte prüfen.", "Aus «{0}»", " von {0}", ", S. {0}",
"Die Zubereitung steht im Buch.", "Rezepte aus Büchern bleiben in deinem Haushalt."
All as keys in de, en, es, gsw-zh, gsw-be in 40b.

## Stage (40b `cookbook-source`)
One PR: `BookReference` + `RecipeExtras.Book`, the two components, draft/edit wiring and
the save job, recipe page line, print foot, share text, 17e guard (if 17e has landed,
otherwise a note for its PR), `book_page` in the photo read-out prompt and parser, help
answer in "Rezepte importieren", changelog fragment and a short tour on the draft group.

## Test strategy (for 40b)
- Unit: `BookReference` (trim, limits, empty title means none, display text per language).
- Web: draft save with book writes the extras; edit clears it; recipe page shows the line
  and no "Original" button; share text has no steps; 17e refuses a book recipe.
- Python: read-out parser keeps a printed page number, ignores anything else.
- E2E (phone): open the group on a draft, pick an earlier book from the list, save, see
  the line on the recipe page.

## Risks
- People expect the app to know the book's other recipes: the datalist and a later search
  answer that; the line never claims more than what was typed.
- Copyright: the text of a cookbook page stays inside the household by design (point 4 of
  the ADR); the app never publishes recipe texts (ADR 0011, 17e).

## Acceptance criteria (design stage)
ADR 0059 accepted, this plan with fit, stage and tests, mock-up of the draft group and the
recipe page line in light and dark using live tokens.

## Out of scope
Search or filter by book, book covers, ISBN lookup, matching the same page across
households, meal-kit cards (40c is a help line of its own).
