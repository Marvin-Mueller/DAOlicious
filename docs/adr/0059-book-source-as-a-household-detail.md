# 0059. Cookbook pages: the book is a household detail of the recipe, not a source URL

- Status: accepted
- Date: 2026-12-08

## Context
Wish 40 (direction 40 of [big-directions.md](../plans/big-directions.md#40-cookbook-pages)):
households photograph pages of their cookbooks. Reading them already works (photo and PDF
import into a reviewed draft, ADR 0011), but the recipe then has no source at all
(`source_url = "manual"`), so nobody finds the original page again, and nothing says that
the text belongs to a book. Recipes live once in `recipes.db` and join households by
membership (ADR 0036 decision 5); 17e sends a recipe to another household as a membership
plus copied extras. Plan: [`docs/plans/auto-2026-12-08-cookbook-design.md`](../plans/auto-2026-12-08-cookbook-design.md).

## Decision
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

## Amendment (2026-12-08, wish 40b)
Building 40b ([plan](../plans/auto-2026-12-08-cookbook-source.md)) changed two details:
- The draft keeps the book in `book.json` next to `draft.json`, not as a key inside it: the
  ingest never reads or rewrites it, and the save job copies it into the extras once the
  recipe has its id.
- The page number suggested by the photo read-out and the 17e guard (no sending of a book
  recipe to another household) are not in 40b: the read-out change is ingest work of its
  own, and 17e (#334) was still open; both are noted for later.
