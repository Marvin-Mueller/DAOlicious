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
- The first request after a pause takes a few seconds.
- Storage for photos/videos is tight: limit uploads, link videos.
- Growing only with Marvin's consent (cost).

## Rejected alternatives
- Managed DB / several machines: cost and effort without benefit for two users.
