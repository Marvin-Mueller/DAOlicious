# 0084. Native app screens with Blazor Hybrid: one UI for web and app

- Status: accepted; point 1 refined by [ADR 0088](0088-native-frame-around-shared-content.md)
  (the app's frame is native, only the content is Razor)
- Date: 2026-12-19
- Supersedes: point 2 of [ADR 0037](0037-native-app-with-dotnet-maui.md) (native MAUI pages
  for the main screens) and its rejection of Blazor Hybrid
- Keeps: ADR 0037 points 1 and 3 to 8, [ADR 0072](0072-shared-runtime-library-for-server-and-app.md)

Design and stages: [docs/plans/native-app.md](../plans/native-app.md), section "Blazor Hybrid".

## Context
ADR 0037 planned native MAUI pages for the app's main screens, styled from shared tokens.
On 2026-12-19 the maintainer set two new requirements: the design must look **as alike as possible
on every platform, the web included** (an Apple-style glass look everywhere), and the UI
should need **as little own development as possible**. Native MAUI pages fail both: the
platforms' controls look different on iOS, Android and the web, and every screen would be
built twice, once in Razor and once in XAML. The maintainer compared MAUI native, Blazor Hybrid and
Capacitor and chose Blazor Hybrid.

The obstacle ADR 0037 named still stands: the web pages render statically on the server
(SSR, form posts, no interactive render mode) and read household stores and `recipes.db`
directly, so they cannot run unchanged in a web view on the device.

## Decision
1. **The app's screens are Razor components shown in a `BlazorWebView`** inside the MAUI app
   of ADR 0037 point 1. Web and app render the same components with the same CSS, so the
   design (tokens, glass, accents, light and dark) exists once.
2. **A Razor Class Library `src/DAOlicious.UI`** holds the shared components. It references
   `DAOlicious.Domain` and `DAOlicious.Runtime` only, never `Data`, `Web`, SQLite or
   ASP.NET Core hosting. Components get their data through small interfaces declared in
   `DAOlicious.UI` (for example a recipe catalogue for a party); the web app implements them
   over `IRecipeQuery` and the household stores, the app over `DAOlicious.App.Core` (API
   client and local cache, ADR 0072 point 4). An architecture test keeps the boundary.
3. **Components work in both render modes.** On the web they keep rendering statically on
   the server (no circuit, no WebAssembly download, the cost cap of ADR 0003 holds); in the
   app they run interactively. Forms use `@formname` with `@onsubmit` handlers, which Blazor
   calls on the web's form post and on the app's submit alike; links are plain `href`s.
   Web-only behaviour (enhanced navigation scripts, view transitions, service worker) stays
   in `DAOlicious.Web`.
4. **The CSS stays in `DAOlicious.Web/wwwroot/css`** as the single source. The app project
   links those files into its own `wwwroot` at build time instead of copying them, so the
   app works offline and cannot drift from the web.
5. **Pages move one at a time**, starting with what the app needs first (recipe list,
   recipe page, shopping trip, cooking mode). A page moves when it is next for the app, not
   ahead of time. Rarely used text pages (help, news, roadmap, legal) keep opening the web
   app in the in-app browser (ADR 0037 point 2, second half, still applies).
6. **Native code only where the web view cannot reach**: scanner, widgets, Live Activities,
   Watch, Health (ADR 0037 point 6 unchanged), called from components through interfaces the
   MAUI app implements.

## Consequences
- One UI to build, review and test; a screen changed for the web changes in the app too.
- The look comes from CSS, so system controls do not give the app Liquid Glass for free;
  the glass look is the web's design system, the same on every platform.
- Moving a page means separating it from server stores behind the `DAOlicious.UI`
  interfaces. That is real work per page, but it is the same work ADR 0072 began for the
  runtime logic, and it makes the pages easier to test.
- Interactive rendering in the app brings component state and event handlers that the SSR
  web never needed; components must not assume a request per click.
- The MAUI app still needs the CI workflow on macOS runners (ADR 0037 point 7) and still
  rates on the device with the same code as the server (ADR 0037 point 3).

## Rejected alternatives
- **Native MAUI pages (ADR 0037 point 2)**: native controls and Liquid Glass on iOS, but a
  different look per platform and every screen built twice.
- **Capacitor around the web app**: the least work and an identical look, but the app would
  be the server's web pages in a frame, so it would not work offline beyond what the PWA
  caches, and the C# rating would not run on the device.
- **Interactive Server or WebAssembly render mode on the web too**: one render mode
  everywhere, but a SignalR circuit per visitor or a multi-megabyte download, against the
  one small machine of ADR 0003 and the fast first paint on phones.
