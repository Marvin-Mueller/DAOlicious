# 0019. Re-rate automatically after updates, via a fingerprint of the rules

- Status: accepted
- Date: 2026-12-07

## Context
When an update changed the rating (knowledge base, `flags_version`, substitutes, histamine
aliases, parser, roles), stored recipes only picked it up after "Re-rate all". Marvin had
to remember to tap it after such updates. The runtime must not rate on its own (ADR 0001),
and "Re-rate all" fetches every recipe page again: too expensive and too many requests to
do on every start. The machine on Fly starts often (it sleeps without traffic, ADR 0003).

## Decision
1. **Fingerprint instead of a version number**: `ingest/daolicious_ingest/rules_stamp.py`
   hashes everything that decides the rating: the shipped scorer assemblies
   (`DAOlicious.*.dll` of the ingest CLI, with the knowledge base JSON files as embedded
   resources; without a built CLI, the sources), `data/sighi-cache.json` and the ingest
   package (`*.py`, `*.json`). Every row stores its stamp in `recipes.rules_stamp`.
   Better to re-rate once too often than to leave old verdicts standing. `EPOCH` forces a
   new stamp for the rare case the files do not show.
2. **At startup**: `ReevaluateOnStartup` queues a `Reevaluate` job after 10 s in the
   import queue (one at a time, like imports). It calls
   `python -m daolicious_ingest.rerate`. Without an outdated row it ends after one query.
   By default only in production (`Daolicious:Ingest:ReevaluateOnStartup`).
3. **Re-rate from the stored lines**, without fetching the source: parser, roles and
   scorer run as on import; image, origin, categories and first import time stay. The
   scorer starts once per 25 recipes. Roles come from the LLM cache; Claude is only asked
   about borderline cases never seen before (with a time budget). Missing translations are
   filled at most once per new stamp (`ingest_meta`). Commit per batch: if Fly stops the
   machine midway, the next start continues.
4. **Broken rows are not retried on every start**: a row that cannot be re-rated (no
   title or lines, scorer error) keeps its old stamp and gets a marker
   `rerate_failed:<id>` = stamp in `ingest_meta`. It is retried (and reported) only after
   the next rule change, so `/import` does not show a failed job after every start.
5. **Stable stamp across deploys**: the scorer projects build with `Deterministic` and
   without the source revision in the informational version. Two clean publishes of the
   same commit gave byte-identical `DAOlicious.*.dll` (checked 2026-12-07), so a deploy
   without rule changes does not re-rate.
6. "Re-rate all" stays as the manual way that additionally reloads from the source.

## Consequences
- PRs that change the rating need to do nothing and need not ask Marvin to tap anything.
  Only for a change outside the hashed files, increase `EPOCH`.
- The first start after this update re-rates every row once (they have no stamp yet);
  this also removes old rows without `flags_version` 4.
- Hand-set roles (demo examples only) are replaced by the heuristic in the process; the
  demo does not run in production.

## Addendum 2026-12-07: number of portions for older recipes

Scaling amounts to the people at the table (`docs/plans/portions.md`) needs each recipe's
number of portions (`recipes.servings`), which rows imported before it lack. Re-rating
still never fetches the source. After the re-rating, on a start where there was **nothing
to re-rate and nothing failed**, the same job reads the yield of a few older web recipes
(`daolicious_ingest.servings.backfill`): at most 30 rows, a 45 s budget, 2 s between pages,
robots.txt via the scrapers. Only the `servings` column changes. A row is marked
`servings_tried:<id>` once its page answered or is gone; network trouble (offline, timeout,
429/5xx) leaves it for a later start. So a deploy that re-rates gives the job's time to
the re-rating, and an import queued after a quiet start waits at most about a minute.

## Addendum 2026-12-07: "Re-rate all" removed

Decision 6 is reversed. Since the automatic re-rating has run on every start, the button
"Re-rate all" (list notices and settings), `POST /neu-bewerten` and the job kind
`RefreshAll` only cost time and requests to the recipe sites, so they are gone (enum
value 1 stays reserved; `docs/product/rejected.md`). The manual way for a single recipe
stays: "Re-rate" on the recipe page reloads that one recipe from its source, prominent in
the "old rating" notice and otherwise quietly next to "Original". It covers rows the
automatic re-rating could not handle (`rerate_failed:<id>`) and installs where the startup
job is off. Admins keep `import_recipes --refresh-all` on the command line.
