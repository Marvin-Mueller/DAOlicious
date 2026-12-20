# 0024. Store department per ingredient, set by the ingest

- Status: accepted
- Date: 2026-12-07

## Context

The maintainer's wish 6 (`shopping-aisles`): the
shopping list should follow the way you walk through a store. Which department an
ingredient belongs to ("Schlagsahne" → dairy, "Kokosmilch" → pantry) is a name lookup
against a vocabulary. Doing that at runtime would put a knowledge-base lookup on the
runtime path (ADR 0001).

## Decision

- The ingest owns the mapping: `ingest/daolicious_ingest/departments.json` (stems per
  department, default order) and `departments.py` (longest stem at the end of a word wins,
  plural endings allowed, frozen markers like "TK" win, unknown → `other`).
- `write_db.upsert_recipe` adds `department` to every line of `ingredients_json` and to
  every substitute in `flags_json` (suggestion and alternatives). No new column, no change
  to `flags_version`: old rows simply have no field.
- Because the rules stamp hashes every ingest `*.py`/`*.json` (ADR 0019), the deploy of
  this change re-rates every stored recipe once on startup, which fills the field for old
  recipes from their stored lines. No separate backfill.
- Runtime (`DAOlicious.Data`) only reads the key: `ShoppingEntry.Department` is copied
  from the line, or from the chosen substitute when the line is swapped. The list sorts
  open lines by the fixed order in `ShoppingDepartments` and groups them on `/shopping`.
  Entries without a department (own entries, entries added before) show under "Other".
- Keys are fixed English identifiers (`produce`, `bakery`, `meat-fish`, `dairy`,
  `chilled`, `frozen`, `pantry`, `spices`, `drinks`, `other`); the UI names them through
  `Locales` (`Shopping.Dept.*`).

## Consequences

- Adding or correcting a stem is a data change in the ingest; the next deploy re-rates
  and the list follows. The C# order list and `order` in the JSON must stay the same
  (test on both sides).
- Lines already on a shopping list keep no department until they are added again.
- The default order is one order for every store. An own walking order per market is a
  later step (stored with the market notes), not part of this decision.
  *Amended 2026-12-10:* the default order ends with chilled and frozen food, and the order
  per market is also learnt from the ticks of past trips ([ADR 0079](0079-learned-walking-order.md)).

## Rejected alternatives

- **Matching names at runtime**: knowledge-base lookup on the runtime path (ADR 0001).
- **New column `departments_json`**: the value belongs to a line, and the JSON lines already
  travel together with translations by index; a column would need its own migration.
- **Order per chain from the retailers**: no source; a guessed order would mislead.
- **LLM per ingredient**: costs and non-determinism for a question a small vocabulary
  answers well enough; unknown items simply land in "Other".
