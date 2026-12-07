# Share a recipe as text

Status: built (PR #34) · Date: 2026-12-07 · Origin: automatic (backlog `share-recipe`, score 4.0)

## Problem and benefit

People cook for and with others: a partner asks "what do I need for tonight?", a guest wants
the recipe. Today the only way out of the app is the link to the original page, which shows
the *unmodified* ingredients (with the cream that does not suit). Sharing the recipe as text,
with the substitutes already in the ingredient lines for the chosen party, passes on exactly
what DAOlicious knows.

## Alternatives considered

- **Share only the link to DAOlicious**: the app sits behind the login; the receiver often
  cannot open it. Rejected.
- **Public share link (like the Bring! link)**: needs a token store, expiry and an end
  button; much more for a rare use. Later idea if text is not enough.
- **Print/PDF** (`print-recipe` in the backlog): a separate entry; text works in every
  messenger.

## Design

- Recipe page: an icon button "Share" next to the favourite heart in the title row. It
  opens a bottom sheet (`popover`, same pattern as the shopping list share sheet) with
  "Share with app" (Web Share API) and "Copy text"; without either the read-only text field
  stays as the fallback. All of that is already in `js/app.js` (`[data-share-from]`), no new
  JavaScript.
- Text (`Recipes/RecipeShareText.cs`, pure, language via `Texts`):

  ```
  Rahmschnitzel
  Mit Anpassung (bewertet für Person A und Person B)
  Zeit: 35 Min.

  Zutaten
  - 200 ml Rahm → Laktosefreier Rahm
  - 1 Zwiebel
  - 1 EL Essig (Weglassen)

  Zubereitung
  1. Anbraten.
  2. Rahm dazu.

  Original: https://example.org/rahmschnitzel

  Bewertet von DAOlicious nach der Liste. Teste deine eigene Grenze.
  ```

  If the page shows the old-rating warning, "Alte Bewertung" follows the verdict line.
  A substitute's caveat (cooking context, "taste differs") follows in brackets, as on the
  page. The source link is written as stored (no percent-encoding).

  Flagged lines carry the same short action as the ingredient list on the page
  (`FlagText.ShortAction`: substitute, "check the label", "leave out", "no substitute"),
  matched by `IngredientMarks.Match`. When not every flag finds its line, no line is
  marked (same all-or-nothing rule as the page). Every flag that marks no line (all of
  them in that case, or a second flag with the same name) follows in a "Watch out" block,
  so nothing problematic is silently dropped.
- No new data, no schema change, no endpoint: the text is rendered with the page.

## Architecture

Only `DAOlicious.Web` (UI layer): a static text builder next to `ShoppingText`, reading the
already evaluated `RecipeDetail` (flags for the chosen audience). Runtime stays read-only,
no network, no scoring (CLAUDE.md). No ADR needed.

## Test strategy

Unit tests in `DAOlicious.Web.Tests/RecipeShareTextTests.cs`: swap in the line, label check,
leave-out, unmatched flags fall back to a note block, no source for manual recipes,
language follows `Texts`. Phone screenshots light/dark with the sheet open.

## Risks

- Parallel PRs touch `RecipeDetail.razor` (#24 cooking mode, #32): small, local change in
  the title row to keep conflicts easy.

## Acceptance criteria

- On the recipe page, "Share" opens a sheet; "Share with app"/"Copy text" deliver the text.
- The text names the verdict and party and has substitutes in the ingredient lines.
- Texts in de, en, es, gsw-zh, gsw-be (de-CH falls back).

## Out of scope

- Public share link, images, print view.
