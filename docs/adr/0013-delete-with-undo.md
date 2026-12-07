# 0013. Delete recipes with undo; the runtime may delete rows

- Status: accepted
- Date: 2026-12-07

## Context
So far only the Python ingest writes to `recipes.db`, the app reads (`IRecipeQuery`,
ADR 0001). Users want to get rid of recipes again, and an accidental delete should
be undoable (principles: no confirmation dialogs where undo is possible).

## Decision
1. **Delete only marks**: `RecipeTrash.Delete` sets `DeletedAt` in
   `recipe-extras.json` (ADR 0012) and takes the recipe off the shopping list. List and
   filters hide it, the recipe page shows "deleted" with "Restore". After
   deleting, the list shows "Undo" for ten seconds.
2. **Permanent after 7 days**: `RecipeTrash.Purge` removes the DB row, the downloaded
   image, own photos and the entry in `recipe-extras.json`. It runs at startup and after
   every delete, without a timer and without a background job.
3. **The runtime may delete rows**: `IRecipeCommands` in `DAOlicious.Data`
   (`SqliteRecipeCommands`, one `DELETE … RETURNING`) encapsulates this, `IRecipeQuery` stays
   read-only. Allowed are writing user actions that rate nothing and need no network
   and no LLM. Whatever changes flags (editing) runs through the ingest.
4. Anyone who imports a deleted recipe again gets it back (`DeletedAt` is cleared).

## Consequences
- The schema still belongs to `write_db.py`; C# only deletes existing rows.
- "Re-rate all" skips deleted recipes: for this the ingest reads
  `recipe-extras.json` next to the DB (`daolicious_ingest/trash.py`), so nothing is reloaded
  or rated by an LLM that nobody wants any more.
- The verdict API of the browser extension keeps answering for deleted recipes with the
  stored verdict until the purge. The verdict describes the recipe, not the
  collection, and costs nothing. A call does not get the recipe out of the trash; only
  a new import in the app does that.
- After the purge, the daily backup (ADR 0009) remains as the last way out.

## Rejected alternatives
- **Permanent right away with confirmation** (first draft by the developer agent, #46): a
  mistap could no longer be rescued; confirmation dialogs slow things down.
- **Column `deleted_at` in `recipes.db`**: would be lost on re-rating (INSERT OR REPLACE)
  and would need schema changes on both sides.
