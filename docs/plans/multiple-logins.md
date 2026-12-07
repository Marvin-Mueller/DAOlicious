# Plan: multiple logins and a shared shopping list

Status: stages 1–3 built (2026-12-07, PR #10), stage 4 separate, 5–6 later, Marvin's wish (high priority) · Date: 2026-12-07 · ADR: [0015](../adr/0015-accounts-with-passkeys.md)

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

## Sign-in: passkeys only (decided 2026-12-07)

Marvin asked whether to support only modern, future-proof and secure methods. Yes:
passkeys only (Face ID, fingerprint, device PIN). A passkey already is multi-factor and
cannot be phished, so no passwords, no TOTP, no SMS. Google/Apple sign-in only if the app
goes public, and only after asking Marvin (developer accounts, secrets, cost). Reasons and
the rejected options: ADR 0015, `docs/product/rejected.md`.

## Stages

1. **Accounts with passkeys** (ADR 0015). The first account is set up under Settings →
   „Zugang“ by whoever is behind today's site password. More people via invitation link
   (one-time, 7 days), more devices via a device link. Sign-in page `/anmelden`, cookie
   for 180 days. Settings → „Zugang“: my passkeys, people in the household, open
   invitations, sign out. The site password keeps working in parallel ("sign in with the
   shared password" on `/anmelden`). Recovery: machine command `invite`.
2. **Manage access and switch off the password**: remove accounts, a personal token per
   account for the browser extension (replaces the site password in the extension), and a
   switch "turn off the shared password" for a signed-in account. Marvin flips it once his
   passkey works on the phone. `/api` then accepts only tokens.
3. **Account ↔ person**: the account points to a profile ID; "Today for" starts with
   your own person/group. A new account picks "that's me" (an existing person or a new
   one with its name) and lands on that person's intolerances and diet; each person then
   keeps their own settings. The shopping list remembers "added by" (display only).
4. **Live shopping list**: `GET /einkauf/live` as server-sent events, only sends a
   version number when `shopping-list.json` changes; `js/app.js` then reloads the page
   via enhanced navigation (like `data-autorefresh`, without flicker). Independent of
   accounts. Implemented: `docs/plans/auto-2026-12-07-shopping-live.md`.
5. **Optional: check-off link for guests** without an account (e.g. someone shops for us): extends
   the secret link with "check-off allowed", only check off and add, expires after 24 h.
   Only build it if needed; the read-only variant already exists.
6. **Later, if public**: multiple households (one data folder per household),
   registration, privacy, maybe Google/Apple sign-in. Own ADR, own cost question.

## Data and architecture

- Accounts in `accounts.json` (own Identity store, no EF Core) next to `profiles.json`, on the
  Fly volume, included in the daily backup (ADR 0009). The recipe DB stays the ingest's business.
- Data protection keys already live on the volume (`DataProtectionKeysPath`),
  so sign-in cookies survive deploys.
- Everything in the runtime path stays cheap: signing in checks a signature, no assessment,
  no LLM, no network (except to the user's browser).

## Risks and open questions

- Passkey on only one device: a second device via a device link from a signed-in device;
  synced passkeys (iCloud, Google) cover most phone losses.
- Whoever loses all devices gets a new link from the household, or via a Fly SSH command
  (`dotnet DAOlicious.Web.dll invite`), documented in `docs/automation/operations.md`.
- No new dependency: Identity core is part of the ASP.NET Core shared framework.
