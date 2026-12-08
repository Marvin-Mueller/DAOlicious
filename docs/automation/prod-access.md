# Live app access for agents

How an agent in a cloud session checks the live app at https://daolicious.fly.dev.
Decision and reasons: [ADR 0038](../adr/0038-agent-key-for-cloud-checks.md).

## What works

| Request | Auth | Result |
|---|---|---|
| `GET /healthz` | none | `Healthy` / `Unhealthy` |
| `GET /ops/status` | agent key (added by the proxy) | JSON: version, health, errors, disk, timings ([operations.md](operations.md#reading-the-status-agents)) |
| anything else with the agent key | | 403 (stage 1: no pages, no backups, no changes) |

Stage 2 (after ADR 0036 stage 17b) opens a demo household of the agent's own, read and
write; the real household stays closed.

## How to use it

The cloud proxy adds the header `X-DAO-Agent` to every request to `daolicious.fly.dev`, so
nothing needs to be set:

```sh
curl -fsS https://daolicious.fly.dev/ops/status | jq '{version, health, errors: .errors.last24Hours}'
```

- Compare `version` with `git rev-parse origin/master` to see whether the last merge is live.
- Never print, log or ask for the key; you never see it. Never add the header yourself.

## When it fails

| Symptom | Cause | What to do |
|---|---|---|
| `CONNECT tunnel failed, response 403` | host not on the cloud network allowlist | tell Marvin to add `daolicious.fly.dev` to the environment's allowed hosts |
| `401` | no network secret, or the key was renewed or deleted | tell Marvin: Settings → his person → Access → "Agent key" → "New agent key", then store it as network secret (below) |
| `403` | path outside the agent's scope | expected; see the table above |
| `429` | too many wrong keys from this IP | wait 15 minutes, then report the 401 cause |

## Setting up the key (Marvin, once)

1. In the app: Settings → your person → Access → "Agent key" → "Create agent key"; copy it.
2. In claude.ai: the cloud environment's settings → network secrets → add one with host
   `daolicious.fly.dev`, header `X-DAO-Agent`, value = the key.
3. Renewing replaces the old key at once; update the network secret with the new one.
