# Security headers everywhere

- Status: implemented (automated), CSP enforcement as a follow-up
- Date: 2026-12-07
- Origin: automatic (developer agent, backlog entry `security-headers`, architecture review 2026-12-07)

## Problem and benefit

The code is public and the app signs in with passkeys, but only single endpoints set
browser security headers (`nosniff` on photos, `Referrer-Policy` on the Bring! page).
Without them the app can be framed (clickjacking on forms such as "delete recipe"),
browsers may sniff content types, and nothing limits where scripts come from if an
injection ever slips through.

## Alternatives considered

- **Headers in `fly.toml`** (Fly proxy `http_service.http_options.response.headers`):
  `fly.toml` is guardrail-protected, local and E2E runs would not see the headers, and the
  CSP nonce must be per response. Rejected.
- **Enforce the full CSP right away**: one missed source (a tile host, an inline script of a
  later PR) would break a page in production for users. Report-only first, as the
  backlog entry asks; E2E turns every violation into a red test.
- **`'unsafe-inline'` for scripts** instead of a nonce: the import map is the only inline
  script; a per-response nonce keeps script-src strict.
- **A CSP report endpoint**: would need an anonymous, rate-limited POST route past the site
  password; listed under "Ideas for later".

## Design

- `src/DAOlicious.Web/Security/SecurityHeaders.cs`: one middleware, registered first in
  `Program.cs`, adds the headers in `OnStarting` (so they survive the exception handler
  clearing the response) and only where an endpoint did not set its own.
  - `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY` (always; antiforgery would
    otherwise add `SAMEORIGIN`), `Referrer-Policy: strict-origin-when-cross-origin`
    (OSM tiles and the video players need the origin), `Permissions-Policy` (geolocation
    for "near me" only, no camera, microphone, payment, USB).
  - Enforced `Content-Security-Policy: frame-ancestors 'none'; base-uri 'self'; object-src 'none'`.
  - `Content-Security-Policy-Report-Only` with `'self'` everywhere, a per-response nonce for
    scripts, inline styles allowed (markup and Leaflet), images also from
    `tile.openstreetmap.org`, frames only from youtube-nocookie and Vimeo.
- `App.razor`: `<ImportMap nonce=…>` carries the nonce.
- The per-endpoint `nosniff` on photos goes (the middleware covers it).

## Architecture

Pure web concern in `DAOlicious.Web/Security`, next to the site password middleware. No
new project, dependency or data store; runtime stays without network. No ADR needed.

## Test strategy

- `SecurityHeadersTests`: headers on pages, 404, `/healthz`, manifest and the hosted
  sign-in page; nonce in the import map and new per response; endpoint headers win.
- `e2e/tests/security-headers.spec.ts`: main pages (phone and desktop) and a recipe page
  reached by tapping record no `securitypolicyviolation` event. The whole E2E suite
  already fails on console errors.

## Risks

- A future feature loading something from elsewhere shows up as a report-only violation
  (E2E red on its PR), not as a broken page.
- The market map is not in the E2E list (external tiles); its sources are in the policy.

## Acceptance criteria

- Every response carries the headers; E2E green with zero violations.

## Out of scope

- Enforcing the full CSP (follow-up once production has run clean for a while).
- Collecting violation reports on the server.
