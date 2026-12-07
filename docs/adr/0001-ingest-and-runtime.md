# 0001. Ingest expensive and offline, runtime cheap and read-only

- Status: accepted
- Date: 2026-06-11 (recorded afterwards 2026-12-07)

## Context
Rating needs scraping, ingredient parsing, the knowledge base and partly an LLM.
That is slow, costs money and is not always deterministic. The app should answer
instantly on the phone and give the same verdict without network.

## Decision
Everything expensive happens once per recipe in the ingest. It stores every potentially
problematic ingredient as a flag (load, role, substitute). At runtime
`VerdictRule` only compares flags with the profile settings. No LLM calls,
no knowledge base lookups, no scoring at runtime.

## Consequences
- Fast, deterministic answers, cheap runtime.
- Changes to the knowledge base or scorer only take effect after "update all";
  `flags_version` detects older rows.
- Edited recipes (planned) run through the ingest again.

## Rejected alternatives
- Rating at runtime: simpler, but slow and not deterministic with an LLM.
