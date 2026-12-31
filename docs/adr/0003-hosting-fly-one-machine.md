# 0003. Hosting on Fly.io with exactly one machine and SQLite

- Status: accepted
- Date: 2026-12-06

## Context
Two users, cost should stay within the free credit. Fly.io has no hard
cost limit.

## Decision
One machine `shared-cpu-1x`/512 MB, sleeps without requests, volume 1 GB for
SQLite, images and profiles. No autoscaling, `--ha=false`. `scripts/guardrails.sh`
enforces this.

## Consequences
- SQLite is enough, writes run serially (one import at a time).
- The first request after a pause takes a few seconds with `stop`. Since 2026-12-07 the
  machine is **suspended** instead (`auto_stop_machines = "suspend"`): it keeps a memory
  snapshot and wakes in a few hundred milliseconds, at the same cost as a stopped machine
  (rootfs and volume only, no CPU/RAM). A cold start remains after a deploy or a host
  migration. Suspend needs ≤ 2 GB memory and no swap; outbound connections may be stale
  after a resume (HTTP clients reconnect).
- Memory is tight as well: 461 MB usable, no swap (suspend rules it out). On 2026-12-23 an
  ingest job on top of the web app used it up and the app hung until the next deploy. Since
  then `DOTNET_GCgen0size` (8 MB, Dockerfile) keeps .NET from sizing its youngest heap
  generation after the host's large CPU cache: the web app holds about 70 instead of 150 MB,
  the scorer 35 instead of 68 MB (measured with the demo data). Microsoft does not document
  the setting, so measure again after a .NET major bump. The scorer grew with its rules, to 67 MB
  on 2026-12-25, when the deploy's memory check stopped a release (ADR 0009). Since then the image
  holds it precompiled (`PublishReadyToRun`), and it does without `RegexOptions.NonBacktracking`,
  whose engine alone took 10 MB: 27 MB, and each start is a little faster. That held for one recipe
  only: with a batch of ten or more, .NET recompiled the busy methods and the scorer grew to 85 MB. The
  re-rating after a start, with Python next to it, left 22 MB on 2026-12-25. Now the image's
  scorer never recompiles (`TieredCompilation=false`): 29 MB for a batch of 25, in the same time. The ingest loads
  `recipe_scrapers` (30 MB) only when it reads a page. A request to Claude
  goes out with the standard library (`claude_api.py`, 6 MB) instead of the `anthropic` package (83 MB in a bare
  Python): on 2026-12-31 Python held 102 MB in a re-rating. The web app grew as well, to 240 and 278 MB resident at the two lows of that day: compiled code and type data, and
  more of both once .NET recompiled the busy methods. The image now holds it precompiled and without tiered
  compilation, like the scorer: 235 instead of 268 MB once every page was opened eight times (measured with the
  demo data), with first page loads as fast as before. The files
  joined into the two bundles have no routes of their own any more (ADR 0023): another 21 MB. `MemoryGuard` stops an import
  job or the market search when available memory stays under 32 MB, or at once under 20 MB:
  the job fails, the app stays up. The demo household's setup after a start only copies
  recipes the image has rated already (ADR 0038): on 2026-12-24 available memory fell to 53 MB two minutes after a
  start, when rating them and the re-rating could run at once. Without that ready-made folder the app rates them
  itself, guarded the same way and in turn with the import queue.
- Storage for photos/videos is tight: limit uploads, link videos.
- Growing only with the maintainer's consent (cost).

## Rejected alternatives
- Managed DB / several machines: cost and effort without benefit for two users.
