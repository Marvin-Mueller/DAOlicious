# Look up an ingredient ("Check ingredient")

- Status: built (PR #53)
- Date: 2026-12-07
- Origin: automatic (developer agent, backlog entry `look-up-ingredient`)

## Problem and benefit

The core question of histamine apps is "Can I eat this?" for a single food, before any
recipe. DAOlicious could only answer it per recipe. People had to open a recipe that
happens to contain the ingredient and read its "why?".

Benefit: type an ingredient into the recipe search and see, per person of "Today for",
whether it suits, which substitute helps, or that none is known, with the reason.

## Alternatives considered

- **A page of its own (`/zutat`)**: one more place and one more menu item. Rejected:
  the recipe search already accepts ingredients ("Recipe or ingredient"), so the check
  hooks into the existing flow (guiding principle "breadth with guidance").
- **Lookup in the knowledge base at runtime** (SIGHI cache, lactose.json): breaks the
  core rule "runtime is read-only over precomputed fields" (ADR 0001) and the SIGHI data
  is private. Rejected.
- **A new ingredient table written by the ingest**: cleaner for large DBs, but a schema
  change for a household-sized DB (hundreds of recipes) where a scan over the stored
  flags takes milliseconds. Kept as an idea for later.

## Design

- `DAOlicious.Data/IngredientCatalog.cs` (pure): `Build` collects the ingredients of all
  recipes (canonical name → richest stored flag, recipe count; older flags without a
  canonical name count under their display name). `Find` matches the typed text: the same
  name (canonical or stored translation), else a prefix either way ("Tomaten" → "tomate"),
  most recipes first; below 3 characters nothing. `AdviceFor` gives per person a
  Green/Yellow/Red with the substitute and the concerns, with exactly the rules of a recipe
  line (`VerdictRule.IsProblematic`, `ChooseSubstitution`, own experience first).
- `IIngredientCatalog`, implemented by `SqliteRecipeQuery` (`SqliteRecipeQuery.Ingredients.cs`):
  reads `flags_json` and `ingredients_json` of all rows, read-only.
- UI: `Components/UI/IngredientCheck.razor` on the start page, below the hints and above
  the list, shown only when the search text names a known ingredient. Reuses the "why"
  rows of the verdict panel (dot in traffic-light tone, reason via `FlagText.Reason`).
  Own styles in `wwwroot/css/ingredient-check.css`. Live search patches it in place.
- Red here means "no substitute known for this person". The structural role belongs to a
  recipe line, so it plays no part; the card says so in its hint ("in a recipe it also
  matters how important the ingredient is").

## Architecture

Runtime only reads what the ingest stored (flags, canonical names); no knowledge base,
no scoring, no network (ADR 0001). Data uses Domain only; Web reads through the new
interface, not SQLite (ADR 0004). No schema or contract change.

## Tests

- `tests/DAOlicious.Data.Tests/IngredientCatalogTests.cs`: index, matching (name,
  translation, prefix, plural, too short, unknown), localized names, advice per person
  (substitute solves, substitute still problematic, not on the list, own experience both ways).
- `e2e/tests/ingredient-check.spec.ts`: typing "tomaten" shows the card without a reload,
  focus kept; a recipe title shows none.

## Risks

- A search word that is both a recipe title and an ingredient ("Pasta") shows the card
  too: intended, it is informative.
- Ingredients ingest never flagged and that carry no translation match only in German.

## Acceptance criteria

- "Sahne" on the start page shows per person: substitute "Laktosefreie Sahne" for a
  lactose-only person, no substitute for a strict histamine person.
- Unknown text shows no card; the recipe list behaves as before.

## Out of scope

- A page of its own, autocomplete, ingredients that are in no recipe yet.
