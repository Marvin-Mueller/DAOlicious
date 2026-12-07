# One LLM client in the ingest

Status: done · Date: 2026-12-07 · Origin: automatic (backlog `dedupe-ingest-llm`, duplication sweep 2026-12-07)

## Problem and benefit

`llm_role.py` and `llm_translate.py` repeat the request, retry and JSON-parsing code.
A fix to one (timeout, retry, model id) is easily missed in the other.

## Design

New module `ingest/daolicious_ingest/llm_client.py`:
- `SqliteAnswerCache`: the SQLite key/value file (table and column per helper, same schema
  as before, so existing cache files keep working); `RoleCache` and `TranslationCache` only
  parse and serialize.
- `BudgetedClaude`: client, cache, model and time budget (`budget_spent`), plus
  `_ask_json` for the one structured request (same parameters, same warnings with the
  helper's own label).
- `ClaudeOptions` + `setup_from_env`: off switch, API key, optional `anthropic` package,
  cache path next to the DB, `<prefix>_MODEL` / `_BUDGET_S`; each helper keeps its own
  environment names and defaults.
- `import_recipes.py`: one `_ok_result` instead of two copied success results.

Behaviour unchanged (same models, timeouts, retries, cache tables and files, env names),
ingest only, never at runtime.

## Test strategy

Existing ingest tests stay green; new unit tests for the shared helper (fake transport,
no network).

## Out of scope

Changing prompts, models or caching.
