# Plan: multiple logins and a shared shopping list

Status: draft, Marvin's wish (high priority) · Date: 2026-12-07 · ADR: [0015](../adr/0015-accounts-with-passkeys.md)

## Wish

"Basically, at some point we need multiple logins." Plus: being able to edit the shopping
list together (one person checks items off in the store, the other sees it immediately).

## Today

- One shared site password (basic auth, `SitePasswordMiddleware`), one household.
- All data lives as files next to the DB (`profiles.json`, `groups.json`,
  `shopping-list.json`, `recipe-extras.json`, …). Whoever has the password sees and changes everything.
- So the shopping list is already shared: both edit the same file. The only thing missing is
  that the other person's changes appear **without reloading**.
- The secret Bring! link (`/teilen/einkauf/<token>`) is read-only.

## Goal

1. Every person signs in themselves, without a shared password; new people join via
   invitation, access can be revoked per person.
2. An account belongs to a person in `profiles.json`: "Today for" starts with "me" or
   my default group, items know who added them.
3. The shopping list updates live for everyone.
4. No new third-party account, no secret, no cost (the Fly cost brake stays).

## Sign-in options

| Option | Third-party account/secret | Use on the phone | Assessment |
|---|---|---|---|
| **Passkeys** (ASP.NET Core Identity, built in since .NET 10) + invitation link | no | Face ID / fingerprint, no password | **recommended** |
| Password per person (Identity) | no | password manager needed | only as a fallback |
| Sign-in via email link | yes (mail delivery, e.g. Postmark) | good | later, if public |
| Google/Apple sign-in | yes (client secret, developer account) | good | needs Marvin, later |

## Stages

1. **Accounts with passkeys** (ADR 0015). The first person sets up their account via a one-time
   setup link that only someone with today's site password can create.
   More people via invitation link (one-time, valid 7 days). Cookie sign-in,
   long-lived ("stay signed in"). Settings → „Zugang“ ("Access"): accounts, invitations,
   devices/passkeys, sign out. Basic auth stays in parallel as a transition; only once everyone
   has an account does a switch turn it off. Verdict API (`X-DAO-Token`), `/healthz`,
   `/teilen/…` stay as today.
2. **Account ↔ person**: the account points to a profile ID; "Today for" starts with
   your own person/group. The shopping list remembers "added by" (display only).
3. **Live shopping list**: `GET /einkauf/live` as server-sent events, only sends a
   version number when `shopping-list.json` changes; `js/app.js` then reloads the page
   via enhanced navigation (like `data-autorefresh`, without flicker). Writing stays
   per item (check off by key), so conflicts are rare; the store lock
   already exists. No websockets, no Blazor Server circuit, no additional service.
   Can also come **before** stage 1, because the list is already shared today.
   Implemented: `docs/plans/auto-2026-12-07-shopping-live.md`.
4. **Optional: check-off link for guests** without an account (e.g. someone shops for us): extends
   the secret link with "check-off allowed", only check off and add, expires after 24 h.
   Only build it if needed; the read-only variant already exists.
5. **Later, if public**: multiple households (one data folder per household),
   registration, privacy. Own ADR, own cost question.

## Data and architecture

- Accounts in `accounts.db` (SQLite, Identity store with EF Core) next to `recipes.db`, on the
  Fly volume, included in the daily backup (ADR 0009). The recipe DB stays the ingest's business.
- Data protection keys already live on the volume (`DataProtectionKeysPath`),
  so sign-in cookies survive deploys.
- Everything in the runtime path stays cheap: signing in checks a signature, no assessment,
  no LLM, no network (except to the user's browser).

## Risks and open questions

- Passkey on only one device: a second device via an "add device" link from a
  signed-in device; fallback password optional.
- Whoever loses all devices needs a new setup link: via a Fly SSH command
  (`dotnet DAOlicious.Web.dll invite`), documented in `docs/automation/operations.md`.
- New dependency EF Core (Microsoft, same version as the SDK). Justified in the
  ADR.
