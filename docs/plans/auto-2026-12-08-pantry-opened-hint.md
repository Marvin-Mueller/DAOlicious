# Opened since when (wish 20d part 2)

- Status: built (PR "Opened since when")
- Date: 2026-12-08
- Origin: automatic (developer agent), wish 20d· in `docs/automation/ideas.md`, ADR 0040 point 5

## Problem and benefit
"Zu Hause" already knows when an item was opened (20b), but not whether that is long ago.
Opened milk, cream or cold cuts that wait too long are thrown away or, worse, eaten. A quiet
hint on the row ("länger offen als die üblichen 5 Tage") helps use things up in time, and the
item sheet says where the value comes from.

## Alternatives considered
- **Rules read by the app from the knowledge files at runtime:** breaks the ingest/runtime
  split (no knowledge base lookups at runtime). Rejected; the ingest exports a table.
- **Rules stored in `ingest_meta` as JSON:** no contract change, but `ingest_meta` is the
  ingest's bookkeeping that "the app never reads". Rejected for a real table.
- **A hint from the day it is opened ("hält 5 Tage"):** noise on every opened row. The row
  shows it only on the last two days and afterwards; the sheet always shows the rule.
- **Stricter histamine values now:** no source with concrete days was found; ADR 0040 asks
  for a source per value, so none is stored (see "Out of scope").

## Fit
- **Flow:** lives where the opened date is set and shown: the pantry row on "Zu Hause" and
  its item sheet. No new page, tab, setting or button.
- **Concepts:** reuses the opened date (20b), the dislike matching rule (`TasteRule.Matches`,
  like `PantryCoverage`) and the per-household recipe DB (`HouseholdRecipes`, like products).
  No new store; the rules are knowledge exported with the DB like other ingest output.
- **Design system:** the existing muted `.hint` text and the `clock` icon; one small CSS file
  (`pantry-keeps.css`), no traffic-light colours (ADR 0040 point 5).
- **Architecture:** knowledge in the Python strand, exported at ingest (contract version 8,
  skill `change-schema`); runtime reads rows (`SqliteStorageRules` in Data) and a pure rule
  (`PantryStorage`) compares dates with today as input. Pages get rules through
  `IStorageRules`.

## Design
- `ingest/daolicious_ingest/storage_rules.json` + `storage_rules.py` (`load` validates
  sources, `write` replaces the table), called from `write_db.create_schema`.
- Contract: table `storage_rules (id, position, words_json, unless_json, opened_days, source,
  source_url)`, schema version 8 (`SCHEMA_VERSION`, `KnownVersion`, fingerprint).
- `DAOlicious.Data/PantryStorage.cs`: `StorageRule`, `OpenedHint` (`Soon`, `TooLong`),
  `PantryStorage.For/RuleFor`, `IStorageRules`, `SqliteStorageRules`.
- Web: `HouseholdRecipes.StorageRules`, registered per request; `PantryOpenedHint.razor` on
  the row; rule and source in `PantryItemSheet`; help entry "Woher weiss die App, wie lange
  Geöffnetes hält?".

## Test strategy
- Python: rules have sources, narrow rules first, `create_schema` writes and replaces rows;
  contract tests (columns, fingerprint 7).
- C#: `PantryStorageTests` (matching, unless, first match, days, soon/too long, frozen),
  contract read test with and without the table.
- E2E (`pantry.spec.ts`, phone): sheet shows rule and source link, an item opened six days
  ago shows the "too long" line.

## Risks
- Schema version race: other open PRs may take the same version; whichever merges second
  renumbers.
- Matching by name can miss items with unusual names (no hint, harmless) or hit look-alikes
  (handled with `unless`; precision over recall).

## Acceptance criteria
- Every stored rule names a source; the sheet links it.
- An opened item near or past its rule shows one quiet clock line, never a traffic-light
  colour; closed items, frozen dishes and items without a rule show none.
- A DB without the table works and shows no hint.
- `scripts/check.sh` green.

## Out of scope
- Stricter values for histamine-sensitive households (need their own source).
- Freezer storage times and "too long in the freezer" (24c follow-up).
- Hints outside "Zu Hause" (today card, reminders 30b).
