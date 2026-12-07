# 0015. Multiple accounts with passkeys instead of a shared site password

- Status: accepted (2026-12-07, implemented in stage 1, `docs/plans/auto-2026-12-07-accounts-passkeys.md`)
- Date: 2026-12-07

## Context
Today the app protects itself with a shared basic auth password. Marvin wants
multiple logins and a shopping list that can be edited together. A shared password
cannot be revoked per person, knows no person and is inconvenient on the phone.
Questions to Marvin are only needed for new accounts, cost and secrets; the solution should
get by without them. Plan: `docs/plans/multiple-logins.md`.

## Decision
1. **ASP.NET Core Identity with passkeys** (WebAuthn, built in since .NET 10), sign-in via
   cookie. No Google/Apple login, no sending mail: no third-party account, no secret.
2. **Access only by invitation**: a one-time link, valid for 7 days, created by a signed-in
   account. The first account is created via a setup link that only someone who knows
   today's site password can create (or via a command on the machine).
3. **One household**: all accounts see the same data as today. An account refers to
   a person in `profiles.json`. Multiple households are explicitly not part of this ADR.
4. **Storage**: `accounts.db` (SQLite, EF Core Identity store) next to `recipes.db`, in the
   daily backup. `recipes.db` stays solely the business of the ingest (ADR 0001).
5. **Transition**: basic auth stays active until everyone has an account; then it can be switched off.
   Exceptions as today: `/api` (own token), `/healthz`, installation files,
   `/teilen/…` (token in the path).

## Consequences
- New dependency: `Microsoft.AspNetCore.Identity.EntityFrameworkCore` and
  `Microsoft.EntityFrameworkCore.Sqlite` (Microsoft, version follows the SDK).
- Architecture tests: Identity lives only in `DAOlicious.Web` (folder `Accounts`), domain and
  data stay free of it.
- Live updates of the shopping list (server-sent events) are independent of this and can
  come earlier.
- Lost all devices: while the site password is on (`Daolicious:Auth:BasicAuth`, default),
  whoever knows it opens Settings → "Zugang" and creates a new invitation; the old account is
  removed there. Switching the site password off needs a setup command on the machine first.
- E2E tests need a test login (configuration only in Development).

## Rejected alternatives
- **Google/Apple login**: needs a developer account and a client secret (Marvin); possible
  later if the app becomes public.
- **Login via email link**: needs a mail service (account, possibly cost).
- **Own accounts file as JSON**: Identity brings passkeys, lockout, security stamps
  ready-made; building it ourselves would be error-prone.
- **Shared editing only via secret links without accounts**: whoever has the link may do
  everything, revoking hits everyone. Only good as a short-lived guest check-off link (plan, stage 4).
