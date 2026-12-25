# Live app access for agents

How an agent in a cloud session checks the live app at https://daolicious.fly.dev.
Decision and reasons: [ADR 0038](../adr/0038-agent-key-for-cloud-checks.md).

## What works

| Request | Auth | Result |
|---|---|---|
| `GET /healthz` | none | `Healthy` / `Unhealthy` |
| `GET /ops/status` | agent key (added by the proxy) | JSON: version, health, errors, disk, memory (`memory.lows`: what held it at each low of the last 24 hours, `balloonBytes`: taken back by the Fly host, not by the app), timings, `vitals` (LCP, INP and CLS per area as the browser measured them, an INP of 40 ms means 40 or faster; `vitals.slow` lists areas over the Web Vitals "good" limit judged by the last 20 views of the last 7 days (10 or more needed), so a page made faster leaves the list after about 15 new views; `coldLcp` holds the page loads that had to wait for the suspended or just deployed machine, or for more than 6 s until the device showed its stored copy (a slow connection too), they never count as slow; `vitals.launches` holds the last 30 openings of the installed app with first byte, first paint and ready in ms, newest first; a first byte of about 6000 ms means 6 s or longer, because the stored page answers then), households against the sign-up limit and `capacity` (`tight` from 80 %; `scripts/live-check.sh` prints a WARN line) and `knowledgeCoverage` (recipe lines no rating list knows, with the 50 most frequent names; [features/unknown-lines.md](../features/unknown-lines.md)) ([operations.md](operations.md#reading-the-status-agents)) |
| `GET /`, recipes, `/week`, `/shopping`, `/profile`, `/diary`, `/eating-out`, help and news, and their forms | agent key | the **demo household** (made-up Alex and Sam, five demo recipes), read and write |
| accounts, import, export, feedback, backups, API, Bring!, market search | agent key | 403 |

The demo household is rebuilt from about 20 s after every start (deploy, wake from a cold
start), later when an import runs first or memory is short; until then every page is 403 and
only `/ops/status` works. What you change there
is gone after the next restart. The real household is never reachable with the key.

## How to use it

The cloud proxy adds the header `X-DAO-Agent` to every request to `daolicious.fly.dev`, so
nothing needs to be set:

```sh
curl -fsS https://daolicious.fly.dev/ops/status | jq '{version, health, errors: .errors.last24Hours}'
```

- Compare `version` with `git rev-parse origin/master` to see whether the last merge is live.
- Pages: `curl -fsS -H 'Accept: text/html' https://daolicious.fly.dev/week`, or Playwright
  with `baseURL` set to the live app (the proxy adds the header to the browser's requests too).
  Look at the live UI there instead of asking the maintainer for screenshots.
- Never print, log or ask for the key; you never see it. Never add the header yourself.

## When live checks run

- **After every merge:** the review agent runs `scripts/live-check.sh <merge sha>` once the
  deploy is through (reviewer.md section 3). A FAIL opens a `prod-error` issue, which the
  developer agent fixes first.
- **After a prod-error fix:** the developer agent runs it before closing the issue.
- **Any time** an agent wants to look at the live UI (Playwright with `baseURL` on the live
  app, demo household only).

The checks run in cloud sessions, not in GitHub Actions: only the cloud proxy holds the key.
They cost no Actions minutes and wake the Fly machine only when it would deploy anyway.

## When it fails

| Symptom | Cause | What to do |
|---|---|---|
| `CONNECT tunnel failed, response 403` | host not on the cloud network allowlist | tell the maintainer to add `daolicious.fly.dev` to the environment's allowed hosts |
| `401` | no network secret, or the key was renewed or deleted | tell the maintainer: Settings → own person → Access → "Agent key" → "New agent key", then store it as network secret (below) |
| `403` | path outside the agent's scope | expected; see the table above |
| `429` | too many wrong keys from this IP | wait 15 minutes, then report the 401 cause |

## Setting up the key (maintainer, once)

1. In the app: Settings → your person → Access → "Agent key" → "Create agent key"; copy it.
2. In claude.ai: the cloud environment's settings → network secrets → add one with host
   `daolicious.fly.dev`, header `X-DAO-Agent`, value = the key.
3. Renewing replaces the old key at once; update the network secret with the new one.
