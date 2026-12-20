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
- Storage for photos/videos is tight: limit uploads, link videos.
- Growing only with the maintainer's consent (cost).

## Rejected alternatives
- Managed DB / several machines: cost and effort without benefit for two users.
