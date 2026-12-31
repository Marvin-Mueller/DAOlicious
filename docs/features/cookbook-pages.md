# Cookbook pages: the book is a household detail of the recipe, not a source URL

> How the feature works and why (wish 40), live since stage 40b. Formerly ADR 0059 (2026-12-08), then a plan; it keeps its numbered points.

## Context
Wish 40 (direction 40 of [big-directions.md](../plans/big-directions.md#40-cookbook-pages)):
households photograph pages of their cookbooks. Reading them already works (photo and PDF
import into a reviewed draft, ADR 0011), but the recipe then has no source at all
(`source_url = "manual"`), so nobody finds the original page again, and nothing says that
the text belongs to a book. Recipes live once in `recipes.db` and join households by
membership (ADR 0036 decision 5); 17e sends a recipe to another household as a membership
plus copied extras. Plan: [`docs/features/cookbook-pages.md`](cookbook-pages.md).

## Design
1. **Where it is stored:** the book reference (`Book`: title, author, page; title required,
   the rest optional, plain text with the same length limits as other short fields) is a
   field of the household's `RecipeExtras` (ADR 0012), next to note and photos. It is what
   the household knows about its copy, not something the ingest derives, so it does not go
   into `recipes.db`: no schema change, no `flags_version`, re-rating keeps it, and
   `source_url` keeps its meaning (an address or `manual`). The household's earlier books
   are the distinct `Book.Title` values of its extras (no book list of its own).
2. **How it gets there:** the draft check page (`DraftReview`) of a photo or PDF draft gets
   a closed-by-default "Aus einem Buch" group with the three fields; the title offers the
   household's earlier books. The draft JSON carries `book`; the save job writes it into
   the extras once the import reports the recipe id (the ingest ignores the key). The
   photo read-out (ingest, one call that already runs) may suggest the page number when
   one is printed on the page; it is only a pre-filled field the person checks, never
   saved unseen. Existing recipes get the same group on the edit page (`EditRecipe`).
   A certain reading is stored without the check page
   ([ADR 0095](../adr/0095-one-scan-for-everything.md), decision 15); its book is then entered on
   the edit page.
   Addendum 2026-12-12: for the household's own texts (photo and text drafts, and on the
   edit page recipes that are edited in place) the group is "Woher stammt es?" and starts
   with a "Link" field (any address; the platform shows in it), stored as `source_url`.
   Pages and posts keep their own address, so they show only "Aus einem Buch?".
3. **Where it is shown:** on the recipe page in the place of the "Original" link, as a
   quiet line with a book icon ("Aus «Titel» von Autor, S. 42"), no link; in the print
   foot as the source; in the share text instead of the source link.
4. **Private to the household:** a recipe with a book reference is not sent to another
   household (17e): the share sheet shows a one-line hint instead of the household
   section. The plain-text share gives title, book reference and ingredients, not the
   steps ("Die Zubereitung steht im Buch"). The book's text and photos never leave the
   household through the app; the traffic light, verdicts and runtime path are untouched.

## Consequences
- 40b is a web-only stage plus one optional key in the photo read-out; no migration, the
  extras file gains an additive field (missing = no book).
- Two households that photograph the same book page get two own rows, as today for
  photos (ids from the draft folder); nothing is matched across households.
- Search by book ("everything from this book") can later read the same field; not in 40b.

## Rejected alternatives
- **A `source_book` column in `recipes.db`:** the row is shared by every household that has
  the recipe; the book is household knowledge and must not travel with a membership.
- **A pseudo URL in `source_url` (`book:Title#42`):** every reader of `source_url` (share
  text, print, re-rating, refresh) would need a special case.
- **A book catalogue (ISBN lookup, cover images):** network at runtime or a new store and
  service for little gain; a typed title with suggestions is enough.
- **Letting the LLM fill title and author on its own:** wrong guesses would go unseen;
  only the page number is suggested, and only into a field the person checks.

## Amendment (2026-12-08, wish 40b, live)
Building 40b changed two details:
- The draft keeps the book in `book.json` next to `draft.json`, not as a key inside it: the
  ingest never reads or rewrites it, and the save job copies it into the extras once the
  recipe has its id.
- The page number suggested by the photo read-out and the 17e guard (no sending of a book
  recipe to another household) are not in 40b: the read-out change is ingest work of its
  own, and 17e (#334) was still open; both are noted for later.

## Design stage plan

From the design stage (Cookbook pages: design (wish 40a)).

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 40a
(`cookbook-design`), direction 40 of [big-directions.md](../plans/big-directions.md#40-cookbook-pages).
Decision: [plans/cookbook-pages.md](#design).
Mock-up: [`docs/design/mockups/cookbook.js`](../design/mockups/cookbook.js).

### Problem and benefit
Many of a household's safe dishes come from its own cookbooks. Photographing a page
already gives a rated recipe (ADR 0011), but afterwards the recipe has no source: the
"Original" button is missing, the print has no source line, and a month later nobody
remembers which book and page it was. Naming the book where the link would be closes that
gap, and it marks the recipe as book text that stays in the household.

### Alternatives considered
- **Book as a column in `recipes.db`**, **a pseudo URL in `source_url`**, **an ISBN
  catalogue**, **the LLM filling title and author**: see [plans/cookbook-pages.md](#design), "Rejected alternatives".
- **A note instead of fields:** works today ("aus Ottolenghi, S. 42" in the note) but is
  not shown where the source belongs, not offered again for the next page of the same book
  and cannot keep the recipe out of 17e.

### Fit (developer.md 4b)
1. **Flow and navigation:** the book is entered where a photographed recipe is checked
   anyway (draft check page, after the times and servings) and changed on the edit page,
   where it is also entered when a certain reading skipped the check
   ([ADR 0095](../adr/0095-one-scan-for-everything.md), decision 15);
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

### Design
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

### Stage (40b `cookbook-source`)
One PR: `BookReference` + `RecipeExtras.Book`, the two components, draft/edit wiring and
the save job, recipe page line, print foot, share text, 17e guard (if 17e has landed,
otherwise a note for its PR), `book_page` in the photo read-out prompt and parser, help
answer in "Rezepte importieren", changelog fragment and a short tour on the draft group.

### Test strategy (for 40b)
- Unit: `BookReference` (trim, limits, empty title means none, display text per language).
- Web: draft save with book writes the extras; edit clears it; recipe page shows the line
  and no "Original" button; share text has no steps; 17e refuses a book recipe.
- Python: read-out parser keeps a printed page number, ignores anything else.
- E2E (phone): open the group on a draft, pick an earlier book from the list, save, see
  the line on the recipe page.

### Risks
- People expect the app to know the book's other recipes: the datalist and a later search
  answer that; the line never claims more than what was typed.
- Copyright: the text of a cookbook page stays inside the household by design (point 4 of
  the ADR); the app never publishes recipe texts (ADR 0011, 17e).

### Acceptance criteria (design stage)
[plans/cookbook-pages.md](#design) accepted, this plan with fit, stage and tests, mock-up of the draft group and the
recipe page line in light and dark using live tokens.

### Out of scope
Search or filter by book, book covers, ISBN lookup, matching the same page across
households, meal-kit cards (40c is a help line of its own).
