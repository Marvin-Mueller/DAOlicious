# Native app: decision basis (wish 18a)

Status: decided (content with Blazor Hybrid since [ADR 0084](../adr/0084-native-app-screens-with-blazor-hybrid.md), native frame since [ADR 0088](../adr/0088-native-frame-around-shared-content.md)); 18b parts 1 and 2 built, 18c to 18g open · Date: 2026-12-08 · Origin: automatic (the maintainer's wish 18a,
`native-design`) · Decision: [ADR 0037](../adr/0037-native-app-with-dotnet-maui.md) ·
Direction: [big-directions.md, section 18](big-directions.md#18-native-app)

Docs only, no code. This stage fixes how the native app is built, so 18b to 18g can be
planned and built in parallel without each one re-deciding the platform.

## Problem and benefit

The maintainer wants DAOlicious as a native app on iPhone, iPad, Mac, Apple Watch and Android, from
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
| 18c `native-app-core` | `src/DAOlicious.Runtime` and `src/DAOlicious.App.Core` (ADR 0072), then `src/DAOlicious.UI` and `src/DAOlicious.App` (ADR 0084): shared Razor screens for list, recipe page, shopping trip, cooking mode in a `BlazorWebView`; local SQLite cache and outbox; CI workflow `app.yml` |
| 18d `native-scanner` | Camera scan with torch in C# (platform APIs), answer from the server's product rating (built, see "Product scanner as built") |
| 18e `native-widgets-health` | WidgetKit and ActivityKit in Swift (`native/apple/`), Android widget and timer in C#, HealthKit and Health Connect writes; built in stages, see "18e: stages" |
| 18f `native-watch` | SwiftUI watchOS companion over WatchConnectivity (built, see "Watch app as built") |
| 18g `native-distribution` | TestFlight and Play internal testing; the maintainer's account decision |
| 18h `native-store-map` | Big wish, not before the maintainer says go: see below |

### 18e: stages

Each stage is useful alone, and only two of them need Swift. Order by what a cook misses first.

| Stage | Scope | Waits for | State |
|---|---|---|---|
| 18e-1 `native-widgets-health` | Android: the time left of a running timer on the lock screen, among the notifications and, from Android 16 QPR2, in the status bar | 18c-4e | done, see "Running timers as built" |
| 18e-2 `app-live-activity` | iPhone: Live Activity on the lock screen and in the Dynamic Island, with AlarmKit so that it also rings past the silent switch; Swift in `native/apple/` | 18c-4e | done, see "Lock screen timers as built" |
| 18e-3 `app-widgets` | Android: home screen widgets for today's dishes and the open shopping lines, in C# | 18c-4d | done, see "Home screen widgets as built" |
| 18e-3b `app-widgets-iphone` | The same two widgets on the iPhone with WidgetKit, reading the same `HomeGlance` from an app group | 18e-2 (brings the widget extension) | done, see "Home screen widgets on the iPhone as built" |
| 18e-4 `app-health` | Diary nutrition written to Apple Health and Health Connect, replaces the shortcut of 12h | 18c-4i | done, see "Health apps as built" |
| 18e-5 `app-alarm-heard` | iPhone: no timer stays silent when its alarm or notification cannot be heard | 18e-2 | done, see "Lock screen timers as built" |

**Running timers as built (18e-1).** `TimerAlarms` posts a silent, ongoing notification with the
system's own countdown (`Chronometer`) next to the alarm it sets, so nothing in the app has to run
while it counts.

- It has the tag and id of the ring: cancelling, adding a minute and dismissing need no second path, and
  the ring takes its place.
- It has a channel of its own ("Running timers", low importance): switching it off keeps the ring.
- From Android 16 (QPR2, API 36.1) it asks to be a Live Update, which adds a countdown to the status bar.
  The system and the person decide; everywhere else it stays an ordinary notification.
- From Android 14 it can be swiped away on an unlocked phone. The timer goes on and rings.
- No buttons: the page keeps the timers, so stopping one without the page would need a second
  owner. A tap opens the step.

**Lock screen timers as built (18e-2).** From iOS 26.1 `TimerAlarms` hands a timer to AlarmKit instead of the
notification centre: the system counts, draws the Live Activity and rings, also past the silent switch and a
Focus. Older systems, the Mac and an alarm the system refuses keep the notification.

- **Two parts in Swift**, one Xcode project `native/apple/Phone`. `DAOliciousAlarms` is a framework with four C
  functions, because AlarmKit has no Objective-C side that .NET could bind; `Timers/LockScreenTimers.cs` calls
  them. `DAOliciousWidgets` is the widget extension that draws the countdown and the home screen widgets (18e-3b),
  so it runs from iOS 17.5 and only the countdown asks for 26.1.
- **Build.** `BuildPhoneParts` in the app's project runs Xcode, `AddPhoneParts` hands the results to the .NET
  SDK, which embeds and signs them. A device build needs a profile for `dev.daolicious.app.widgets` too (18g).
- **One question.** Alarms have a permission of their own. Whoever refuses it is not asked for notifications
  next; the page then rings while it is on screen, and notifications allowed earlier still show. A question that
  failed is no refusal: then the app asks for notifications.
- **Who rings is known per timer** (`CookAlarm.By`: alarm or notification). When a timer ends, only the
  permission and the sound of what took it count, so the page rings when that one is silent
  (`CookAlarms.RungByDevice`). The silent switch and a Focus cannot be asked for: a notification they mute stays
  silent.
- **A new key per end time** (`CookAlarms.Key`): with another minute a timer becomes a new alarm, so it cannot
  collide with the old one while the system is still taking that away.
- **No pause or cancel on the lock screen,** for the same reason as on Android: the page keeps the timers. The
  ring has the system's stop button; the finished timer stays in the app until it is dismissed there, as after
  a notification. A tap opens the step.
- The colour is the app's accent from `tokens.css`, handed over with each timer; the texts come from the page.
- **Not seen yet: the countdown and the ring.** The iOS 27 simulator denies the permission without ever asking
  (a [known fault](https://developer.apple.com/forums/thread/849449) of the simulator, iPhones ask). Checked in it
  (run 51205969407): both Swift parts are in the app, C# and Swift hear each other, and after a refusal the
  timers go on without an alarm. The question, the look on the lock screen and in the Dynamic Island, the ring on
  silent, one more minute and the tap need a real iPhone at 18g.

**Home screen widgets as built (18e-3).** Two widgets, "Today" (the day's dishes, each with the verdict
for its own party and, unless only one person ever eats, whom that is) and "Shopping" (the open lines and how many there are). A tap opens the recipe, the
week or the list.

- The app writes a `HomeGlance` (`DAOlicious.UI`, `Widgets/`) whenever the household on the device
  changed: finished words, no rating left to do. A widget only reads it, so it works while the app is
  not running, and signing out empties it. Before the first one it asks to open the app.
- It holds the dishes of seven days, so a new day needs no app. The system redraws once an hour.
- **A widget never syncs.** An hourly request per phone would keep waking the server's machine, which
  sleeps to save cost. So what others change shows once the app was open. After a week without the app
  "Today" asks to open it: it knows neither the plan nor a fresh verdict, so it does not say that nothing is planned.
- A line somebody does not tolerate says so with a sign and words, as on the list.
- **A verdict is never cut:** "Passt nicht" cut short reads "Passt". The title has a row of its own, below
  it come the verdict and whom it is for, and the meal only where it fits beside them. The smallest sizes
  (`xml/widget_*.xml`) follow from that, for the longest words of every language.
- With large text the widget's title makes room for the first row, so its verdict stays. A long quantity
  is shortened before the name of what to buy.
- Only whole rows, as many as fit. "+1" next to "Today" names the dishes left out, the list's title counts
  all open lines. No ticking yet.
- The launcher draws the layouts, so colours and names are Android resources; `HomeGlanceTests` compares
  them with `tokens.css` and the locale files.
- `scripts/app-screens.sh` photographs both, at a usual and at their smallest size (`WidgetPictures`), because placing real ones
  needs somebody to drag them.

Rejected: a widget that reads the household's database itself (it would have to rate, and to know who is
signed in, which asks the server), and a scrolling list (needs a service of its own below Android 12).

**Home screen widgets on the iPhone as built (18e-3b).** The same two widgets, small, medium and large, in
Swift (`Shared/GlanceViews.swift`). `HomeWidgets` decides for both systems when a new glance is due.

- **Handed over in writing.** The app gives a `PhoneGlance` (the `HomeGlance` and the words around it) to one C
  function, which stores it in the app group `group.dev.daolicious.app` and has the widgets drawn again. The words
  travel along because the extension could not choose the app's Swiss German or a plural. It has only three of its
  own: the two names in the system's list, and "Open the app" for before the first glance.
- **A new day needs no app:** the timeline of "Today" has an entry for each of the next seven midnights. Like on
  Android a widget never asks the server.
- **SwiftUI measures.** `ViewThatFits` takes as many whole rows as fit and puts what does not fit side by side
  below each other. The verdict gets smaller before it would be cut. Text grows up to the largest
  standard size; at the accessibility sizes the small widget would lose whom a verdict is for.
- **The small widget is one target:** the dish when only one is planned, otherwise the week. In the others each
  dish opens its recipe.
- `HomeGlanceTests` pins the JSON's names, the colours, the words and the app group. `scripts/app-screens.sh`
  photographs the extension's own views (`Alarms/WidgetPictures.swift`), with a build for pictures only.
- **Checked in the simulator** (run 51280734408): the views in light and dark, and that the app's glance arrives in
  the app group. No widget was placed, so the extension reading it there is not seen yet.
- For 18g: the app group belongs into the profiles of the app and of `dev.daolicious.app.widgets`. Placing the
  widgets, the tinted and clear home screen and the tap need a look on a real iPhone then.

**Health apps as built (18e-4).** The "⋯" of a meal with nutrition values has a row "Add to Apple Health"
or "Add to Health Connect", and once it is there "Remove from ...". `DiaryHealthRow` (`DAOlicious.UI`) is the row,
`HealthLog` (`DAOlicious.App.Core`) the logic, `Health/HealthStore` in the app writes, one file per platform.

- **One tap per meal, as with the shortcut.** Nothing is written on its own. Only the account's own diary
  has the row, because the values are about the body of the phone's owner.
- **Same numbers as the web.** `HealthMeal` (`DAOlicious.Runtime`) rounds and turns salt into sodium for both.
- **Never twice.** What is written carries the diary entry's id; writing again replaces it.
- **Deleting an entry** takes its values out too, also when it was deleted on the web or another
  device: `HealthLog` starts with the app, compares then and after every sync, and tries again after a failure.
  It leaves a meal alone when its person's diary is not in the answer, and when the entry got too old
  for the diary (`DiaryEntry.KeepDays`, a week of margin): nobody deleted that one.
- **What was written is noted on the device**, before the writing, so a meal is never in the health app
  unknown to the app: entry, person, time and which values. While one of these values can no longer be deleted
  because the person turned it off, the meal does not count as removed. Signing out forgets the notes, and
  the values then stay in the health app.
- **Write only.** The app asks for no permission to read. On an iPhone each value can be allowed alone; only
  the allowed ones are written. Without any, the row says where to allow it.
- **Health Connect from Android 14**, where it is part of the system. Below that it is a separate app with a
  library of its own; the row does not show there, nor on a Mac.
- For 18g: the HealthKit capability needs the team's profile, and Google Play asks for a declaration of the
  health permission. `HealthPrivacyActivity` is the page Android demands for it.
- **Not yet seen on an iPhone:** the unsigned simulator build has no `application-identifier` entitlement, so
  HealthKit refuses to ask ("Missing application-identifier entitlement"). Check asking, writing and removing
  with the first signed build (18g).
- The web keeps its shortcut for the installed web app.

### 18h `native-store-map` (big wish)

The web app learns the order of a store from the ticks (ADR 0079). A map with positions
needs what only an app gets: the motion sensors. During a trip the app counts steps and
reads the heading (pedestrian dead reckoning, no camera, no GPS indoors), straightens the
path to right angles (aisles are straight), and anchors it where it knows where the person
is: the entrance at the first tick, the checkout at the last, every tick at its line's
learnt place. Several trips are averaged into one schematic per store, drawn like a metro
map: the walk as a line, departments as stretches, open lines as stops. Rough on purpose:
it shows "where", not "how many metres". Positions stay on the device and in the
household's files like the tick log; nothing is shared between households. Open questions
for its design stage: iOS motion permission wording, battery use, stores with two floors.

## 18c `native-app-core`: build plan

Status: stages 1 (#403) and 2a (#576) done; screens replanned as Blazor Hybrid (2026-12-19) ·
Structural decisions: [ADR 0072](../adr/0072-shared-runtime-library-for-server-and-app.md),
[ADR 0084](../adr/0084-native-app-screens-with-blazor-hybrid.md), [ADR 0088](../adr/0088-native-frame-around-shared-content.md)

**Finding.** The app may reference only `DAOlicious.Domain` (ADR 0037), but the code that
rates stored flags for a party (`RecipeEvaluation`) and the records the API sends live in
`DAOlicious.Data` and `DAOlicious.Web`. They are pure, so they move into a shared pure
library first (ADR 0072). Without that, the app would copy the rating path.

**Fit.** No new screens in the web app, no new stores or settings. The app mirrors the web
app's tabs (Recipes, Plan, Shopping, Diary) and "Today for" chips: the tabs, bars and sheets
are native (ADR 0088), the content is the same Razor components (ADR 0084); texts from `Locales/*.json`; the CSS files of `DAOlicious.Web` linked
into the app, so there is no second style source and no token generator. Help, news and
roadmap open the web app in the in-app browser (ADR 0037 point 2).

| Stage | Scope | Builds on Linux CI | State |
|---|---|---|---|
| 18c-1 `runtime-library` | `src/DAOlicious.Runtime` (ADR 0072): move the pure read models, `RecipeEvaluation`, portions, shopping-list and week-plan logic (and the step and season helpers they use) out of `Data`, namespaces unchanged; no behaviour change | yes | done (#403) |
| 18c-2a `app-contract` | move the `/api/app/v1` contract records (and `ErrorResponse`) from `Web` into `Runtime`, with the contract's JSON settings and route prefix (`AppApiContract`) and a snapshot test of every request and answer shape (`tests/DAOlicious.Web.Tests/Snapshots/app-api-v1.txt`) | yes | done (#576) |
| 18c-2b1 `app-core-client` | `src/DAOlicious.App.Core` + tests: typed client for `/api/app/v1` with timeouts and the `X-DAO-Api` check, party resolution and on-device verdicts with a fixture test "device = server" | yes | done (#732): `AppApiClient`, `DeviceHousehold`, `PartySelection` moved into `Runtime`; the layer rule for `App.Core` is a self-test in `tests/DAOlicious.App.Core.Tests` until the maintainer adds it to `LayerRulesTests` |
| 18c-2b2 `app-core-cache` | `DeviceData` in `DAOlicious.App.Core`: SQLite cache (recipes with flags, household, list, plan, diary) and the outbox replaying ticks, plan and diary changes in order (ADR 0017 rules); `/stored-recipes` fills the recipe cache in one call | yes | done (#783), see "Data on the device" |
| 18c-3a `shared-ui` | Razor Class Library `src/DAOlicious.UI` (ADR 0084): first shared components (verdict chip, recipe card, recipe list) with their data interfaces, implemented in `Web` over `IRecipeQuery`; the web pages use them unchanged in look; architecture test "UI depends only on Domain and Runtime" | yes | first part done (#658): text catalogue, verdict badge, icon, recipe row, season mark |
| 18c-3b `app-shell` | `src/DAOlicious.App` (MAUI Blazor Hybrid, not in `DAOlicious.slnx`; each OS restores only its targets: Apple on macOS, Android elsewhere, so neither runner needs the other's workloads): `BlazorWebView` with the tab shell and the recipe list from `DAOlicious.UI`, data from `DAOlicious.App.Core` (or the demo recipes until 18c-2b), CSS linked from `DAOlicious.Web/wwwroot/css`, Locales embedded; simulator smoke run with a screenshot in `app.yml` | no (needs MAUI workloads) | first build: recipe list over made-up demo recipes, recipes tab only |
| 18c-3c `app-native-frame` | Native frame (ADR 0088): `Shell` with the four tabs and a navigation stack each, one `BlazorWebView` per page plus one kept warm, the route table in `DAOlicious.UI` with Linux unit tests, a `LocationChanging` handler that pushes instead of navigating, the app layout without web chrome, the web view's scroll view linked to the bar (large title, scroll edge effect); tab icons from the shared SVG set, tint from `tokens.css`; spike numbers (start-up per page, memory at depth 3) in the PR | no (route table: yes) | done (#771), see "Frame as built" |
| 18c-3d `app-page-chrome` | Chrome record in `DAOlicious.UI` (title, toolbar actions, menu entries, sheet or page); the web layout renders it as today's top bar and menus, unchanged in look; the app maps it to the navigation bar, overflow menu and context menus; the recipe dock becomes a bottom toolbar | yes for the web half | done (#786) without context menus, see "Chrome as built" |
| 18c-3e `app-sheets` | Sheet routes as native sheets: `UISheetPresentationController` with medium and large detents and grabber on iOS, a bottom sheet on Android, each with its own web view; "why" and substitutes with their content shared in `DAOlicious.UI`; the web keeps its popovers | no (routes and content: yes) | done (#788), see "Sheets as built" |
| 18c-3f `app-native-feel` | System share sheet, haptics, native confirmations, pull to refresh, keyboard that goes down with the finger; see "Native feel as built" | no (bridge script: yes) | done |
| 18c-3g `app-screens` | Pictures of the main pages (light and dark, iPhone and Android) in `app.yml` for the visual review, see "Pictures of the app" | no | done |
| 18c-3h `app-list-sheets` | "Today for" and the list's filters and order as sheet routes: both need the household and a real recipe list on the device, so after 18c-2b2; with a haptic when "Today for" changes a verdict; see "List sheets as built" | no | done (#822) |
| 18c-3i `app-android-bars` | Android's status bar, toolbar icons, dock strip and sheets in the app's colours, also when the phone switches theme; see "Android bars as built" | no | done |
| 18c-4a `app-trip-cooking` | Recipe page, reading part: verdict, ingredients and steps from shared components, every reason a link to its native sheet | UI half: yes | done, see "Recipe page as built" |
| 18c-4b `app-recipe-adapted` | The household's recipes in the app (list, recipe page, sheets) from `DeviceData`, rated for "Today for"; adapted view with its switch, our version and the original, amounts for the party, the note | UI half: yes | done (#819), see "Household's recipes as built" |
| 18c-4c `app-cooking-mode` | Cooking mode moved into `DAOlicious.UI` and shown in the app: steps, timers, screen on | UI half: yes | done, see "Cooking mode as built" |
| 18c-4d `app-shopping-trip` | Shopping trip (departments, add, tick off offline) from `DAOlicious.UI`; the household's data on the device follows the sign-in | page: no; `ShoppingTrip` and `HouseholdSync`: yes | done (#823), see "Shopping list as built" |
| 18c-4e `app-timer-alarm` | A cooking timer rings as a system notification (UserNotifications, AlarmManager), also on another page, in another app or on the lock screen; before anyone cooks with the app (18g) | rules and script: yes | done, see "Timer alarms as built" |
| 18c-4f `app-recipe-changes` | Changing a recipe in the app: favourite on the top bar, note and portions as native sheets, sent through the outbox | UI half: yes | done, see "Changing a recipe as built" |
| 18c-4g `app-recipe-photos` | Recipe photos in the app: over the device token, kept on the device, on the list and the recipe page | server and cache: yes | done, see "Recipe photos as built" |
| 18c-4h `app-week-plan` | The tab "Woche": the week with dishes and lights, plan, move and remove a dish, "cooked" | UI half, move and "cooked": yes | done, see "Week plan as built" |
| 18c-4i `app-diary` | The diary tab: days with their entries, "Ohne Beschwerden", meals and complaints as native sheets, also offline; hints, tests and the report open the web page | page: no; `DiaryLog`, `DiaryTimeline` and `DeviceData`: yes | done (#885), see "Diary as built" |
| 18c-5 `app-sign-in` | Passkey sign-in (AuthenticationServices, Credential Manager) against `/api/app/v1/sign-in`, token in Keychain/Keystore; the server's `.well-known` files and its check of an app's origin | session and server: yes | done, see "Sign-in as built"; the system dialog itself can only be tried with a signed app (18g) |

### Native frame (ADR 0088)

Decided 2026-12-20: the app gets a native frame around the shared content, so what a person
touches all the time (tab bar, navigation bar, swipe back, sheets, menus, share, haptics) is
the system's own, Liquid Glass on iOS included. Razor stays the content: lists, recipe
text, forms. The price, accepted by the maintainer: bars and glass in the app look slightly
different from the web; the content looks the same.

| Part | App | Web |
|---|---|---|
| Tab bar, navigation bar, large title, swipe back | MAUI `Shell` (system controls) | CSS top bar and tab bar (ADR 0085) |
| Toolbar buttons, overflow and context menus | native, from the page's chrome record | HTML from the same record |
| Sheets | native sheet with detents, own web view | `<dialog>` |
| Recipe dock | bottom toolbar | CSS dock |
| Share, haptics, alerts, in-app browser | platform APIs through MAUI | Web Share, none, `<dialog>`, new tab |
| Content (cards, lists, forms, verdicts) | shared Razor components, web CSS | the same |

Rules for every page that moves into `DAOlicious.UI`: no own top bar, tab bar or sheet
markup in the component; chrome goes into its record; links are plain `href`s whose target
the route table classifies. Stages 18c-3c to 18c-3f come before 18c-4, so the recipe page,
shopping trip and cooking mode move straight into the native frame.

**Frame as built (18c-3c).** `Frame/AppShell.cs` holds the tabs and carries out what the route
table `AppRoutes` (`DAOlicious.UI/Navigation`) decides. Each web view gets its route through a
`FrameAddress`; the spare one waits without a route, so it only has to render. Decisions later
stages build on:

- A page the app cannot render yet has a `Browser` row and opens in the in-app browser. The
  change that moves it into `DAOlicious.UI` turns the row into `Page`; a test fails when a web
  page has no row. Sheets have a kind of their own (18c-3e), below.
- Links to the same path (jumps, filters) stay in the web view, everything else leaves it.
- MAUI's Shell paints opaque bars and has no large titles on iOS, so `Frame/AppleFrame.cs`
  replaces its bar appearance with the system's own and ties the scroll view to the bars.
- Web views of pages that left their stack are ended by hand (`AppShell.ReleasePopped`): each is a
  process of its own.
- Android has no spare web view: Shell gives every page its own context there, and MAUI starts a
  web view again when the context changes.
- A pushed page has no title in the bar until it has rendered and handed over its chrome.

**Chrome as built (18c-3d).** A page declares a `PageChrome` (`DAOlicious.UI/Navigation`): title,
buttons, menu, dock. Each entry has one of a few actions (open a link, open the source, raise a
sheet, submit a form, change the recipe, print). `RecipeChrome` builds it for the recipe page,
`AppChrome` the help and settings buttons.

- The web renders the recipe page's bar, "⋯" sheet (`RecipeMoreRow`) and dock from the record and
  looks the same as before. The other web pages keep their back link and heading; each gets a
  record when it moves into `DAOlicious.UI`.
- In the app a page hands its record to the frame through `<FrameBars>`. Buttons and menu are MAUI
  toolbar items, which are the navigation bar's own buttons and pull-down menu on iOS. The dock is
  the navigation controller's toolbar on Apple platforms and a button row on Android (`FrameDock`).
- `PageChrome.ForApp` drops entries the app cannot carry out yet, so there are no dead buttons. The
  stage that adds an action sets its `InApp`: the recipe's own sheets ("Share", note, portions),
  forms and changes with 18c-4.
- Whether a route is a sheet stays in the route table (18c-3e), not in the record.
- No context menus: no page of the web app has one, so there is nothing to map. A recipe row's
  menu is a new function and gets its own decision with 18c-4.
- The demo recipes exist only in the app, so "Cook" and "Edit" open a page the web app does not
  know until the app reads the household's recipes.

Measured in the iPhone simulator on the CI runner (Debug build, slower than a release build on a
device; from the tap to the page's render):

| | Run 1 | Run 2 |
|---|---|---|
| First page after the frame starts | 5.0 s | 7.0 s |
| Push with the spare web view | 351 ms, 307 ms | 675 ms |
| Push without it | 699 ms | 1072 ms |

Memory: about 21 MB per web view process, 120 to 135 MB for the app itself; four pages deep plus
the spare is about 260 MB together.
The processes of popped pages end: after five rounds forward and back there were still two (the
list and the spare), and a push with the spare took about 100 ms (run 50932642675).

**Sheets as built (18c-3e).** A `Sheet` row in `AppRoutes` makes a link open in a `FrameSheet`
(`Frame/FrameSheet.Apple.cs`, `FrameSheet.Android.cs`) over the current page. Only the app has these
addresses (`AppRoutes.Why`, `AppRoutes.Swap`); the web opens the same content in a popover.

- Shared content without a frame: `WhyReason` and `SubstituteFacts` in `DAOlicious.UI`. What needs
  the household's stores (keeping a substitute, splitting a portion) stays in the web's
  `RecipeWhySheet` and `SubstituteSheet` and comes in through slots; the app fills them in 18c-4.
- A sheet opened from a sheet lies on top of it. A link from a sheet to a page or tab closes all
  sheets first; a link back to the page underneath only closes them.
- iOS shows the system's close button in the sheet's bar, because the Mac has no swipe down.
- Android puts the web view at its full height into a nested scroll view: a web view alone does not
  pass its scrolling on to the bottom sheet. The dialog brings its own Material 3 theme, because
  MAUI's activity theme lacks the colours of the drag handle.
- A link tapped in a sheet that is already sliding out does nothing: the system refuses to present
  over it.

**Android bars as built (18c-3i).** All colours come from `tokens.css` through `FrameColors`.

- `MauiAndroidSystemBarsUseMauiChrome` (project file) lets MAUI carry the bars' colours on behind the
  clock and the system buttons. Whether those are dark or light is set in `MainActivity`.
- MAUI never tints toolbar pictures on Android; `Frame/AndroidBars.cs` does, whenever the items or the
  bar's colour change.
- A page's own background is `VisualElement.BackgroundColorProperty`: inside `AppShell` the short name
  means the bar's colour.
- A theme switch does not restart the app, and an open sheet keeps the Material theme it was made with,
  so `FrameSheet` paints its frame and handle again itself, and sets the clock and the system buttons
  of its own window. Its style (`FrameSheetDialog`) turns on edge to edge, otherwise a strip of the
  page shows under the sheet.
- The strip behind the system buttons has a colour of its own (from Android 15 on only with three-button
  navigation). MAUI sets it only while the tab bar shows, so `MainActivity` sets it too on every theme switch (recipe page, cooking mode).

**Recipe page as built (18c-4a).** `RecipeContent` (`DAOlicious.UI`) is the page below the native
bars, put together from the same parts as the web's `RecipeDetail`:

- Shared parts: `VerdictSummary`, `RecipeLine` (one ingredient line), `RecipeSteps`, and below them
  `AmountLine`, `CheckLine`, `AdaptedText`. The web page keeps what needs the household's stores
  (homemade lines, photos, changing portions) and puts it into their slots.
- `WhyOpener` (used by the line's chip, `LineWhy`) is the one place that knows both ways to a reason: a popover on the web, a link to the
  sheet's route in the app. `FlagText.BlockingFirst` gives the order both count by.
- `DeviceMeasures` replaces the request cookie inside components, so they need no `HttpContext`.
- Ticks last as long as the page is open.
- The demo recipes are stored with flags and rated on the device by `RecipeEvaluation`. They are plain
  code, so `AppRecipeContentTests` renders the page with them on Linux, without the MAUI workloads.

**Household's recipes as built (18c-4b).** `AppRecipes` (`DAOlicious.App.Core`) is what every recipe
screen reads: the household's recipes when signed in, else the samples, rated on the device for
"Today for". It only reads; `HouseholdSync` loads, sends and deletes. `State` says whether the recipes
are on their way, failed to come, or are none; a page without them shows `SyncGap`.

- A start without a kept sign-in deletes what is stored. When the device's safe cannot be read,
  nobody is signed in but nothing is deleted (`AppSession.KeptUnread`): unsent changes would go with
  it. When the server has refused the token, the session ends even if the safe cannot be read.
- `/stored-recipes` also carries the original next to our version, and favourite, corrected portions
  and note (`AppRecipeExtras`), and which lines an own recipe stands for (`Homemade`). The amounts
  need the portions, the bar the favourite.
- `AdaptedView` (`DAOlicious.UI`) and `LeftOutLines` (`DAOlicious.Runtime`) decide what the adapted view changes, for both
  pages; `SwappedLine`, `SplitLine` and `RecipeAdaptSwitch` draw it. The sheets and the cooking mode
  carry the chosen text in `?version=`, because our version and the original have different reasons.
- Every reason stays reachable: from its line, for a homemade one from the line its own recipe stands
  for, else from "Watch out for" above the list. Ticks live in the page (`LineTicks`), one set each for the ingredients and the steps of a text.
- On Android `data_extraction_rules.xml` also keeps the household's file out of the copy to a new phone.
- Not in the app yet: versions written by a language model (the app shows the marked substitutes)
  and hard-to-find hints.

**Sign-in as built (18c-5).** `AppSession` in `DAOlicious.App.Core` runs the exchange (options,
dialog, token) and holds who is signed in; `Accounts/` in the app has the two system dialogs and
the safe. Decisions later stages build on:

- The app starts without a wall: while nobody is signed in the list shows the samples and a
  line with the way to sign in; signed in, the household's own recipes take their place.
- A start without a connection stays signed in; only a server that refuses the token ends the
  session. Signing out needs the server, otherwise the token would stay valid there.
- An app sends no `Origin` header, so Identity's own origin check refused every app. The server
  now accepts, for the app's routes only, its own address (Apple) and the hash of a configured
  signing certificate (Android); see `NativeAppIdentity`.
- The Keychain outlives a deleted app, so the first start after an installation empties it
  (`DeviceSafe`); nobody ends up signed in as the person who had the app before.
- Android keeps no backup of the app's data (`allowBackup="false"`): the token stays on the
  device, everything else comes from the server.
- For 18g: set the Android fingerprint and the Apple team id ([hosting](../hosting.md#native-app)),
  sign iOS with the associated-domains entitlement, give Mac Catalyst the same entitlements (an
  unsigned Mac build with them does not start), then try the dialog on real devices.

**Native feel as built (18c-3f).** The shared components keep calling the web platform, and in the
app the device answers (`wwwroot/device.js` to `Frame/DeviceBridge.cs`), so no component has a
second version for the app and 18c-4 can move pages without touching these spots:

| Web markup or call | In the app |
|---|---|
| `navigator.share` with text or a link | system share sheet; files are refused, so the page's own fallback applies |
| `navigator.vibrate`: one buzz, or a pattern (finished timer) | light tap, or one long buzz |
| checkbox, radio or `aria-pressed` button | light tap |
| `<details class="confirm">` with only a button | native confirmation (action sheet on Apple, alert on Android, where a long title is cut off), then the same form is sent; without an answer from the device the page opens its own |
| `<details class="confirm">` with a field | unchanged, a native sheet has no fields |

- A tab's first page can be pulled down. It then syncs the household (18c-3h), renders again and
  reads its data anew.
- The web view already shows the system's bar with "Done" above the keyboard, so there is no own
  keyboard toolbar.
- Not yet seen on an iPad or Mac: the share popover's place. The button's rectangle is converted
  from the page to the presenting view (`AppleFrame.OnScreen`); check it with the first page that
  shares (18c-4).
- A choice in "Today for" that changes a verdict is felt (`DeviceBridge.VerdictChanged`, 18c-3h).

**List sheets as built (18c-3h).** Signed in, the app's list is the household's, rated on the
device. "Today for" (`/for`), the filters (`/filter`) and the order (`/sort`) are sheet routes.
Decisions later stages build on:

- `HouseholdSync` (`DAOlicious.App.Core`) is the one place that syncs, see "Household data in the
  app, as built" below.
- Pages take recipes from `AppRecipes`, which answers with the household or, signed out, with the
  samples. A page inherits `HouseholdView` to read again when the household or the choice changes.
- "Today for" is the device's own choice and holds until 04:00, as on the web (ADR 0006). The
  server does not learn it, so phone and web can cook for different people on one evening.
- The list's view travels in the address (`RecipeListView.Url` and `FromAddress`), so a sheet gets
  it and the button hands the new one back. Closing the filter sheet otherwise changes nothing.
- Web and app share the choices themselves (`AudienceChoices`, `RecipeFilterFields`,
  `ActiveFilters`, `SortChoices`) and the row's facts (`RecipeListFacts`); a test holds the
  device's row equal to the server's.
- "Only what everyone likes" is offered only in the recipes' own language: the translated
  ingredient names a dislike in another language is compared with are not on the device.
- Recipes in the trash are not sent to the device.
- Not on the device yet, so not offered: search, hearts, own categories, stars, "Tolerated by
  everyone", the pantry and "I still have".

**Changing a recipe as built (18c-4f).** Favourite, portions and note are changes like a ticked line:
they count on the device at once and wait in an outbox lane of their own (`OutboxLane.Recipes`).

- `POST /recipes/sync` takes them in order and answers with what the household now keeps with the
  changed recipes. Each change names the state wanted, so sent twice it changes nothing. The rules
  both sides share are in the runtime library (`RecipeNotes.Clean`, `Portions.Correction`: the
  recipe's own number stores nothing).
- The answer replaces that part of the stored recipes. They are then no longer what the server's
  version names, so the next load asks for all of them (`DeviceStore.CompleteRecipes`); otherwise a
  favourite taken back on the web would answer "nothing changed" and stay on the device.
- The last one to write a note wins, as on the web. A note written offline replaces one that
  someone else wrote meanwhile.
- On the bars: `ChromeChange.OnDevice` hands the favourite to the page, `ChromeSheet.AppPath` names
  the native sheet that has a web popover's content. The samples offer neither.
- `RecipeNoteFields` and `RecipePortionsFields` are the web's fields too. The app's sheets take over
  what is kept once, so a sync cannot replace what someone is typing.
- The household's correction counts for both versions of a recipe. Without one, each version's amounts
  count in the portions it is written for, as on the web's recipe page.
- A refused change (usually the recipe was deleted meanwhile, also when it can still be restored) shows on the recipe list until closed,
  with the text of a refused note so that nobody loses it (`RefusedNotice`, also on the shopping list).
- The list's filter "Favourites" works in the app now, and its search finds words from the notes.

**Week plan as built (18c-4h).** `PlanWeek` (`DAOlicious.UI`) is the tab "Woche"; the web's
`/week` shares its week strip, dish link and hints (`PlanWeekNav`, `PlanMealLink`) and the rating of the
dishes (`ShownMeal.Week`: each dish for its own party, leftovers and fresh buying included).

- Three native sheets: `/week/choose` asks for a recipe for one meal (fitting ones for "Today for", with a
  search), `/recipe/{id}/plan` plans it (also from the recipe's bar), `/week/meal/{id}` changes one dish. Each
  leads back to the day in the week.
- **Moving** is a change of its own in `/week-plan/sync` (`AppPlanChangeKind.Move`), with the rules of the web's
  "Verschieben" (`MealPlanEndpoints.Move`). It names the day wanted, and it travels alone
  (`DeviceSync.Batch`): repeated together with a later move or plan, it would undo that one or merge two dishes. An
  older server does not know it and refuses the change, which the week then says.
- A request never plans a dish and takes one away from its meal: repeated after a lost answer, the plan would
  find the meal empty and bring the dish back. Once a move of a dish waits, removing it takes nothing
  back but goes out last (`MealUndo`).
- "Cooked" writes the diary of everyone the dish was planned for whose diary this account may write
  (`CookedMeals`, the web's rule too), once a day; a deleted recipe counts by the dish's title.
- The lines to buy fresh on the cooking day follow a moved dish on the server; the shopping list on the
  device shows it after the next sync.
- On the web only, behind "⋯" in the bar: the printed menu, and the week itself for occasions, guests, meal prep,
  freezer, filling the week, budget and shopping for it. The week has no photos yet: a dish
  shows its first letter.

**Recipe photos as built (18c-4g).** The list and the recipe page show the same picture as the web: the
household's own photo that stands for the recipe, else the source's. Without one the row shows the
initial and the page the drawing (`RecipeHero`, now in `DAOlicious.UI`).

- The app API serves both kinds under the web's own paths behind its prefix (`RecipePhotoPaths`), with
  the device token. `AppStoredRecipe.Photo` names the own photo.
- A shared component keeps its plain `<img src>`. The web view asks for that address,
  `FrameWebView` answers it (`WebResourceRequested`) from `DevicePhotos`, which has the file or loads it.
- A picture is loaded when it is first shown and stays from then on. Loading all of them ahead
  would use a lot of mobile data for pictures nobody may look at (a source picture may have up to 10 MB).
- `DevicePhotos.Shown` withholds the path of a picture that is not here and cannot come, so a page
  shows the initial or the drawing instead of a broken picture. After the next contact with the server
  it is offered again.
- Pictures lie next to the household's file, with the same protection and no backup. They go with the
  recipe, with signing out and with another account's sign-in.
- Fetching a recipe again replaces its picture under the same name. So a picture older than 30 days is
  loaded again, and the old one stays while that fails.
- Not in the app yet: the photo viewer, the pictures of steps, and adding photos.

### Data on the device (18c-2b2)

Screens read and change the household only through `DeviceData`; `SendAsync` after a tap,
`SyncAsync` when the app opens or comes back. Rules later stages build on:

- **The server's answer plus what waits.** The file keeps the server's last answers as contract
  JSON, and reads put the waiting changes on top (`PendingChanges`, pure). A refused change
  therefore needs no undo: it stops waiting and disappears.
- **Order and repeats.** One queue per list, plan and diary, so a part the server fails on does not
  hold back the others. A change stays until the server answered; sent twice, it changes nothing.
  A batch ends where one request would not keep the order (`DeviceSync.Batch`).
- **Refused changes** (day full or past, recipe gone, not readable for the server) are kept in
  `Refused()` for a notice; the screens bring its text. Each screen clears and counts only its own
  part (`ClearRefused(lane)`, `IsWaiting(lane)`). When the server answers 400 for a whole request, the
  batch is halved until the one change it cannot read is alone. For that, every answer of a
  route names the contract version, also when the body could not be parsed.
- **Meals planned offline** have an id starting with `local-`; the outbox replaces it with the
  server's in later changes, also when a screen still shows the old one. A dish planned twice
  for a meal shows once; removing it takes back every waiting plan it stands for (`MealUndo`).
  When one of them was already sent, the removal waits for its answer: only that names the id
  the meal has now.
- **Recipes** come in one compressed answer with a version; without a change the answer is empty.
  An app update loads them again, because a flag detail the old app did not know is missing in
  what it stored.
- **Accounts.** Before a token's first request the file is checked against its account; another
  account's data and unsent changes are deleted. A run keeps the token it started with, also
  when a sign-in happens meanwhile, and sends only what waited before it started; later changes
  go with the next run.

`/stored-recipes` reads and hashes every recipe again after any household change (the stamp has to
move with it, because the household's substitute picks are part of the answer). Measured with the demo recipes on a cloud machine: 1.2 ms and 8.5 KB
(before compression) per recipe; the real DB on the server's shared CPU is not measured yet. So the
app asks for recipes at a start, a sign-in and a pull, but when it only comes back at most once an
hour (`DeviceSync.RecipesFresh`). A substitute picked on the web can therefore arrive up to an hour later.

**Household data in the app, as built (18c-4d).** `HouseholdSync` in `DAOlicious.App.Core` ties
`DeviceData` to the sign-in; pages derive from `HouseholdView` and never talk to the server.

- `HouseholdSync.Data` is null until the stored data belongs to the account that is signed in. So
  nobody sees another account's data, and a change cannot be written before the check that would
  delete it.
- `ChangeAsync` writes on the device, tells all pages and sends; nobody waits for the sending. The
  household is loaded at a sign-in, when the app or the connection comes back, and by pulling down.
  Pages hear of each part as soon as it is stored; the recipes come last.
- What keeps the data from being in step (`SyncTrouble`) is told apart, because only an update helps an
  app that is too old, while offline and a failing server pass. Without stored data a page shows
  `SyncGap`: the shape of what loads, or the reason with a retry.
- Signing out always sends what waits first. If the server does not take it, the page says so and a
  second tap signs out anyway; the warning ends when the data changes meanwhile. A token the server
  revoked ends the session and deletes the household, but while unsent changes wait it stays for the
  same account's next sign-in.
- The file lies in a folder of its own (`HouseholdFile`): file protection until the first unlock and
  no backup on Apple; Android encrypts app files itself and the manifest turns backups off.

**Shopping list as built (18c-4d).** `ShoppingTrip` (`DAOlicious.UI`) is the list in the app: add
with a department, tick off, done lines. `ShopItem` (one line) and `ShopDepartments` (headings) are
the same components the web page uses; products, prices and restock notes come in through slots.

- Departments stand in the default walking order. The app API names neither the household's markets
  nor their learnt order, so sections per market, the trip card and aisles stay on the web until it does.
- Changes the server refused are named above the list until the person closes the notice.
- `tests/DAOlicious.AppPages.Host` serves `ShoppingTrip` with sample data and the stylesheets of the
  app's `index.html`; `e2e/tests/app-pages.spec.ts` taps it. Later app pages add theirs there.
- "Put done items away", clearing the list, moving a line and sharing are not in the sync contract yet; the
  app shows no button for them.

**Diary as built (18c-4i).** `DiaryLog` (`DAOlicious.UI`) is the diary in the app. Its days come from
`DiaryTimeline`, its rows from `DiaryDaySection` and `DiaryItem`; the web page uses the same three and
adds hints, tests, phases, the month and the day marks' sheet around them.

- `/diary/meal` and `/diary/complaint` are sheet routes only the app has. Like the page they name the
  person in `?person=`; after logging they lead back to that person's diary, which closes them.
- Days and times are the phone's, on the web they are the household's. `DeviceData` turns a typed
  recipe title into the recipe and keeps a day to one answer about complaints, as the web does.
- The menu opens hints and tests (`ChromeWeb`: the web's page with the same address) and the report.
- Deleting takes two taps as on the web: "⋯" opens `MoreSheet` (shared), "Löschen" waits in it.
- The app shows no recipe photo (18c-4g) and no strip of days yet.
- Not in the sync contract, so only on the web: marking what else played a part (the app shows the
  marks), a meal as a test, the plate photo and the answers to "Tolerated it?". Energy of a
  meal shows once the server has it.

**Cooking mode as built (18c-4c).** `CookingContent` (`DAOlicious.UI`) is the whole cooking mode; the
web page fills its slots with what needs the household (pictures, how-tos, "How was it?", voice).

- The app loads the web's own scripts (`cooking.js`, `timer-hero.js`, `recipe-checks.js`). The page is
  rendered after they ran, so it calls `daoCook.start` once. They must not come after Blazor's script.
- `PageChrome.Focus` marks a page with one thing to do: no tab bar, screen stays on while the page
  shows, and on iOS 26 and later no "swipe back" across the content, which would take the swipe that turns a
  step. The swipe from the edge stays.
- `ChromePress` lets a bar's button press a button of the page: the clock for a timer set by hand.
- "Done" goes back to the recipe instead of opening it again (`AppShell.PushAsync`): a link to the page
  right below is a step back.
- Timers live in the web views' shared storage, so the recipe page shows a running one too. A web
  view that is hidden, shows no timers or was never touched (no sound without a touch) does not
  ring and leaves the ring to the next one; the system notification rings there (18c-4e).
- Checked in the iPhone simulator (run 50964529103): screen on and off again, stack after "Done",
  timer on both pages. The drawn ingredient icons do not show there (an SVG sprite through `<use>`
  from `app://`); open, for 18c-4b.

**Timer alarms as built (18c-4e).** The page keeps the timers (`js/cooking.js`, shared storage) and says so on
every change (`dao-timers-changed`); `wwwroot/timer-alarms.js` hands the whole list to `Timers/TimerAlarms`.
What to set and what to take back is decided by `CookAlarms` in `DAOlicious.UI`, tested without a device.

- One ring per timer: when a timer ends, the page asks the device which timers the system rings for and beeps
  only for the others (no permission, sound switched off, or an Android that may ring late). It asks each time,
  because every page has a web view of its own and does not know the timers started in another one. A page nobody has touched yet cannot make a sound,
  the notification can. On the recipe page and in cooking mode iOS plays only the sound, without a banner.
- The sound ends when the timer is dismissed, in the app or on the notification.
- Cancelling a timer or adding a minute also takes back its notification, before and after it rang.
- The question for permission comes with the first timer. After a "no" the page still rings while it is on screen.
- A tap opens the step that started the timer, also when the app has to start first or cooking mode is
  already open on another step (`AppRoutes.NamesAPlace`, `daoDevice.jump`).
- The sound is the page's chime of three rising notes, again after 5 and 10 seconds (`scripts/timer-sound.py`). On Android it
  plays at the volume of the alarm clock. On an iPhone the silent switch and Focus mute a notification; from
  iOS 26.1 the system's alarm rings instead, see "Lock screen timers as built".
- Android needs exact alarms (`USE_EXACT_ALARM`, below Android 13 `SCHEDULE_EXACT_ALARM`), which Google Play only
  allows for alarm, timer and calendar functions: declare the cooking timer at the store release (18g).
  Android forgets alarms when the phone restarts; a timer running then only shows in the app.
- Checked in the iPhone simulator (run 50979468228): the page hands its timers over, the sound file is in the
  app, and while the system has not answered the page keeps ringing itself. **Not seen yet: the notification itself.**
  The notification centre of the CI simulator did not answer within the 30 s run, and nobody taps
  "Allow" there. Ring, tap and "Allow" need a look on a real phone, iPhone and Android, with 18g at the latest;
  on Android also whether the banner covers the large finished timer (iOS shows none there).

**Product scanner as built (18d).** The barcode button on the shopping list opens the sheet
`/shopping/scan`; the camera comes first, the number field stays below it.

- **Fit.** One answer for both: `ProductVerdict` (`DAOlicious.UI`) is what the web's
  `ProductScanAnswer` and the app's `ProductScan` show. The rating is ADR 0032's, unchanged:
  the server stores a product with flags, and `ProductEvaluation` (`DAOlicious.Runtime`) rates it on
  the device for "Today for", like a recipe.
- **Lookup.** `POST /api/app/v1/products/{barcode}` answers a known product, or starts the same import
  job as the web and names it; `ProductLookup` (`DAOlicious.App.Core`) asks again until the job is
  done, for 45 s at most. Only the number leaves the phone, never a picture.
- **Camera.** iPhone and iPad: AVFoundation in a view of our own with light, close button and hint.
  Android: Google's code scanner, which needs no camera permission and brings its own screen. Mac: no
  camera, only the number field. A refused camera leaves the
  number field and names the settings; one that only failed to start can be tried again.
- **After the answer:** tick off the matching line, or put the product on the list. Both go through
  `HouseholdSync` and work offline; the lookup needs a connection and says so.
- **Only on the web so far:** label photo for a product without a German list, "keep as our product"
  and "put away at home", because the app API has no routes for them.
- **Not yet seen on a real device:** the camera itself, the light and the permission dialog. The
  simulator has no camera, so CI only compiles them.

**Watch app as built (18f).** `native/apple/Watch` is a SwiftUI app (watchOS 10 and later) that shows the
recipe the phone is cooking: one step per page like on the phone, its times as buttons, its ingredients with
what to use instead, and the running timers with "+1 min" and cancel.

- **Fit.** No concept of its own: it is the cooking mode's second screen. The steps, substitutes and amounts are
  read off the phone's page (`wwwroot/watch-link.js`), so the watch cannot show an original where the phone
  shows a substitute, and what the page learns next (our version, scaled amounts) is on the watch without a change.
- **One state, one way.** On every change, and only once a page has reported, the phone sends everything (`WatchState` in `DAOlicious.UI`), with the
  words and the accent colour; the newest wins. The watch keeps nothing and rates nothing. Both sides read the
  same sample (`Preview Content/cooking.json`, `WatchStateTests`), so a renamed field fails a test on Linux.
- **Taps go to the page.** The page owns the timers; a tap on the watch is a command that the page carries out like
  its own button (`daoWatch.run`). The watch feels a tick, or a failure when no page could do it.
- **Phone away.** All steps are on the watch, so turning pages goes on; starting a timer needs the phone, and the
  watch says so.
- **Ring.** The watch taps the wrist when a timer ends while its app is open. Otherwise the phone's notification
  (18c-4e) comes to the watch by itself when the phone is locked. No second notification of our own: it would ring twice.
- A recipe left open on the phone disappears from the watch after 12 hours, or as soon as cooking mode is closed.
- **Build.** The target `BuildWatchApp` in `DAOlicious.App.csproj` runs `xcodebuild` and puts the app into the iPhone
  app's `Watch` folder before that is signed. The simulator build is signed ad hoc; a build for a real watch
  needs its own profile (18g).
- **Not seen yet:** phone and watch talking to each other. CI has no paired simulators, so that part is only compiled;
  the script's side is tested in the browser (`e2e/tests/app-watch-link.spec.ts`). It needs a look on a real pair at 18g.
  Then also check that a tap that felt like a failure, while the phone's page slept, is not carried out later.
  And turn pages on both sides at once, and with the phone out of reach: both have to end on the same step.
  Not seen in a picture either: a step's remark, and the timer list's line about the iPhone being away.

**CI workflow** `.github/workflows/app.yml` (protected path for the automation) builds the
Android APK on Linux, the iOS simulator and Mac Catalyst apps on the `xcode-27` runner, runs the
app test projects (`tests/DAOlicious.App*.Tests`), opens the main pages in an iPhone simulator
and an Android emulator (smoke run with pictures, below) and keeps unsigned builds as artifacts for 7 days.
It runs only when the app, `DAOlicious.UI` or (on `master`) the web CSS change, weekly, or by hand
(`workflow_dispatch`, also on a draft branch); in a PR the macOS job runs only for the app's own code
(`App`, `App.Core`). It skips drafts, and ends with a notice while `src/DAOlicious.App` does not
exist. It reads the .NET version from `Directory.Build.props` and uses the newest
Xcode on the runner unless `XCODE_VERSION` pins one. The app project lists its platform target frameworks
so that `-f <tfm>-android` restores on Linux without the Apple workloads.

**Pictures of the app (18c-3g).** `scripts/app-screens.sh` starts the installed app on each page of
its list, takes a picture in light and dark and fails when the app is gone. A page that gets real
content in the app adds one line there. The pictures are the artifacts `app-ios-screens` and
`app-android-screens` of an `app.yml` run; `scripts/app-screens.sh fetch <run id>` gets smaller
copies out of the job log, for sessions that cannot download artifacts. They cost a few minutes on
top of a build that runs anyway and are not a required check.

**Architecture tests** (`LayerRulesTests`): `Runtime` references only `Domain` and stays free
of storage, HTTP and ASP.NET; `UI` references only `Domain` and `Runtime`, without storage,
hosting or HTTP (added with 18c-3a). `App.Core` may use SQLite for its cache but no ASP.NET and no server project (self-test in its test project).

**Tests.** 18c-1: the whole suite stays green (pure move). 18c-2a: a snapshot test pins
the JSON shape of every `/api/app/v1` request and answer (names, types, nullability, enum
names, nested records) through the move; 18c-2b: unit tests for client (fake handler), cache, outbox replay
(same change twice, offline then online, rejected plan changes) and the device-equals-server
fixture over the demo recipes. 18c-3 to 18c-5: app unit tests plus simulator smoke runs in
the workflow.

**Risks.** The move in 18c-1 conflicts with parallel PRs that edit the moved files: git
follows the renames, and the namespaces stay, so callers need no change; merge `master`
right before handing over. MAUI workload
downloads may be blocked in cloud containers; then 18c-3 to 18c-5 rely on `app.yml`.

**Out of scope of 18c.** Scanner (18d), widgets and Health (18e), Watch (18f), store release (18g),
pantry and the remaining tabs (later stages of their own wishes).

**Wish: a copied recipe is offered by itself** (the maintainer, 2026-12-25). On the web an iPhone
never lets a page look at the clipboard without a tap, so there it stays "Einfügen" on `/scan`.
The app can: `UIPasteboard` says without notifying the person whether a link or text is there
(`detectPatterns`, `hasURLs`, `hasStrings`), and `changeCount` whether it is a new one. When the app
opens and a new link is there, the start screen shows one card "Kopiertes Rezept hinzufügen"; a tap
reads it (`UIPasteControl`, no system question) and leads to the preview. iOS does not say which link
it is before the tap, so the card cannot name the recipe yet. No card when nothing is there, and
none again for one that was put away. Android: `ClipDescription` for the type; reading shows a system toast.
Not verified on a device.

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
  app identifier; the Apple Team ID is only known after the maintainer's account decision (18g), so
  18b serves the Android file first and the Apple one when the ID exists.

## Acceptance criteria

- ADR 0037 states the framework, the native-vs-web-view line, the on-device rating, data
  and offline, sign-in, the native extensions, CI and the release path, with alternatives.
- ADR 0004 and ADR 0018 point to ADR 0037; `docs/architecture.md` and the feature map no
  longer say "Blazor Hybrid only on concrete need".
- No code, no workflow, no account, no cost.

## Out of scope

Any code, the API (18b), the CI workflow (protected path, the maintainer adds it in 18c), store
accounts (the maintainer, 18g), icons and store texts.
