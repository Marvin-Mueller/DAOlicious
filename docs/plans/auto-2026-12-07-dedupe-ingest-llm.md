# One LLM client in the ingest

Status: in progress · Date: 2026-12-07 · Origin: automatic (backlog `dedupe-ingest-llm`, duplication sweep 2026-12-07)

## Problem and benefit

`llm_role.py` and `llm_translate.py` repeat the request, retry and JSON-parsing code.
A fix to one (timeout, retry, model id) is easily missed in the other.

## Design

Move the shared request/retry/JSON code into one helper module in
`ingest/daolicious_ingest/`; both callers use it. Behaviour unchanged (same model, same
timeouts, same cache), ingest only, never at runtime.

## Test strategy

Existing ingest tests stay green; new unit tests for the shared helper (fake transport,
no network).

## Out of scope

Changing prompts, models or caching.
