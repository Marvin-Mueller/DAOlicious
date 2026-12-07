# Better logging

- Status: built
- Date: 2026-12-07
- Origin: automatic (developer agent, backlog entry `logging`: "Python `logging` instead of `print`, more `ILogger` in import and endpoints")

## Problem and benefit

- The ingest wrote diagnostics with `print(..., file=sys.stderr)` in five modules, each
  with its own prefix. No levels, no single place to change the format.
- Three pages (recipe list, recipe page, cooking mode) caught load errors with
  `Debug.WriteLine`, which is compiled out in Release: on Fly such failures were invisible,
  never reached the error journal (`/ops`, ADR 0009) and so never became a `prod-error`
  issue. The recipe list also showed the raw exception message to users.

## Alternatives considered

- **Replace every `print` with `logging`**: stdout of the ingest is a line protocol the app
  parses (`Progress:`, `Error-Code:`, `Summary:`, `OK`, `Draft: ok`). Moving those to
  logging would break the importer. Rejected: only diagnostics move.
- **Structured (JSON) logs**: no consumer for them on one Fly machine. Not now.

## Design

- `ingest/daolicious_ingest/logs.py`: `get_logger(name)` with one handler on the package
  logger, format `[module] LEVEL: message`, written to the current `sys.stderr` (tests swap
  it). `llm_role`, `llm_translate`, `rerate`, `extract_draft`, `markets` use it. The app
  still reads stderr as error detail, so nothing changes there.
- Razor pages: `ILoggerFactory` (like `TolerableAlternatives`), `LogError` with the recipe
  id as a structured value. Errors reach the error journal through the existing
  `ErrorJournalLoggerProvider`.
- Recipe list error state shows only "try again later", no raw message.

## Architecture

No new project or dependency; logging stays in Web (ILogger) and ingest (Python stdlib).
The runtime path is unchanged.

## Tests

- `ingest/tests/test_logs.py`: level and message on stderr, nothing on stdout; logger names;
  markets CLI reports a bad location on stderr only.
- Existing suites unchanged and green.

## Out of scope / known limits

- `DAOlicious.Data` (JSON deserialisation of single rows) and `JsonListFile` (unreadable
  household file, backed up) still use `Debug.WriteLine`: they have no logger today and
  plumbing one through nine stores is a refactor of its own (idea for later).
