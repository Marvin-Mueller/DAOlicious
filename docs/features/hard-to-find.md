# Hard-to-find ingredients: what it is and what to take instead

> How the feature works and why. Decision: [ADR 0083](../adr/0083-hard-to-find-ingredients-stored-at-ingest.md).

## What it does
Recipes from portals name ingredients a usual Swiss or German supermarket rarely has (soba,
mirin, galangal, Schmand). On the recipe page such a line gets a quiet "?" next to it; a tap
opens a sheet with one sentence on what it is, where it is sold, and what to take instead,
best first. Nothing else changes: the line, its tick and the traffic light stay as they are.

## How it works
1. **Knowledge:** `src/DAOlicious.Knowledge/data/hard-to-find.json`, hand-kept, every text in
   de, en and es. An entry has word stems to match, `what`, optional `where`, and alternatives
   (name, canonical name, quality, optional note). Matching folds the canonical name (else the
   raw line): a stem of four letters or fewer must be a whole word ("soba", never "sobald"), a
   longer one may start a compound ("galgantwurzel"). Loaded fail-fast (`HardToFind`).
2. **Ingest:** `IngestProcessor` stores the matches in `recipes.finds_json` (schema 17,
   [data-contract.md](../data-contract.md)), one entry per line index. Each alternative is
   stored like a substitute in `flags_json`, with its **own load** from the knowledge base in
   `remaining` (it replaces the whole line). An alternative the lists do not know (a gap) is
   left out, so an unrated food is never offered as fitting; a line with no rated alternative stores nothing. A mix ("Thymian mit Sesam") names every part joined with "und" in `canonical`, so the worst part is rated. A change to the file re-rates all
   recipes through the rules stamp (ADR 0019).
3. **Runtime:** `IngredientFinds.FittingAlternatives` keeps the alternatives that fit everyone
   of "Today for", with the rule of a substitute for one person
   (`PartialSubstitution.IsFineFor`), so "not tolerated" names and avoided traits count. No
   lookup, no scoring. When none fits, the sheet says so instead of offering one.
4. **Where it shows:** the original lines of the recipe page (`RecipeIngredients`,
   `IngredientFindSheet`). A line replaced in the adapted view, a written variant and an own
   version with other lines show none (their line indexes differ).

## Not (yet)
- Not a substitute: availability and tolerance are separate axes. A line that is a problem
  for someone keeps its "i" and its substitute; both buttons can stand on one line.
- Not in the shopping list or the cooking mode yet; the same stored data can serve them.
