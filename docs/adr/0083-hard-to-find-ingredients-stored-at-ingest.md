# 0083. Hard-to-find ingredients: alternatives stored at ingest, filtered per party at runtime

- Status: accepted
- Date: 2026-12-12

## Context
The maintainer asked (2026-12-12) what soba noodles are, and whether hard-to-find ingredients could
come with well-fitting alternatives, easy to reach but without crowding the page. "Hard to
find" is about availability, not tolerance, so it is not a substitute in `flags_json`, which
holds only potentially problematic lines. The alternatives still have to respect the party's
intolerances, and ADR 0001 forbids knowledge-base lookups at runtime.

## Decision
1. A hand-kept knowledge file `hard-to-find.json` (texts in de, en, es) is matched at ingest.
2. The result goes into a new nullable column `recipes.finds_json` (schema 17), keyed by line
   index. Alternatives are stored in the substitute shape with their own load as `remaining`;
   unrated alternatives are dropped at ingest.
3. The runtime filters the stored alternatives for "Today for" with the existing per-person
   substitute rule and shows them in a sheet behind a quiet "?" on the line.

Details: [features/hard-to-find.md](../features/hard-to-find.md).

## Consequences
- Every recipe re-rates once after the deploy (new knowledge file in the rules stamp) and
  fills the column; older files without the column show nothing.
- New entries are data changes only (`maintain-knowledge-base`), no code.
