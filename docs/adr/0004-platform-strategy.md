# 0004. Platform strategy: web and PWA first, native later

- Status: accepted; point 3 superseded by [0037](0037-native-app-with-dotnet-maui.md)
- Date: 2026-12-07

## Context
The app is used mainly on the phone. With .NET, UI code could be shared
between web and native apps (.NET MAUI Blazor Hybrid). Question: rebuild on
that now?

## Decision
1. **Now:** the web app stays the only interface. It becomes installable as a **PWA**
   (manifest, icon, service worker for offline reading). No
   extra code per platform, no app store accounts.
2. **Prepared, not anticipated:** pages consist of small
   Razor components without direct DB access (data via interfaces such as
   `IRecipeQuery`). Then they can be moved later without a rebuild.
3. **Only on concrete need** (criteria in [ADR 0018](0018-when-native-apps.md); offline
   use is covered by the PWA, [ADR 0017](0017-offline-mode.md)): move UI components into a Razor Class Library
   (`DAOlicious.UI`) and add a MAUI Blazor Hybrid app that talks to the server via
   the existing API. A new ADR for that.

## Consequences
- No extra effort today, the way to native apps stays open.
- Today's app renders statically on the server (SSR with form posts) and
  reads SQLite directly. A native app would need interactive
  components and an API for all data instead. That is why an RCL would be premature now:
  on its own it does not make the pages reusable.
- Architecture tests partly secure point 2 (web does not access SQLite directly).

## Rejected alternatives
- MAUI Blazor Hybrid right away: double build/release paths, app store accounts and
  cost, without benefit today.
- Separate native apps (Swift/Kotlin): no shared code.
