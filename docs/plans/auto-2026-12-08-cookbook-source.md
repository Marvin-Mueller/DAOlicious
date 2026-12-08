# From a book: book, author and page as source (wish 40b)

Status: built · 2026-12-08 · origin: automatic (developer agent, wish 40b)
Design: [auto-2026-12-08-cookbook-design.md](auto-2026-12-08-cookbook-design.md),
[ADR 0059](../adr/0059-book-source-as-a-household-detail.md) (amended by this stage).

## Problem and benefit
A photographed cookbook page becomes a recipe without any source (`manual`): nobody finds
the original page again, and nothing says the text belongs to a book. 40b stores the book,
author and page as household knowledge and shows them where the link would be.

## Alternatives considered
As in ADR 0059 (column in `recipes.db`, pseudo URL, ISBN catalogue, LLM guessing title and
author: rejected). New here: the book inside `draft.json` (the ingest owns that file and
rewrites it; a file beside it is never touched by Python).

## Fit (developer.md 4b)
- **Flow:** the group sits on the two forms a recipe is written on (draft check, edit),
  below the times, closed until used; the recipe page shows a quiet line in the actions
  block where the "Original" link sits for imported recipes; print foot and share text
  follow. No new page, tab or setting.
- **Concepts:** `RecipeExtras` gains `Book`, next to note and photos; earlier titles are the
  distinct titles of the extras (no book list of its own). The draft keeps it beside itself
  until the save job knows the recipe id, like the trash reset there.
- **Design system:** `details.more` for the group, `.field`/`.input`, `datalist` for
  suggestions, the existing `book` icon; styles in `css/recipe-book.css`. No new pattern.
- **Architecture:** web only, runtime read-only; no DB, contract or ingest change.
  `BookReference` is a pure record in `Web/Recipes/`.

## Design
- `BookReference(Title, Author?, Page?)`: `From` trims, folds to one line, cuts to 120/120/20
  characters, null without a title; `Display` "Aus «Titel» von Autor, S. 42".
- `RecipeExtrasStore.SetBook`, `BookTitles`; `DraftStore.SaveBook`/`Book` (`book.json`);
  `ImportJobWorker` copies the draft's book into the extras after a successful save.
- `RecipeBookFields` (both forms), `RecipeBookLine` (recipe page), `RecipePrintFoot` (book
  line), `RecipeShareText` (book line and "Die Zubereitung steht im Buch." instead of the
  steps), help answer "Rezepte importieren" extended, changelog spot on the edit button.

## Test strategy
- `BookReferenceTests`: input rules, display de/en, extras round trip and earlier titles,
  share text without steps, draft side file.
- `RecipeEditTests`: saving with a book stores it, the recipe page shows the line, the edit
  page is filled and suggests the title. `DraftOpenTests`: the save job writes the draft's
  book into the extras.
- E2E `cookbook-source.fresh.spec.ts` (phone): open the group, type book and page, save,
  see the line; the edit page opens the group and suggests the book.

## Risks
- A book recipe can still be shared to another household once 17e lands; the guard goes
  with 17e (#334).

## Acceptance criteria
- A book typed on the draft or edit page shows on the recipe page, in print and in the
  share text (without the steps); clearing the title removes it.

## Out of scope
Page number from the photo read-out, the 17e guard, "everything from this book" search.
