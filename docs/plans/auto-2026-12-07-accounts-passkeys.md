# Plan: accounts with passkeys (multiple logins, stage 1)

Status: ready for review · Date: 2026-12-07 · Origin: automatic (Marvin's wish 0b in
`docs/automation/ideas.md`) · ADR: [0015](../adr/0015-accounts-with-passkeys.md) ·
Overall plan: [multiple-logins.md](multiple-logins.md)

## Problem and benefit

The hosted app is protected by one shared basic auth password. It cannot be revoked per
person, knows nobody and is clumsy on the phone (browser prompt, password manager). Stage 1
gives every person an own sign-in with a passkey (Face ID / fingerprint), by invitation only,
without a new third-party account, secret or cost.

## Alternatives considered

See ADR 0015 (Google/Apple login, email links, own JSON accounts file, secret links only).
Additionally: **a password per person** first and passkeys later. Rejected: passwords on
the phone are exactly the pain point, and .NET 10+ Identity ships passkeys.

## Design

- **Store**: `accounts.db` (SQLite, EF Core Identity store) next to `recipes.db`
  (`Daolicious:Accounts:DbPath`, default next to the recipe DB). Created on start
  (`EnsureCreated`), never touched by the ingest. Added to the daily backup list.
- **Accounts** (`src/DAOlicious.Web/Accounts/`): `IdentityUser` with passkeys
  (`IdentityPasskeyData`), cookie sign-in, sliding 90 days ("stay signed in").
- **Invitations**: one-time token, valid 7 days, stored hashed in `accounts.db`.
  Anyone who is signed in (cookie or today's site password) can create one under
  Settings → "Zugang". The first invitation is the setup link from the ADR.
- **Pages**: `/anmelden` (sign in with passkey), `/einladung/{token}` (name + create passkey),
  Settings → "Zugang" (accounts, open invitations, revoke, sign out).
- **Gate**: `SitePasswordMiddleware` lets a request through when the cookie identifies an
  active account; otherwise basic auth as today. `/anmelden`, `/einladung/…` and the passkey
  endpoints are reachable without basic auth so invited people never see the prompt.
  Switch `Daolicious:Auth:BasicAuth` (default on) turns basic auth off later.
- **Passkey JS**: small module `wwwroot/js/passkeys.js` (navigator.credentials create/get,
  JSON options from the server endpoints), hidden when the browser has no WebAuthn.

## Architecture

Identity and EF Core live only in `DAOlicious.Web` (folder `Accounts`); domain, data and
ingest stay free of it (architecture test). Runtime only: a signature/DB lookup per sign-in,
no LLM, no network, no rating. `recipes.db` stays the ingest's business (ADR 0001).

## Test strategy

- Unit: invitation tokens (hash, expiry, one-time use), gate decisions (cookie, basic auth,
  exempt paths, switch).
- Integration (`WebApplicationFactory`): invitation flow up to passkey options, sign-out,
  revoke; access without credentials still prompts.
- Manual/E2E: real passkey ceremonies need a browser authenticator; Playwright virtual
  authenticator where possible.

## Risks

- Lock-out: basic auth stays as the fallback until the switch is turned off.
- WebAuthn needs the right origin/RP id (`daolicious.fly.dev`): taken from the request host.
- New dependency EF Core (Microsoft, version follows the SDK).

## Acceptance criteria

- An invited person creates an account with a passkey and is signed in without ever seeing
  the basic auth prompt; later visits sign in with the passkey.
- Invitations expire after 7 days and work once; accounts can be revoked.
- Without the switch, everything that works today keeps working (basic auth, API, share link).

## Out of scope

Account ↔ person link (stage 2), live shopping list (stage 3, #1), guest check-off link,
multiple households, password fallback.
