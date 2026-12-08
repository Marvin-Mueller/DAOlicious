# Native app API (wish 18b, part 1)

- Status: built (part 1), automatic (developer agent)
- Date: 2026-12-08
- Origin: Marvin's wish 18b; ADR 0037 points 4 and 5 ([design](auto-2026-12-08-native-design.md))

## Problem and benefit

The native app (18c) needs household data without the web pages: recipes with the flags
the ingest stored (it rates on the device with `DAOlicious.Domain`), the people and groups
it rates for, and a sign-in that works with the household's existing passkeys. Without an
API, 18c cannot start.

## Alternatives considered

- **Reuse the cookie sign-in in the app**: an app is no browser; a cookie session is tied to
  antiforgery and page redirects, and cannot be listed or ended per device.
- **Reuse the extension token (`X-DAO-Token`)**: one token per account, created by hand in
  the settings; the app must sign in on its own and each device must be ended alone.
- **OAuth / OpenID Connect server**: a whole identity server for one household's app; the
  passkey assertion already proves who signs in.
- **GraphQL or a sync protocol now**: the first screens only read; the outbox sync
  (ADR 0037 point 4) comes with the write routes.

## Fit

1. **Flow and navigation:** no page changes. The API sits next to the verdict API under
   `/api`, which the site middleware already leaves to its endpoints.
2. **Concepts:** reuses accounts, passkeys and the security stamp (ADR 0015), the login
   throttle and `ErrorResponse` of the verdict API, `IRecipeQuery`, `ProfileStore`,
   `GroupStore`. A device token is a sibling of the extension token in the same account
   record, not a second store.
3. **Design system:** n/a (no UI).
4. **Code architecture:** `Web/Api/AppApi.cs` (routes), `Web/Api/AppApiContracts.cs`
   (versioned contract), `Web/Accounts/AccountStore.Devices.cs` + `AppDevice.cs`. Runtime
   stays read-only: no import, scoring or network on these routes (ADR 0001).

## Design

- `POST /api/app/v1/sign-in/options`: discoverable-passkey options (as the web sign-in).
  The app keeps the answer's cookie for the next call.
- `POST /api/app/v1/sign-in` `{credential, device}`: checks the assertion with Identity,
  updates the passkey's sign count, sets **no** cookie and returns
  `{token, device, account}`. Wrong assertions count in the login throttle.
- Token `daoapp_<32 random bytes>`, only its SHA-256 in `accounts.json` (`Account.Devices`,
  at most 10, the oldest goes). It carries the account's security stamp at creation and
  stops working when the stamp changes (passkey removed), like every browser session.
- `Authorization: Bearer` routes: `POST /sign-out` (ends this device), `GET /me`,
  `GET /household` (people with settings, groups), `GET /recipes` (list with the stored
  default verdict), `GET /recipes/{id}` (stored recipe and flags, not rated).
- Every answer: `X-DAO-Api: 1`, `Cache-Control: no-store`. Breaking changes get `/v2`.

## Test strategy

`AppApiTests`: store (hash only, several devices, revoke, stamp change, cap, name
cleaning), routes without, with a wrong, and with an extension token (401), the read routes
with a token, sign-out, sign-in options and a forged assertion (401, no device). A real
passkey assertion from a native client cannot run in CI; the web E2E covers Identity's
assertion path with a virtual authenticator.

## Risks

- Passkeys from an Android app carry the origin `android:apk-key-hash:…`; Identity accepts
  only the site origin today. Allowing the app's origin and serving
  `/.well-known/assetlinks.json` and `apple-app-site-association` needs the app's package
  id and signing key from 18c (ADR 0037 risks).
- Recipe names come in German (stored translations are inside the flags); a language
  parameter follows with the app's first screens.

## Acceptance criteria

- An app can sign in with an existing passkey and gets a token per device; the token reads
  people, groups and recipes; sign-out and a changed security stamp end it.
- No token, a wrong token or an extension token gets 401; wrong tokens are throttled.
- Web pages, the extension and the verdict API are unchanged.

## Out of scope (next parts of 18b)

- The list of signed-in apps with "Sign out" on the person page (with 18c, when the first
  app exists).
- Shopping list, week plan and diary routes, writes and the outbox sync.
- `.well-known` files and the Android origin (need the app ids from 18c).
