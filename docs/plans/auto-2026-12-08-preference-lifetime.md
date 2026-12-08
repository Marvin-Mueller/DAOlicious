# One lifetime for preference cookies

Status: built · Date: 2026-12-08 · Origin: automatic (backlog `preference-lifetime`, idea from #147)

## Problem and benefit

#147 moved every preference cookie onto `PreferenceCookie` with a default lifetime of 400
days (the browser cap). Theme, language and the chosen market chains still passed 365 days
explicitly, so these three choices were forgotten a month earlier than the others.

## Alternatives considered

- Remove the `maxAge` parameter entirely: still useful for a shorter preference later and
  covered by `PreferenceCookieTests`; kept.

## Design

`ThemeEndpoints`, `LanguagePreference` and `MarketEndpoints` call
`PreferenceCookie.Append` without a lifetime, so `PreferenceCookie.MaxAge` applies.
Existing cookies keep their old expiry until the choice is set again.

## Architecture

Web only, no data, no runtime rule touched.

## Tests

`ThemeTests` and `LanguageEndpointTests` assert `max-age=34560000` (400 days) on the cookie.

## Risks, acceptance, out of scope

No risk. Acceptance: theme, language and chain cookies carry 400 days. Out of scope:
renewing old cookies on read.
