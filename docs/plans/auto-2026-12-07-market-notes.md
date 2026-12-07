# Plan: household notes per market

- Status: implemented
- Date: 2026-12-07
- Origin: automatic (Marvin's wish 4, stage 2 of `docs/plans/markets-in-store.md`)

## Problem and benefit

Favourite markets show hours, route and own-brand lines, but nothing the household learnt
itself: where the lactose-free cream is, which day the gluten-free bread is fresh. That
knowledge lives in people's heads. Shared notes per market keep it where it is needed,
on the markets page and on the shopping list, and prepare stage 3 ("Where are you
shopping?"), which shows the chosen market's notes on top of the list.

## Alternatives considered

- **One free-text field per market** (like the recipe note): simpler, but two people
  editing the same text overwrite each other and "who wrote it, when" gets lost. A short
  list of notes is just as simple to use and keeps both.
- **Notes inside `market-favourites.json`**: the favourite copies are rewritten when a
  market is unmarked; notes would vanish with them. A file of its own keeps them when a
  market is unmarked and marked again.
- **Notes on any loaded market**: the loaded list changes with every search; notes only
  make sense for the household's own markets.

## Design

- `Shopping/MarketNoteStore.cs`: `MarketNote(Id, MarketId, Text, Author?, At)` in
  `market-notes.json` next to the profiles (`JsonListFile`, atomic writes, broken file kept
  as `.defekt`). At most 300 characters per note and 20 notes per market. Listed in
  `DataFiles.NextToProfiles` and `deploy/restore-data.sh`, so backup and restore carry it.
- `MarketEndpoints`: `POST /einkauf/maerkte/notiz` (only for favourites; author = name of the
  signed-in account, none with the shared site password) and
  `POST /einkauf/maerkte/notiz/loeschen`. Both forms with antiforgery, redirect back to the
  market's row.
- `MarketRow`: favourites list their notes (text, name and date in the household's zone).
  On the markets page a "Add a note" / "Notes" button opens a sheet with the notes (delete
  per note) and a field for a new one. The shopping list shows the notes read-only.
- Texts in all five locales; changelog en/de/es.

## Architecture

Web project only (household data next to the profiles, like favourites and recipe extras,
ADR 0012/0014). No ingest, no knowledge base, no rating: runtime reads and writes a small
JSON file. Razor components get the data through the injected store as the existing
market pages do.

## Tests

- `MarketNoteStoreTests`: missing/broken file, order and author, empty input refused,
  length cut, limit per market, remove only the matching note, reload from disk.
- `MarketNoteEndpointsTests`: note on a favourite shows on the markets page and the
  shopping list; no note for a non-favourite; notes of an unmarked market come back when it
  is marked again; delete; odd ids redirect to the page top; missing antiforgery token is
  rejected.
- `DataFilesTests` covers the new file in the backup.

## Risks

- Free text from the household is rendered with Razor encoding only (no HTML).
- Several devices adding at once: writes are serialised in the store.

## Acceptance criteria

- A favourite market can get notes, shows them with name and date, and they can be deleted.
- The shopping list shows the notes of the favourites.
- Notes survive unmarking and marking a market again, and are in the backup.

## Out of scope

- Choosing a market for the trip and sorting by open/near (stage 3, `market-trip`).
- Walking order per market (stage 4).
- Editing a note in place (delete and write again).
