# 0015. Accounts with passkeys only, instead of a shared site password

- Status: accepted
- Date: 2026-12-07

## Context
Today the app protects itself with a shared basic auth password. Marvin wants a
professional sign-in: several people, multi-factor, passkeys, maybe third-party sign-in,
and asked whether to support only what is modern and secure. A shared password cannot be
revoked per person, knows no person and is inconvenient on the phone. Questions to Marvin
are only needed for new accounts, cost and secrets; the solution should get by without
them. Plan: `docs/plans/multiple-logins.md`.

## Decision
1. **Passkeys only** (WebAuthn via ASP.NET Core Identity, built in since .NET 10), signed in
   by a cookie (`dao-auth`, 180 days, extended on every visit). Discoverable passkeys with
   user verification required: one tap, then Face ID, fingerprint or device PIN. That
   already is multi-factor (device plus biometrics or PIN) and phishing-resistant, so there
   are **no passwords, no TOTP codes, no SMS** per account.
2. **No third-party sign-in for now**: Google or Apple need developer accounts, client
   secrets and (Apple) a yearly fee, and hand sign-in data to a third party. Worth
   reconsidering only if the app becomes public; then ask Marvin first.
3. **Access only by invitation**: a one-time link, valid for 7 days, created by a signed-in
   account (only the SHA-256 hash of the token is stored). A device link works the same
   way for an existing account. The very first account is set up in the settings by
   whoever is behind today's site password.
4. **Recovery**: passkeys sync through iCloud Keychain or Google Password Manager; a second
   passkey per account (device link); a new link from someone else in the household; as a
   last resort the machine command `dotnet DAOlicious.Web.dll invite <name>` on the Fly
   machine (`docs/automation/operations.md`).
5. **Access belongs to a person** (2026-12-07): there is no separate access page. Each
   person's page in the settings shows their access: your own passkeys, device link,
   extension token and sign-out on your page; on someone else's page whether they sign in
   themselves (remove it there) or an invitation just for them. An invitation from a
   person page carries that person (`Invitation.ForProfileId`), so the new account becomes
   them without a "that's me" step. The old address `/profile/zugang` forwards to your own
   person.
6. **One household**: all accounts see the same data as today and are equal. An account
   will refer to a person in `profiles.json` (plan, stage 3). Several households are
   explicitly not part of this ADR.
7. **Storage**: `accounts.json` next to `profiles.json`, written atomically like the other
   household files, through an own `IUserStore`/`IUserPasskeyStore` for Identity. It holds
   names, public passkey keys and invitation hashes, nothing that signs anyone in. It is
   part of the daily backup. `recipes.db` stays solely the business of the ingest (ADR 0001).
   Every change holds a lock file (the app and the machine command are separate
   processes); Identity's updates carry a version, so a stale copy cannot undo a newer
   change. An unreadable file is kept as `accounts.json.defekt` (the first broken version) and the
   store fails closed: the running app keeps its last good state; right after a start no
   first account can be set up. The machine command `invite` writes a fresh file.
8. **No shared password for people** (2026-12-07, after the transition): passkeys and the
   site password ran side by side until Marvin's passkey worked on the phone; then the
   shared password was removed completely (no sign-in page for it, no switch, no Basic
   auth for pages or the Verdict API). The site password (`SITE_PASSWORD`) stays only as
   machine access to `/ops/*` (deploy check, scheduled ops check, backups). The browser
   extension uses a personal token per account (`X-DAO-Token`, `dao_…`, only its hash
   stored). The very first account of an instance comes from the machine command
   `invite` (in development from the settings). An instance without a site password stays
   open only while no account exists (or in development).
   Open without a sign-in: `/api` (own token), `/healthz`, installation files, `/teilen/…`,
   and endpoints marked `AllowAnonymous` (sign-in, invitations, passkey steps, static files).

## Consequences
- No new package: Identity core and cookies are part of the ASP.NET Core shared framework.
  No EF Core, no migrations.
- Architecture: Identity lives only in `DAOlicious.Web/Accounts`; domain and data stay free of it.
- The relying party is the site's host (`daolicious.fly.dev`); a new domain needs new
  passkeys (or `IdentityPasskeyOptions.ServerDomain`).
- Removing a passkey or an account changes the security stamp; other devices are signed
  out within 5 minutes.
- E2E tests drive passkeys with Chromium's virtual authenticator (CDP `WebAuthn`).

## Rejected alternatives
- **Passwords, TOTP or SMS per account**: weaker than passkeys, phishable, more support.
- **Google/Apple sign-in**: developer account, secret, cost, data to a third party (later, if public).
- **Sign-in via e-mail link**: needs a mail service (account, possibly cost).
- **EF Core Identity store in SQLite**: migrations and a new dependency for a handful of
  accounts; the JSON store matches the other household files and their backup.
- **Own sign-in without Identity**: WebAuthn checks, cookies and security stamps built by hand would be error-prone.
- **Shared editing only via secret links without accounts**: whoever has the link may do
  everything, revoking hits everyone. Only good as a short-lived guest check-off link (plan, stage 4).
