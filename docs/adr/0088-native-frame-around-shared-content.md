# 0088. Native frame around shared content in the app

- Status: accepted
- Date: 2026-12-20
- Refines: [ADR 0084](0084-native-app-screens-with-blazor-hybrid.md) (point 1: the app's
  frame is native, only the content is Razor) and, for the app only,
  [ADR 0085](0085-redesign-cookbook-under-glass.md) point 1 (the control layer)
- Keeps: ADR 0084 points 2 to 6, [ADR 0037](0037-native-app-with-dotnet-maui.md) points 1 and 3 to 8

Design and stages: [docs/plans/native-app.md](../plans/native-app.md), section "Native frame".

## Context
ADR 0084 puts whole screens, chrome included, into one `BlazorWebView`. The glass tab bar,
top bar, sheets and menus are then CSS imitations of iOS. They look close, but they do not
feel native: no system swipe back with the previous page underneath, sheets without the
system's detents and drag physics, menus without the system's look, no real Liquid Glass
(it refracts what lies behind it, which CSS cannot), no system haptics. Those are exactly
the parts a person touches all the time, and they decide whether an app feels like a
10/10 on the phone.

MAUI's own navigation types are thin wrappers over the platform controls
(`UITabBarController`, `UINavigationController`; Material bottom navigation and toolbar on
Android). Built with the current Xcode SDK, they get the system look of the OS they run
on, Liquid Glass on iOS 26 and later included, with no code of ours.

On 2026-12-20 the maintainer accepted the hybrid: native frame, shared content, with the
known price that bars and glass in the app look slightly different from the web.

## Decision
1. **The app's frame is native MAUI.** A `Shell` with the four tabs (Recipes, Plan,
   Shopping, Diary) and a navigation stack per tab provides tab bar, navigation bar with
   large title and system swipe back, toolbar buttons and their overflow menu. Sheets,
   context menus, share, haptics, alerts and the in-app browser are the platform's own,
   called through MAUI or small handlers in `Platforms/`. No CSS imitation of these in the app.
2. **Razor renders only the content.** Each native page holds one `BlazorWebView` showing
   one route of the shared components (`DAOlicious.UI`): lists, recipe text, forms. The
   app's layout has no top bar, tab bar, dock or sheet container; the web layout keeps
   them. Content scrolls under the native bars through the web view's own scroll view, so
   large titles collapse and the system's scroll edge effect applies.
3. **Chrome is data, not markup.** A page declares its chrome as a small record in
   `DAOlicious.UI` (title, toolbar actions, menu entries, whether it is a sheet). The web
   layout renders that record as today's HTML; the app maps it to native bars and menus.
   One declaration, two renderings, so texts and actions cannot drift.
4. **Navigation goes through one route table.** A pure table in `DAOlicious.UI` says per
   route whether it is a tab root, a pushed page, a sheet or a page opened in the in-app
   browser (ADR 0037 point 2). In the app a `LocationChanging` handler cancels in-content
   navigation and asks the frame to push, present or open it; the web ignores the table
   except for which routes render as sheets. The table is unit-tested on Linux.
5. **One web view per native page, one kept warm.** Swipe back needs the previous page
   alive underneath, so every pushed page and sheet gets its own `BlazorWebView`; the frame
   keeps one spare instance ready to hide the start-up cost. State that pages share lives
   in app-wide services (`DAOlicious.App.Core` cache and outbox), never in a web view.
6. **Colours and icons have one source.** The frame tints with the household's accent and
   uses ink and paper from `wwwroot/css/tokens.css` (linked, read at start), and the tab
   icons come from the same SVG icon set as the web (MAUI images built from it). Bar
   surfaces are the system's own material, not our glass tokens.
7. **Inside the content nothing changes**: the paper layer, verdict colours, cards and
   in-content controls keep the web's CSS (ADR 0085 points 2 to 6). Floating controls of
   ADR 0085 that are part of the frame (tab bar, top bar, sheets, menus, the recipe dock as
   a bottom toolbar) are native in the app and CSS on the web.

## Consequences
- The parts a person touches all the time behave exactly like the system: gestures,
  physics, accessibility, Liquid Glass and future OS looks come with each SDK update.
- The app and the web look slightly different at the frame; content looks the same. The
  design catalogue (`/design`) shows the frame per platform, not one picture.
- Pages must not draw their own chrome; a shared component that needs a button in the bar
  declares it in its chrome record. Reviews check that the record and the web rendering
  match.
- More web views mean more memory per stack level; stacks stay shallow (list, recipe,
  cooking mode) and the spike in stage 18c-3c measures it before more pages move.
- A small amount of platform code per OS (sheet detents, bottom toolbar, scroll-view link
  for large titles) lives in `Platforms/` handlers; nothing in Swift (ADR 0037 point 6 holds
  for Watch, widgets and Live Activities only).

## Rejected alternatives
- **Everything in one web view (ADR 0084 as written)**: identical to the web, but the frame
  stays an imitation: no real swipe back, sheets, menus or Liquid Glass.
- **Native MAUI pages for the content too (ADR 0037 point 2)**: native throughout, but every
  screen built twice and the shared design lost where it matters least to touch.
- **One web view with native bars on top, swapping routes inside it**: less memory, but swipe
  back would show a blank or a snapshot instead of the live previous page.
- **A third-party glass or custom tab bar package**: imitates the system again and adds a
  dependency that lags each OS release.
