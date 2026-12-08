# One helper for preference cookies (automatic)

- Status: done (PR on `auto/dedupe-preference-cookies`)
- Date: 2026-12-08
- Origin: automatic; backlog empty, quick idea run (developer.md 4a) from "Ideas for later"
  of #129 ("Shared cookie preference helper"). Score N 1, U 0, A 1, R 0 = 1.0.

## Problem and benefit

Six places wrote a preference cookie with the same `CookieOptions` block (HttpOnly,
essential, SameSite=Lax, Secure over HTTPS, max age): disclaimer, first setup, news, theme,
language, market chains. A new preference would copy it again and could forget an
attribute. One helper keeps the attributes in one place.

## Design

- `Web/Security/PreferenceCookie.Append(ctx, name, value, maxAge?)`, default 400 days.
- The six callers use it; theme, language and market chains keep their 365 days (no
  behaviour change).
- Not touched: the audience cookie (its own expiry until 04:00, ADR 0006), the meal-plan
  pick cookie and one-time secrets (different attributes on purpose).

## Architecture

Web only. No new dependency, no runtime cost.

## Tests

`PreferenceCookieTests`: attributes, Secure only over HTTPS, own lifetime.

## Out of scope

Unifying the lifetimes (365 vs. 400 days).
