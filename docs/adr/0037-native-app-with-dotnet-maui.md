# 0037. Native app: one .NET MAUI codebase with native screens, small platform extensions

- Status: proposed; point 2 superseded by [0084](0084-native-app-screens-with-blazor-hybrid.md) (screens with Blazor Hybrid)
- Date: 2026-12-08
- Extends: [ADR 0018](0018-when-native-apps.md) (its criteria are met)
- Supersedes: point 3 of [ADR 0004](0004-platform-strategy.md) (MAUI **Blazor Hybrid** with a
  Razor Class Library as the way to native)

Design and stages: [docs/plans/native-app.md](../plans/native-app.md),
wishes 18a to 18g in [big-directions.md](../plans/big-directions.md#18-native-app).

## Context
The maintainer asked on 2026-12-08 for a native app on iPhone, iPad, Mac, Apple Watch and Android
phones and tablets, from one shared codebase, "really native", nothing like Electron. ADR
0018 named the needs that justify it; several are now real: the product scanner (13) wants a
continuous camera scan that Safari's missing `BarcodeDetector` makes poor, widgets (shopping
list, today's dish), Apple Health for nutrition (12h), and a cooking timer on the lock screen
(Live Activity, Android ongoing notification).

ADR 0004 planned the native path as MAUI Blazor Hybrid: move the Razor components into a
Razor Class Library and show them in a web view. Two things changed since: the web app
renders statically on the server (SSR with form posts, ADR 0004 "Consequences"), so its
pages are not reusable in a web view without rewriting them as interactive components; and
the maintainer asked for native screens, not the web app in a frame. The app also has to stay usable
in the shop without signal, where the PWA already works offline (ADR 0017).

## Decision
1. **One .NET MAUI app** (current .NET major, which runs MAUI on CoreCLR from .NET 11) for
   iOS, iPadOS, Android and macOS through Mac Catalyst: one project, `src/DAOlicious.App`,
   one C# codebase, platform code only in MAUI's `Platforms/` folders. It compiles to native
   apps with the platforms' own controls.
2. **Main screens are native MAUI pages**: recipe list, recipe page, shopping trip, cooking
   mode, scanner, week plan, diary entry. They follow the web app's design system through
   shared tokens (colours, type scale, spacing exported from `wwwroot/css/tokens.css` into a
   generated MAUI resource dictionary), so both look like one product. **Blazor Hybrid is
   not used** for these. A page that is rarely used and mostly text (help, news, roadmap,
   legal) opens the web app in the platform's in-app browser (SFSafariViewController,
   Custom Tabs) instead of being rebuilt; a page moves to native only when people use it
   often on the phone. A `BlazorWebView` is allowed only where a later ADR shows it saves
   real work over both.
3. **The rating runs on the device with the same code as on the server.** The app references
   `DAOlicious.Domain` (pure, no I/O) and evaluates `VerdictRule` over the flags the ingest
   stored, exactly as the web runtime does. The core split (ADR 0001) holds on the device:
   no scoring, no knowledge-base lookups, no LLM, no network for a verdict. Same input,
   same result as on `daolicious.fly.dev`.
4. **Data comes from an authenticated API (18b) into a local SQLite cache.** The app
   downloads the household's recipes with their flags, profiles, groups, the shopping list
   and the week plan, and keeps them in a local database (`Microsoft.Data.Sqlite`), so
   reading, rating and ticking off work offline. Writes (tick an item, diary entry, plan
   change) go into a local outbox and sync like the PWA's shopping sync (ADR 0017: explicit
   states instead of toggles, the last word per line wins). Import, scanning a new product and re-rating
   stay on the server (ingest); the app only asks for them and reads the result.
5. **Sign-in with the same passkeys** (ADR 0015): AuthenticationServices on Apple, Credential
   Manager on Android, against the server's existing WebAuthn endpoints. The web app serves
   `/.well-known/apple-app-site-association` and `/.well-known/assetlinks.json` so the
   passkeys of `daolicious.fly.dev` work in the app. A successful sign-in gives the device a
   revocable token (like ADR 0015's device links) that the API accepts; it lives in the
   Keychain or Android Keystore.
6. **What MAUI cannot do stays small and native**, as thin views over data the main app
   hands them, never a second app:
   - **Apple Watch**: a SwiftUI watchOS companion for cooking steps and timers (MAUI has no
     watchOS target), fed through WatchConnectivity.
   - **iOS widgets and Live Activities**: WidgetKit and ActivityKit extensions in Swift,
     reading a small JSON snapshot the app writes into a shared App Group container.
   - **Android widgets and the live timer**: in C# inside the MAUI app (`AppWidgetProvider`
     with `RemoteViews`, an ongoing notification with a chronometer); no Kotlin needed.
   - **Apple Health and Health Connect**: through the platform APIs from C# in
     `Platforms/` (HealthKit, Health Connect), write only, what the person allows (12h).
   Swift code lives in `native/apple/` and is built by Xcode as extensions of the MAUI app.
7. **Build and test in CI without costs first.** The repo is public, so GitHub's macOS
   runners are free: a separate workflow builds the iOS app for the simulator and the Mac
   Catalyst app on macOS, the Android app on Linux, runs the app's unit tests, and keeps the
   unsigned or debug-signed builds as artifacts. Android APKs install directly. The main
   `DAOlicious.slnx` stays buildable on Linux without MAUI workloads; the app has its own
   solution filter. The workflow file is a protected path, so the maintainer adds it (18c).
8. **Release path next to Fly.** The web app keeps deploying to Fly on every merge and stays
   the main product; the native apps never block a web deploy. Store releases (TestFlight,
   App Store, Google Play) are a tagged release path of their own in stage 18g. The Apple
   developer account (99 USD per year) and the Google Play account (25 USD once) are
   **The maintainer's decision** when that stage comes; nothing before it needs them.

## Consequences
- The C# domain, the traits and the portions logic run unchanged on four platforms; a fix
  in `DAOlicious.Domain` reaches web and app together. Keeping the domain free of I/O (an
  architecture test today) becomes a hard requirement for the app, not only good style.
- Every main screen exists twice, as a Razor page and as a MAUI page. Logic that both need
  (formatting amounts, grouping the shopping list, ordering steps) moves into shared
  libraries (`DAOlicious.Domain` or a new pure `DAOlicious.Presentation`) instead of being
  copied; the duplicate-code gate covers the app too.
- The data the app needs gets an API (18b) with its own authentication, which also gives
  the browser extension and future clients a clean boundary (ADR 0004, point 2). The data
  contract between server and app is versioned like `recipes-db-contract.json`.
- Texts come from the same `Locales/*.json` (ADR 0008): the app embeds them and looks keys
  up the same way, so all five languages work from the first native screen.
- A second release path, platform reviews, signing keys and an Xcode toolchain on macOS
  runners add upkeep; the PWA stays the way for people who do not install the app.
- The PWA is not retired. Offline mode, share target and the extension stay as they are.

## Rejected alternatives
- **MAUI Blazor Hybrid for all screens** (ADR 0004's plan): reuses Razor, but the pages are
  SSR forms and would have to be rewritten as interactive components anyway, and the result
  is the web app in a web view, which the maintainer ruled out as not native enough.
- **Capacitor or another web-view wrapper**: fastest to ship, but it is the web app in a
  frame; scanner, widgets and Watch need native plug-ins anyway.
- **Flutter**: native-looking and fast, but its own rendering engine and Dart; the C#
  domain could not run on the device, so verdicts would be computed twice in two languages.
- **Kotlin or Compose Multiplatform**: good on Android, iOS UI less mature; no reuse of the
  C# domain.
- **React Native**: JavaScript, no reuse of the C# domain, a second toolchain to keep green.
- **Avalonia**: C#, but it draws its own controls instead of the platforms' native ones and
  its iOS support is younger than MAUI's.
- **Separate Swift and Kotlin apps**: the most native, but two codebases and no shared
  domain; only the extensions the platforms force (Watch, WidgetKit) are written in Swift.
- **Electron or a desktop web wrapper for the Mac**: slow and heavy; Mac Catalyst comes with
  the same MAUI project.
