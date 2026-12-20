# 0018. When a native app becomes worth it

- Status: accepted; the criteria are met, the path is [0037](0037-native-app-with-dotnet-maui.md)
- Date: 2026-12-07
- Extends: [ADR 0004](0004-platform-strategy.md)

## Context
ADR 0004 keeps the installable web app (PWA) as the only interface and moves to native
apps "only on concrete need". The maintainer asked whether a native app will come. This ADR
names that need, so the decision is made on criteria and not on a feeling. Offline use
was the most likely reason and is now covered without native code (ADR 0017).

## Decision
We stay with the PWA while it can do what users need. A native app (most likely
.NET MAUI Blazor Hybrid as in ADR 0004, or a thin Capacitor wrapper around the web
app) is worth it as soon as **at least one** of these becomes a real, recurring need
that the browser cannot meet well:

| Need | Why the PWA falls short (state 2026-12) |
|---|---|
| Barcode scanner in the shop with a good feel (continuous scanning, torch, fast focus) | Camera in the browser works, but `BarcodeDetector` is missing in Safari; a JS scanner is slower and less reliable on iPhones |
| Home screen widgets (shopping list, recipe of the day) | Not possible from the web |
| Reliable reminders and push on iOS | Web push only for installed PWAs, no rich or scheduled notifications, no background tasks |
| Sync in the background without opening the app | Background Sync and Periodic Sync are missing in Safari |
| Deep OS integration: Siri/Shortcuts, Apple Health, Share extension with full control, Live Activities | Not reachable from the web |
| A running cooking timer on the lock screen and in the Dynamic Island (iOS Live Activity, Android ongoing notification with a live countdown); asked for on 2026-12-07 | Not reachable from the web; the PWA can only notify when a timer ends. Bridge until then: on iPhones a Shortcut hands the timer to the Clock app ([features/cooking-mode.md](../features/cooking-mode.md), point 5); on Android none |
| Store presence is needed to reach users (public launch, trust, payments) | Installing a PWA on iOS stays hidden in the share menu |

Not reasons on their own: offline use (ADR 0017), "feels more native" (design work),
camera photos for import (works in the browser).

## Costs and conditions
- Apple developer account: 99 USD per year, Google Play: 25 USD once. Both are
  **The maintainer's decision** (new accounts and costs); agents ask first.
- Review by Apple/Google for every release (days, possible rejections), signing keys,
  a second release path next to the automatic deploy to Fly.io.
- Prerequisites in the code (ADR 0004): pages without direct DB access, an API for the
  data the app needs, UI components in a Razor Class Library. These are built only
  together with the native app, not ahead of time.

## Consequences
- Requests for native features are checked against this table. If one applies, a new
  ADR proposes the concrete path (MAUI Hybrid vs. Capacitor) with costs, and the maintainer
  decides on the accounts.
- Until then every feature ships to all devices at once, without stores.

## Rejected alternatives
- Native app "to be ready": two release paths and store costs without a feature that
  needs them.
