# 0038. Agent key: automated checks from the cloud read the live app without a passkey

- Status: accepted
- Date: 2026-12-08

## Context
Agents work from cloud containers (Claude Code sessions, scheduled runs). They should be
able to check the live app at https://daolicious.fly.dev themselves, without the maintainer's computer
or a browser on their device. Today that is impossible:

- People sign in with passkeys only (ADR 0015). A passkey lives on a real authenticator;
  a headless browser in a container has none, and a software passkey for an agent would be
  a full account in the real household.
- Machines reach `/ops/*` with the site password (Basic auth, GitHub secret
  `SITE_PASSWORD`). Cloud sessions cannot read GitHub secrets, and copying the site password
  into a session would put a long-lived secret that also opens backups into transcripts.
- The cloud network allowlist blocked `daolicious.fly.dev` (added on 2026-12-08).

The maintainer decided (2026-12-08) that agents get no access to the real household's data, not
even read-only, until they have a demo household of their own.

## Decision
1. **One agent key per household**, created, renewed or deleted by any signed-in account on
   its own person page (Settings → person → Access → "Agent key"). The key is
   `daoagent_` plus 32 random bytes (Base64url), shown once; `accounts.json` stores only its
   SHA-256 hash, who created it and when. A new key replaces the old one. No Fly secret, no
   GitHub secret, no config value.
2. **Sent as a request header `X-DAO-Agent`.** The key is stored as a *network secret* of
   the cloud environment (host `daolicious.fly.dev`, header `X-DAO-Agent`): the cloud proxy
   adds the header to every request to that host, so the key never appears in the container,
   in tool output or in a transcript. `curl` and Playwright need no extra setup.
3. **A separate middleware** (`AgentAccessMiddleware`, before `SitePasswordMiddleware`) checks
   the header. A wrong key is a 401 and counts towards the login throttle (10 guesses per
   15 minutes and client). A valid key on a path or method outside the agent's scope is a
   403. Only then does the request get an identity with authentication type `agent`, which
   has no account, no person and no passkey.
4. **Stage 1 scope (always): `GET /ops/status`** (version, health, error counts, disk, timings).
   No page, no backup (`/ops/backup`), no feedback (`/ops/feedback`), no API, nothing that
   changes state.
5. **Stage 2 scope: a demo household of the agent's own** (built with ADR 0036 stage 17b
   part 1). After every start the app rebuilds `households/agent-demo/` in the data folder:
   the demo recipes in a recipe DB of its own (`ingest/seed_demo.py`, the same seed as E2E and
   the README screenshots) and two made-up people, Alex and Sam, in the household group
   (`AgentDemoHousehold`, production only, about 20 s after the start). The recipes are rated once while
   the image is built and only copied after a start (`Daolicious:AgentDemo:ReadyMade`): rating them each time
   took a core for seconds and 50 MB more memory just as the first people came. While it is ready, the
   agent's requests resolve to that household (`HouseholdRegistry.For`) and the key opens the
   app's pages and forms in the areas listed in `AgentAccessMiddleware.IsOpenToAgent`
   (recipes, plan, shopping list, people and groups, diary, eating out, help, news), reading
   and writing. Still closed: accounts and access (also hidden on the settings pages), import,
   export and restore, feedback, backups, the API, recipe images of `home`, and the two
   outbound actions (Bring! link, market search). The agent never falls back to `home`: with
   no demo household it gets stage 1 only. A restart throws away what an agent changed.
   Accounts stay app-wide (`accounts.json`), but everything that links them to people reads
   only the accounts of the request's household (`AccountStore.OfHousehold`): the demo
   household has none, so nothing an agent does there (deleting a person whose id also exists
   at home) touches an account of `home`.
   Agent requests do not count as use for the deploy's quiet-moment wait
   (`timings.lastRequestAt`).

## Consequences
- Agents check the live app with
  `curl -fsS https://daolicious.fly.dev/ops/status` from any cloud session of the maintainer's
  environment (how-to: [`docs/automation/prod-access.md`](../automation/prod-access.md)).
- The key is a secret: the maintainer creates it and stores it in the cloud environment;
  agents never see or handle it. Deleting it on the person page ends access at once.
- The site password stays the machine access of deploy and the ops workflow (ADR 0009); the
  agent key does not replace it and does not open backups.
- Every new path for the agent is a decision in this ADR, not a quiet widening: the allowlist
  lives in one method (`AgentAccessMiddleware.IsOpenToAgent`) and a test pins it.

## Amendment 2026-12-31: checks cost nothing
- Jobs of the demo household start the ingest without the Claude key (`Import/ModelAccess`), so
  no form there makes a paid call. Reading a photo, a written variant or a described print
  design ends with the app's own "not possible" message; rating stays as it is.

## Rejected alternatives
- **A passkey account for the agent**: a software authenticator in the container is a full
  member of the real household (all accounts are equal, ADR 0015), the opposite of what
  the maintainer decided.
- **The site password in the cloud environment**: it also opens backups with every household
  file, it is shared with deploy and the ops workflow, and rotating it means touching two
  repos' secrets.
- **A token in a cloud environment variable**: environment variables are plain text in the
  environment and visible to every process and transcript; the proxy's network secret is not.
- **A second Fly app as staging**: perfect isolation, but double cost and deploys (cost brake).
- **Read-only access to the real household now** (recipes, plan, list, without diary and
  people): offered to the maintainer, declined; verdicts on recipe pages still show who reacts to what.
