# Native app: decision basis (wish 18a)

Status: ready for review · Date: 2026-12-08 · Origin: automatic (Marvin's wish 18a,
`native-design`) · Decision: [ADR 0037](../adr/0037-native-app-with-dotnet-maui.md) ·
Direction: [big-directions.md, section 18](big-directions.md#18-native-app)

Docs only, no code. This stage fixes how the native app is built, so 18b to 18g can be
planned and built in parallel without each one re-deciding the platform.

## Problem and benefit

Marvin wants DAOlicious as a native app on iPhone, iPad, Mac, Apple Watch and Android, from
one codebase and really native (2026-12-08). The PWA cannot do the things that make it worth
it: a fast continuous barcode scan on iPhones, widgets, a cooking timer on the lock screen,
Apple Health, a Watch. ADR 0004 planned the native path as Blazor Hybrid, which no longer
fits (SSR pages, "not a web view"). Without a decision, 18b (API) cannot know what clients
it serves and 18c cannot start.

## Alternatives considered

MAUI Blazor Hybrid for everything, Capacitor, Flutter, Kotlin or Compose Multiplatform,
React Native, Avalonia, separate Swift and Kotlin apps, Electron. Reasons in ADR 0037,
"Rejected alternatives". The deciding points: native controls (rules out web views and
Avalonia), the C# domain running on the device with the same result as the server (rules
out Flutter, Kotlin, React Native), one codebase (rules out separate apps).

## Fit

1. **Flow and navigation:** the app mirrors the web app's information architecture (the
   same tabs, the same "Today for" chips, the same recipe page sections); no new concepts.
   Rarely used text pages open the web app in the in-app browser instead of a second
   version.
2. **Concepts:** no new stores or settings. The app reads the same households, profiles,
   groups, lists and plans through the API; the offline outbox reuses the shopping sync's
   rules (ADR 0017); sign-in reuses passkeys and device links (ADR 0015); texts reuse
   `Locales/*.json` (ADR 0008).
3. **Design system:** the tokens in `wwwroot/css/tokens.css` stay the single source; 18c
   generates a MAUI resource dictionary from them, so light, dark and the accent colours
   look the same in both. Components get native counterparts with the same names in the
   design catalogue (`/design`), added when 18c builds them.
4. **Code architecture:** a new project `src/DAOlicious.App` (MAUI) that references only
   `DAOlicious.Domain` (and a pure shared library for presentation logic both UIs need), never
   `DAOlicious.Data` or `DAOlicious.Web`. `docs/architecture.md` gets the app in its project
   table when 18c adds the project; this PR only updates the platform section.

Restructured: nothing in the running app. ADR 0004 point 3 is superseded and ADR 0018's
"next step" is taken; both point to ADR 0037.

## Stages (wishes 18b to 18g, unchanged order)

| Stage | What ADR 0037 fixes for it |
|---|---|
| 18b `native-api` | Authenticated JSON API for household data (recipes with flags, profiles, groups, list, plan, diary), versioned contract, token per device after passkey sign-in, `.well-known` files for passkeys in apps |
| 18c `native-app-core` | `src/DAOlicious.App`, native screens for list, recipe page, shopping trip, cooking mode; local SQLite cache and outbox; tokens to MAUI resources; CI workflow (added by Marvin, protected path) |
| 18d `native-scanner` | Camera scan with torch in C# (platform APIs), answer from the server's product rating |
| 18e `native-widgets-health` | WidgetKit and ActivityKit in Swift (`native/apple/`), Android widget and timer in C#, HealthKit and Health Connect writes |
| 18f `native-watch` | SwiftUI watchOS companion over WatchConnectivity |
| 18g `native-distribution` | TestFlight and Play internal testing; Marvin's account decision |

## 18c `native-app-core`: build plan

Status: in progress (automatic, 2026-12-09). Details follow in this PR.

## Test strategy

Docs only: links and the ADR list are checked by the docs checks in CI. For later stages
the ADR fixes the test shape: app unit tests in C# on Linux, simulator and emulator runs on
the free macOS and Linux runners, and a shared fixture test that the device and the server
produce the same verdicts for the same flags.

## Risks

- **Two UIs to keep in step.** Mitigated by moving shared presentation logic into pure
  libraries and by the duplicate-code gate; still, every main-screen change touches two
  places once 18c lands.
- **MAUI maturity on new OS releases.** MAUI ships with each .NET major and can lag a new
  iOS release by weeks. The web app stays the main product and is never blocked by the app.
- **Xcode on CI runners.** The macOS runner images move Xcode versions on their own
  schedule; the workflow pins one.
- **Passkeys in apps need the `.well-known` files on the production domain** and a fixed
  app identifier; the Apple Team ID is only known after Marvin's account decision (18g), so
  18b serves the Android file first and the Apple one when the ID exists.

## Acceptance criteria

- ADR 0037 states the framework, the native-vs-web-view line, the on-device rating, data
  and offline, sign-in, the native extensions, CI and the release path, with alternatives.
- ADR 0004 and ADR 0018 point to ADR 0037; `docs/architecture.md` and the feature map no
  longer say "Blazor Hybrid only on concrete need".
- No code, no workflow, no account, no cost.

## Out of scope

Any code, the API (18b), the CI workflow (protected path, Marvin adds it in 18c), store
accounts (Marvin, 18g), icons and store texts.
