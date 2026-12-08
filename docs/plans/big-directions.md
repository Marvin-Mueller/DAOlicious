# Plan: direction-setting features

Status: planned · Date: 2026-12-08 · Origin: Marvin approved five rounds of ideas ("Alle bitte", "Auch alle bitte", "Ja bitte" three times)

The backlog rows are wishes 13a–47b in [`docs/automation/ideas.md`](../automation/ideas.md).
This file holds what the rows share: why each feature matters, how it fits the
architecture (ADR 0001: ingest expensive and offline, runtime cheap and read-only), the
limits every stage keeps, and the order. Each stage still writes its own
`docs/plans/auto-…` plan before building.

## Rules for all of them

- **Fit, not bolt-on** (principles item 3). Every feature starts with a design and
  architecture stage (the `a` row): ADR, place in the information architecture and
  navigation, phone mockups light and dark with the `ui-design` skill. No code before it
  is merged. When a later stage no longer fits, update plan and ADR first.
- **Runtime stays read-only.** Network lookups (Open Food Facts), vision calls (menu photos)
  and LLM rewrites are ingest jobs in the Python strand, started by a person like the
  photo import (ADR 0011), with a reviewed draft where errors could go unseen. The runtime
  only compares stored flags with the profile (`VerdictRule`).
- **No medical promise.** Green still means "tolerable according to the list". Nothing
  here diagnoses, and nothing changes a person's settings without the person deciding
  (rejected.md, 2026-12-07 rows).
- **Same rating everywhere.** Products, menu dishes and rewritten recipes are rated by the
  same knowledge base and `VerdictRule` as recipes, with the same "why" (`FlaggedIngredient`).
  No second rating path.
- **Parallel first.** All `a` stages are docs only and independent, so they can run at
  the same time (boost until 2026-12-10). Code stages wait for their `a` stage.

## 13 Product scanner in the shop

Scan a barcode, see per person whether the product fits. Makes the detection useful beyond
recipes and is the feature the market trip (ADR 0024) is missing.

- **Source:** Open Food Facts (ODbL, share-alike on the database, attribution required; a
  custom User-Agent naming the app is required, read limits apply; see
  [API docs](https://openfoodfacts.github.io/openfoodfacts-server/api/)). Ingredient text,
  allergens and "may contain" tags come from there. No shop scraping (rejected.md
  2026-12-07 stays).
- **Architecture:** a product is a small "recipe" with one line per ingredient of its
  ingredient list. An unknown barcode starts an ingest job (fetch, parse the ingredient
  text, flag with the knowledge base, store in a `products` table with `flags_json` and
  `flags_version`), exactly like a link import. Known barcodes are answered from the DB.
  The roles axis does not apply (every ingredient of a product is load-bearing: you cannot
  take it out), so a product is Green or Red, Yellow only when "small amounts are fine"
  (wish 7b) and the label order puts the ingredient late. The ADR decides how the label
  order maps to the amount class.
- **Scanning:** Safari still has no `BarcodeDetector`
  ([caniuse](https://caniuse.com/mdn-api_barcodedetector)); the PWA uses a WebAssembly
  reader (ZXing-based, MIT/Apache) as fallback and the native detector where present. The
  native app (18) scans with the OS camera later.
- **Where it lives:** in the trip and the shopping list ("Scan"), and as an app-icon
  shortcut; not a new tab. A scanned product can be ticked off a list line and remembered
  as "my product" (wish 11c shares that store).
- **Limits:** product data is crowd-sourced and can be stale. The answer always shows the
  data date, "check the label", and "unknown" when the ingredient list is missing; never
  Green on missing data.
- **Design (13a):** [ADR 0032](../adr/0032-products-as-one-line-per-ingredient-recipes.md) and
  [plan](auto-2026-12-08-scanner-design.md).

## 14 Eating out

Photograph a menu; the app estimates each dish per person and prints an allergy card with
questions for the staff in the local language.

- **Allergy card first** (14b): needs no AI. Per person (or "Today for"), the card lists
  what must be avoided and the questions to ask ("Is there cream in the sauce?", "Is the
  fish fresh or thawed?"). Sentences are fixed, reviewed templates per language in a data
  file (not UI locale keys, ADR 0008 covers the UI only), filled from the profile at
  runtime. Languages start with the travel ones (de, en, es, fr, it, pt), each translation
  reviewed once; no machine translation at runtime. Show full screen, shareable as image.
- **Menu photo** (14c): ingest job with one vision call (like photo import, off without
  `ANTHROPIC_API_KEY`): dish names, described ingredients and the menu's language into a
  draft the person checks. Each dish is rated from its *likely* ingredients and is never
  better than "ask": the app marks dishes as "probably fine, ask about X" or "probably
  not", never Green. Typical hidden ingredients per dish type (stock, cream, aged cheese,
  wine in sauces) come from a small curated table in the knowledge base.
- **Where it lives:** one entry "Eating out" in the main navigation's overflow or the
  plan tab, decided in 14a; the card also from a person's settings.
- **Limits:** kitchens vary; the text says the estimate is a starting point for the
  conversation, not a promise.
- **Designed** (14a): [ADR 0033](../adr/0033-eating-out.md), [plan](auto-2026-12-08-eating-out-design.md):
  page `/auswaerts` under the Recipes tab, UI word „Küchenkarte“.

## 15 Rewrite whole recipes

Instead of a substitute per line, a full compatible version with adjusted amounts, steps and
cooking times.

- **Deterministic first** (15b): substitutes already carry a ratio; amounts follow, and the
  steps text gets the substitute name where the original is named (string match on the
  ingredient line's name, safe cases only). Runs at runtime as plain text replacement over
  stored data, no LLM.
- **LLM rewrite at ingest** (15c): for a party's trait set, one call rewrites steps and
  cooking times where a substitute cooks differently (oat cream does not reduce like
  cream; lactose-free cheese melts differently). Stored as a variant of the recipe
  (`recipe_variants`, keyed by recipe and trait set), rated again by the same pipeline,
  shown only after the household reviews it once. Never at runtime.
- **Where it lives:** on the recipe page as a switch "Original · Adapted for …", which the
  cooking mode, print, share and shopping list follow. No second recipe in the list.
- **Limits:** the original stays one tap away; the variant names every change it made.

## 16 Learn personal thresholds

From the diary and "Tolerated it?", the app notices what a person tolerates in small
amounts, without a diagnosis.

- **Counting, not inference** (rejected.md: no diagnosis, no LLM over the diary). The rule:
  when a person marked meals with a flagged ingredient (or trait) of amount class `small`
  as tolerated at least N times and never as not tolerated within the same window, the
  person sees a suggestion: "You tolerated small amounts of parmesan 5 times. Count small
  amounts as fine?" Nothing changes until the person says yes; undo anytime.
- **Builds on** wish 7b (`trait-dose`: amount class per flag and the "small amounts are
  fine" switch) and the existing learning from "not tolerated" (#79) and own tolerance
  (#70). It widens the switch from traits to single ingredients.
- **Where it lives:** the suggestion appears in the diary's hints (ADR 0025), the setting
  in the person's tolerance section. No new place.
- **Limits:** text says "your notes suggest", with the doctor note from the diary.

## 17 Several households and sharing

Family and friends get their own households and share vetted recipes. The step towards a
public app.

- **ADR first** (17a): household as the tenant boundary. ADR 0027 already planned
  `households/<id>/` with the same file names; the recipe DB stays shared (recipes are
  global, verdicts are per person), everything personal stays in the household folder.
  Accounts (ADR 0015) belong to exactly one household; invitations by link plus passkey.
  Isolation is tested: no request reads another household's folder (architecture test).
  The architecture review's open household-store risk is closed here.
- **Sharing vetted recipes** (17e): a household sends a recipe with its own notes, photos
  and "tolerated" marks to another household by account, not by a public link
  (`share-recipe-link` stays rejected: no unauthenticated page, no republishing). The
  receiver gets a copy in their household.
- **Public readiness** (17f): disclaimer mandatory, privacy text for third parties,
  sign-up limits and abuse handling, data deletion per household, cost check on the one
  Fly machine (cost brake stays; more machines only with Marvin).
- **Limits:** no social feed, no public profiles.

## 18 Native app

Widgets, barcode camera, Apple Health directly and an Apple Watch for the cooking mode, on
all Apple platforms and Android (Marvin, 2026-12-08: one shared codebase, really native,
nothing like Electron that would make it slow).

- ADR 0018's criteria are met by now: scanner (13), widgets, Apple Health (wish 12h),
  timers on the lock screen.
- **Platforms:** iPhone, iPad, Mac, Apple Watch (cooking mode) and Android phones and
  tablets, as one product. Wear OS only if the Watch companion proves itself.
- **Direction for the ADR (18a): .NET MAUI** (current major, CoreCLR from .NET 11) as the
  one codebase for iOS, iPadOS, Android and macOS (Mac Catalyst). It compiles to native apps
  with native controls, and it reuses the C# domain (`VerdictRule`, traits, portions), so
  the app can rate stored data on the device, offline, with the same result as the server.
  No Electron and no bundled browser. Blazor Hybrid (Razor components in the system web view)
  only where reusing a rarely used web page saves real work; the main screens (recipe list,
  recipe page, shopping trip, cooking mode, scanner) are native. The ADR draws that line.
- **What MAUI cannot do, kept small and native:** the Watch app (no watchOS in MAUI: a small
  SwiftUI companion for cooking steps and timers), iOS widgets and Live Activities (WidgetKit
  extensions in Swift), Android widgets (Glance or plain Android views). These are thin views
  over data the main app hands them. This narrows the rejected "separate Swift/Kotlin apps"
  line (removed from rejected.md, Marvin reopened native apps on 2026-12-08): no second app,
  only extensions the platforms require.
- **Alternatives the ADR weighs:** Capacitor (fastest, but the web app in a web view, not
  native), Flutter (own rendering engine, Dart, no reuse of the C# domain), Kotlin or Compose
  Multiplatform (Kotlin, no reuse), React Native (JavaScript), Avalonia (no native controls).
- **Build without costs first:** the repo is public, so GitHub's macOS runners are free.
  CI builds and tests the iOS app in the simulator, the Android app in the emulator, and the
  Mac app; Android APKs install directly without a Play account. The Apple developer account
  (99 USD per year) is needed only when the app should run on Marvin's iPhone through
  TestFlight (18g), Google Play (25 USD once) only for the store. **Marvin decides** both
  when that stage comes; everything before it runs without.
- **Prerequisites** (ADR 0004): an authenticated API for the app's data (18b); passkeys work
  natively (AuthenticationServices on Apple, Credential Manager on Android) against the same
  WebAuthn server (ADR 0015).
- **Release path:** the web app keeps deploying to Fly on every merge; app builds are CI
  artifacts until the store stage, then a tagged release path next to Fly.

## 19 Seasonal and regional

Prefer what is in season where the household lives; highlight fresh, low-histamine choices.

- **Data:** a seasonal calendar per ingredient and region (Switzerland first, Germany
  next) from published public calendars, as knowledge base data with sources. Pure lookup
  by month at runtime (the month is input, so the result stays deterministic).
- **Where it lives:** a quiet "in season" mark on ingredient lines and recipe cards, a sort
  and filter option in the list, and "Fill the week" preferring seasonal recipes. Seasonal
  never outranks the traffic light.
- **Histamine angle:** fresh, in-season produce bought and cooked soon is the low-histamine
  case; the hint names that only where the knowledge base agrees (no new claim).
- **Decided (19a, [ADR 0039](../adr/0039-seasonal-calendar-as-stored-month-masks.md)):**
  month masks stored at ingest, "in season" from the defining lines, Switzerland only until
  a second region, a filter instead of a sort, no histamine wording on the mark.

## 20 Pantry

The app knows what is at home, suggests recipes from it and warns about opened items that
have been open too long.

- **One store, not three:** the pantry extends the shopping list's model (ADR 0027 household
  folder): ticking off a trip line or scanning a product (13) moves it into the pantry; cooking
  a recipe (cooking mode "done") takes amounts out. No separate inventory app.
- **Recipes from what is there:** a list filter "Cook with what I have" ranks recipes by
  how many lines the pantry covers, per party, plain matching on stored ingredient names.
- **Opened too long:** an item can be marked "opened" (date); a per-food storage rule in
  the knowledge base (histamine rises in opened fish cans, cheese, sauces; source-backed
  days) gives a quiet hint, never a verdict change. Same rule data as meal prep (24).
- **Where it lives:** inside the Shopping tab ("At home" next to the list), not a new tab;
  decided in 20a with the whole shopping flow.

## 21 Cooking for guests

Guests enter their intolerances through an invite link; the app plans a menu that suits
everyone.

- **Guest without account:** an invite link (signed, expires, one dinner) opens a short
  form for the guest's intolerances and dislikes; the answers become a guest person in the
  household for that date ("Today for" guests already exist, ADR 0006), deleted after the
  dinner unless the host keeps them. No account, no public recipe page (rejected
  `share-recipe-link` stays: the form shows no recipe text).
- **Menu for everyone:** starter, main, dessert suggested from recipes Green or Yellow for
  the whole party (strictest verdict, as today), onto the week plan and shopping list.
- **Relation to 17:** guests are not households; a guest who later wants an account gets
  one through 17c.
- **Privacy:** the guest's health data stays in the host household's folder, the form says
  so and who sees it; deleted with the event.
- **Decided (21a, [ADR 0047](../adr/0047-guest-invites-write-a-dated-guest-person.md)):**
  the invitation belongs to a week-plan meal, each answer is a dated guest person in
  `profiles.json` that joins that meal's party, consent on the form, deleted the day after
  unless the guest asks to be kept; [plan](auto-2026-12-08-guests-design.md).

## 22 Voice in the cooking mode

Hands-free "next", "back", "repeat", "start timer" while cooking.

- **On the device only:** the browser's speech recognition where it runs on the device;
  no audio leaves the device, no server call, no LLM. Where the browser only offers cloud
  recognition, the feature says so and stays off by default. Read-aloud of steps with the
  browser's speech synthesis.
- **Small fixed command set** per UI language (de, en, es and the Swiss variants map to
  de), so recognition is reliable; everything else is ignored.
- **Where it lives:** one switch in the cooking mode's toolbar; wake lock already keeps the
  screen on (ADR 0021).
- **Decided (22a, [ADR 0043](../adr/0043-voice-in-the-cooking-mode-on-device-only.md)):**
  on-device recognition only (`processLocally`, no cloud fallback, so no iPhone commands
  until WebKit or the native app offers it), fixed phrases as locale keys, read-aloud with
  local voices only, off by default per device.

## 23 Knowledge

Short, vetted explanations with sources, reachable from every verdict.

- **Content:** short articles per topic (why aged cheese, why leftovers, what DAO is, what
  "small amounts" means, FODMAP groups), written from the sources already in
  `docs/knowledge-base/sources.md`, each with sources and a date, reviewed in the PR like
  knowledge base data. No medical advice beyond the sources; the disclaimer applies.
- **Reachable from the "why":** a `FlaggedIngredient` reason links to the article of its
  trait or rule; the help section lists all of them. Articles are content files in the
  web project, translated like the news files.
- **Not a blog:** no feed, no new tab; reached from the verdict and the help.
- **Decided (23a, [ADR 0041](../adr/0041-knowledge-articles-as-content-files.md)):**
  one content file per article with de, en and es, linked from the "why" through the flag
  axes (no lookup at runtime), a "Mehr dazu" line in the verdict panel, an article page
  `/wissen/{id}` and a "Gut zu wissen" list in the help; first six articles in 23b.

## 24 Meal prep

Cook once, freeze in portions, with histamine storage rules.

- **Builds on** the leftovers hint (#153) and the closed `leftovers-cook-once` attempt
  (#180): this feature absorbs `leftovers-cook-once` and widens it from "two days in a
  row" to batch cooking for several days.
- **Plan:** choose a recipe and a portion count; the week plan gets "from the freezer"
  entries, the shopping list counts the amounts once.
- **Storage rules:** freeze right after cooling, thaw in the fridge, eat within a day after
  thawing, for histamine-sensitive parties stricter times; per-food rule data shared with
  the pantry (20), with sources.
- **Freezer:** frozen portions are pantry items (20) with a frozen date, so "what is in the
  freezer" is one view.

## 25 Travel mode

Allergy cards, typical dishes and shop tips for the destination, available offline.

- **Extends eating out (14):** the allergy card's languages and templates are reused; travel
  adds a destination: typical dishes of that cuisine with their usual hidden ingredients
  (the curated table from 14c, grown per cuisine), and shelf words to look for in shops
  ("senza lattosio", "sans lactose").
- **Offline:** the chosen destination's pack (cards, dish table, shop words) is cached by
  the service worker (ADR 0017) before the trip.
- **Data:** curated, reviewed data files with sources, no machine translation at runtime.
- **Designed** (25a): [ADR 0046](../adr/0046-travel-packs-from-the-card-language.md),
  [plan](auto-2026-12-08-travel-design.md): no destination picker, the card language is the
  destination; label words under the card, typical dishes in the Speisekarte segment.

## 26 Kids profiles

Child-appropriate portions, milder spices and recipes kids can help with.

- **A person with an age group,** not a new kind of profile: portion factor by age group
  from a published reference (the portions feature, PR 33, already scales per party),
  optional "mild" preference that marks hot spices like a taste (tastes, #18), and a
  "kids can help" tag on steps that are safe (stirring, washing, no knives or heat), set at
  ingest.
- **No health claims about children;** intolerance settings work the same as for adults.
- **Decided (26a, [ADR 0045](../adr/0045-kids-as-people-with-an-age-group.md)):**
  age group from the D-A-CH bands on the person, portion factor from the energy guide values
  as knowledge base data, head count becomes portions, "mild" as a taste with `hot` tagged at
  ingest, "kids can help" step tags by strict keyword rules, no LLM.

## 27 Budget planning

Plan the week against what the household actually pays.

- **Uses the paid prices** (#139, #159, wishes 11a–11c): an estimated cost per recipe and
  serving from the last paid prices, "unknown" where none is known, never guessed.
- **Where it lives:** an optional weekly budget in the week plan; "Fill the week" can
  prefer cheaper recipes; the trip total already exists. Pure arithmetic over stored data.
- **Decided (27a, [ADR 0044](../adr/0044-budget-from-paid-prices.md)):** shopping cost
  from last paid prices per item (whole packs, basics stamped at ingest and left out,
  unknown never guessed, nothing shown below half coverage), weekly budget in
  `plan-settings.json` set on `/woche`, "Fill the week" cheaper only within a rank; cost
  per serving waits for pack sizes (27c).

## 28 Recipe from leftovers

"I still have X, Y, Z": find a recipe, or build one.

- **Find first** (28b): a search with the given ingredients (or the pantry's "opened"
  items, 20) ranks stored recipes by coverage for the party. Plain matching, runtime.
- **Build** (28c): when nothing fits, an ingest job asks the LLM for a recipe from those
  ingredients and the party's restrictions; the result is a draft of an own recipe (ADR
  0011 draft), rated by the normal pipeline, marked "generated", saved only after review.
- **Decided (28a, [ADR 0048](../adr/0048-leftovers-as-a-list-filter-and-a-reviewed-draft.md)):**
  "Ich habe noch" is a chip filter in the recipe list's filter sheet ranking by coverage of
  the stored canonical names (the pantry's 20d fills the same words), and building is a
  `GenerateDraft` import job whose draft the household reviews;
  [plan](auto-2026-12-08-leftover-recipes-design.md).

## 29 Sharing with a doctor or dietitian

Read-only access to a person's diary report, with explicit consent.

- **Builds on** `DiaryAccess` (ADR 0025: the diary is personal) and the doctor report.
- **Consent and control:** the person (only they, not the household admin) creates an
  access for one recipient: period, what is included, expiry (default 30 days), revocable
  at any time, every view logged and visible to the person.
- **Access:** a signed, expiring link to a read-only report page, `noindex`, no recipe
  texts, no other household data. Alternatively the existing PDF; the ADR weighs whether a
  link is worth the extra unauthenticated page (the reason `share-recipe-link` was
  rejected); if not, the feature is the PDF plus consent log and goes to rejected.md.
- **Design (29a):** [ADR 0051](../adr/0051-doctor-report-stays-a-document.md) and
  [plan](auto-2026-12-08-care-share-design.md): no link (rejected.md, 2026-12-08); the
  report stays a document the person hands over, and 29b lets the person choose its parts
  (notes off by default) with a line on the document that says what it contains. No
  sharing log: the app cannot see what happens to a PDF.

## 30 Reminders without spam

Only reminders that save food or health: "freeze the fish today", "the opened sauce is due".

- **Opt-in per person and kind,** at most one bundled reminder per day, quiet hours. The
  minimal-notifications principle wins over completeness.
- **Channel:** web push for the installed PWA (iOS 16.4+ supports it for home-screen apps);
  later native (18). Sending needs a VAPID key pair stored as a Fly secret: **ask Marvin**
  before creating it (project rule on secrets).
- **Sources of reminders:** perishable lines with a cooking day (#154, #182), pantry
  "opened" (20), freezer dates (24). A scheduled job in the app decides from stored data;
  no LLM.
- **Decided (30a, [ADR 0049](../adr/0049-reminders-one-daily-digest.md)):** one digest per
  device and day with the today card's own lines (`ReminderDigest`), kinds opt-in and only
  once their data exists (fresh, thaw, opened, freezer), one hour per device (default 17:00),
  a scheduled workflow in the public repo wakes the suspended machine (no always-on or second
  machine), own small web push sender on the BCL, a row "Erinnerungen" in Settings plus a
  quiet bell link on the today card. 30b needs Marvin for the VAPID keys, the wake token and
  the workflow file.

## 31 Vote on tonight's dish

Everyone in the party picks from two or three suitable suggestions.

- Suggestions are Green or Yellow for the whole party; each person of the household votes
  on their own phone (accounts, ADR 0015), the winner goes into the week plan. Guests
  (21) can vote through their invite link. No new tab: from the recipe list's "Today for".
- **Decided (31a, [ADR 0050](../adr/0050-votes-on-tonights-dish.md)):** the vote is a
  state of the "Today" card under "Today for" (offer, ballot, result), three candidates
  from `WeekFill`'s rules (Green first, Yellow fills up, never Red), ballots per person with
  the diary's access rule, ended by the last ballot or "Jetzt entscheiden" (no timer), the
  winner becomes a normal plan entry; own `dish-votes.json`, no push; guest ballots are
  stage 31c after 21b.

## 32 Monthly review

What was cooked, what was tolerated, which recipes became favourites. Counting only.

- Plain counts over the week plan, cooking mode "done", "Tolerated it?" and favourites
  for one month, per person; no scores, no inference, no diagnosis (rejected.md). Lives
  in the diary (its own tab from 12a) as a month card; shareable as an image.
- **Decided (32a, [ADR 0052](../adr/0052-monthly-review-counts-stored-data.md)):** a pure
  `MonthReview` counts per person and month from the week plan, the diary and "Tolerated
  it?" (new favourites through an optional `FavoriteSince` date); a card on `/tagebuch`,
  by itself in a month's first week, otherwise through "Monatsrückblick"; the shared image
  never carries complaints or "not tolerated". No new store.

## 33 Occasions and holiday menus

A menu for an occasion (Christmas, birthday, Easter) with a prep timeline.

- A menu is a small set of week-plan entries (starter, main, dessert) for one date and
  party, suggested like the guest menu (21c). The timeline is computed from stored step
  times (own recipe times #116, cooking mode timers): what can be prepared a day ahead
  (histamine rules from 24 decide what must not), what starts when, backwards from the
  serving time. Pure arithmetic over stored data.
- **Decided (33a, [ADR 0053](../adr/0053-occasion-menus-with-a-backward-timeline.md)):** an
  occasion is the meal slot of ADR 0047 with a name and serving time (`plan-occasions.json`,
  optional `Course` on plan entries, up to a year ahead), created in a day's add sheet on
  `/woche`; a pure `PrepTimeline` counts back from stored times and the recipe's own waits,
  shows "Zeit fehlt" instead of guessing, and moves things ahead only under ADR 0042's
  storage rules for the party.

## 34 Technique how-tos in the cooking mode

When a step needs a technique (fold in, emulsify, blind-bake), a short how-to opens right
there.

- Techniques are tagged on steps at ingest (keyword list first, LLM only for borderline
  cases, like the structural role); the how-to texts are content files like the knowledge
  articles (23), with the same review and sources rules. No video hosting.
- **Decided (34a, [ADR 0054](../adr/0054-technique-how-tos-as-tagged-steps.md)):** a pure
  ingest tagger (`techniques.py`, curated German vocabulary, keywords only for now) stores
  `techniques_json` (step, offset, id) on recipes and variants, translations reuse the step
  index; how-tos are knowledge articles of kind `technique`, opened as a sheet from a
  "So geht's" row on the step's screen, listed in help as "Küchentechniken".

## 35 Rating per person

Stars, "cook again?", a taste axis separate from tolerance.

- Belongs to the person like tastes (ADR 0006, "Tastes" section): taste never changes the
  traffic light. Stored per person and recipe in the household folder (recipe extras),
  shown next to "Tolerated it?" after cooking, not a second prompt.
- Feeds "Surprise me" (37), the monthly review (32) and the sort order "liked by everyone".
- **Decided (35a, [ADR 0055](../adr/0055-rating-per-person.md)):** one to five stars per
  person (words under them carry "cook again"), `RecipeExtras.Ratings` next to but separate
  from `Tried`, asked in the same row ("Wie war's?"), read by the list sort "Meiste Sterne",
  37, 32 and 31; never the traffic light, never "Bewertung" in German.

## 36 Substitutes: look up and learn

"What instead of parmesan?" and the household's own experience with substitutes.

- **Mostly built:** "Check an ingredient" (#53) already answers "can I eat X, which
  substitute helps" from the recipe search. The gap is depth: ratio, where a substitute
  works and where not ("not for baking"), and the product hint (#98), in one sheet from
  the check and from every substitute on a recipe page. No new page (#53 decided that).
- **Household learning:** after cooking with a substitute, the "Tolerated it?" step also
  asks "Did the substitute work?" (one tap, optional). Liked substitutes are offered first
  for that household; a substitute that did not work moves down. Counting only, per
  household, never changes the knowledge base.
- **Decided (36a, [ADR 0056](../adr/0056-substitute-sheet-and-household-learning.md)):** one
  substitute sheet from the substitute's name in the "why" rows and "Check an ingredient",
  showing only what the stored flag carries (amount, where it works, taste, what it brings
  for the party, product hint, note, other substitutes); "Hat der Ersatz geklappt?" once per
  household in "Wie war's?", stored as a household memory, and it only reorders the
  substitutes that work for everyone: the verdict never changes, nothing is hidden.

## 37 Surprise me

A week plan from favourites everyone likes and tolerates.

- A mode of "Fill the week" (#48, #107): picks from recipes rated well by every person of
  the party (35) and Green (Yellow only if the party allows substitutes), still with the
  stable order per week (determinism). Variety rules from #107 apply.
- **Decided (37a, [ADR 0057](../adr/0057-surprise-me-fills-the-week-from-dishes-everyone-liked.md)):**
  a quiet "Überrasch mich" button in the "Woche füllen" form, shown only when something
  fits; pool = every person of the party gave 4 or 5 stars, nobody's latest "Vertragen?" is
  no, Green before Yellow, never Red, the heart is no criterion; all "Woche füllen" rules
  (category, recent, variety, season, budget) apply on top; a stable order per week with its
  own seed; fewer such dishes than evenings leaves the rest open with a notice.

## 38 Plate photo into the diary

Photograph the finished plate; the app recognises the recipe and logs it.

- Usually the dish was planned or cooked today: the diary suggests that first without any
  photo. The photo path is an ingest job (one vision call, off without `ANTHROPIC_API_KEY`)
  that only matches against the household's own recipes and returns candidates; the person
  picks one. No guess at ingredients of unknown dishes, no nutrition estimate from a photo.
  The photo is deleted after matching.
- **Design (38a):** [ADR 0061](../adr/0061-plate-photo-matches-own-recipes.md) and
  [plan](auto-2026-12-08-plate-photo-design.md): the meal sheet offers today's planned and
  cooked dishes first; the photo job picks at most three of the household's own recipes,
  the person chooses.
- **Built (38b):** [plan](auto-2026-12-08-plate-photo.md): "cooked today" is read from today's
  "Tolerated it?" answers and stars instead of a new "cooked on" field.

## 39 Cooking course paths

Guided series such as "Low-histamine basics in 5 dishes".

- A path is a curated list of recipes plus knowledge articles (23) in order, with progress
  per person (cooked, tolerated). Content files, reviewed; recipes from the household's own
  or curated own recipes (no third-party texts republished). Lives in help and knowledge.
- **Decided (39a, [ADR 0058](../adr/0058-cooking-course-paths-as-content-files-progress-from-answers.md)):**
  a path is a content file next to the articles (`Articles/Paths/`); a step is either an
  article or a *kind of dish* from a fixed vocabulary of stored fields (verdict, category,
  technique, freshness, main ingredient, a load solved by a substitute), filled with the
  household's own matching recipes, so nothing third-party is republished; progress per
  person is read from "Vertragen?" answers, no new store; a third help group "Kochkurse",
  a page `/wissen/kurs/{id}` and one link on the diary's elimination phase card; no badges
  or streaks.

## 40 Cookbook pages

Photographing cookbook pages mostly works already: photo and PDF import (ADR 0011) take
several pages into one reviewed draft.

- **Gap:** a book is a source without a URL. The draft gets "From a book" with title,
  author and page, shown where the link would be, so the household finds the original.
  The book's text and photos stay private to the household (never shared outside it, also
  not through 17e).
- **Meal kits:** recipe cards from meal-kit boxes work the same way through the photo
  import; a line in the import help says so (40c), no feature of its own.
- **Design (40a):** [ADR 0059](../adr/0059-book-source-as-a-household-detail.md), plan
  [auto-2026-12-08-cookbook-design.md](auto-2026-12-08-cookbook-design.md): the book is a
  household detail in `recipe-extras.json`, set on the draft check page, shown instead of
  the "Original" link, never sent to another household.

## 41 Step photos and videos in the cooking mode

- Where the source's schema.org data has images or a video per step (`HowToStep.image`,
  `video`), ingest stores the reference per step (same handling and size limits as the
  recipe image, `recipe_images.py`); own photos per step can be added like recipe media
  (#60). The cooking mode shows them under the step, tap to enlarge. No hosting of
  third-party videos: a video is a link to the source.
- **Design (41a):** [ADR 0060](../adr/0060-step-media-stored-per-step-index.md), plan
  [auto-2026-12-08-step-media-design.md](auto-2026-12-08-step-media-design.md): source
  pictures only when the step counts match, own photo per step as a household extra.

## 42 Shopping together, live

Two or more people tick the same list at the same time, in the same market or in different
ones.

- **Same market:** the trip splits the list by department (ADR 0024 walking order): each
  person takes aisles ("you: produce and dairy, me: the rest"), sees the others' ticks live
  and what is still open in their part.
- **Different markets:** the list splits by market (each line goes to the market where it
  is cheapest or available, from paid prices and chains, #158, #159, or by hand); each
  person shops their market's part.
- **Sync:** live updates over one server push channel (Server-Sent Events from the
  existing app; no new service), on top of the offline sync of ADR 0017: changes are
  explicit states with ids, so ticks made offline merge without conflicts when the phone is
  back online. One machine stays one machine (cost brake).
- **Where it lives:** in the trip ("Shop together"), not a new page.
- **Decided (42a, [ADR 0064](../adr/0064-shopping-together-splits-the-trip.md)):** the list
  is already live (version stream `/einkauf/live`, explicit tick states), so 42 adds only the
  split: "Gemeinsam einkaufen" in the trip card, parts are contiguous runs of departments in
  walking order balanced by open lines (42b) or markets from 48b (42c), stored with the trip
  in `shopping-together.json` (ends with "Beenden", "Liste leeren" or after 6 h), "Nur meinen
  Teil" as a per-device view, "Tom hat es" from `DoneBy` on ticks. No new channel or service.

## 43 Our version of a recipe

- A saved household variant next to the original ("Original · Our version"), using the
  variant model of 15 (15a decides it for both). Editing a recipe today (#63) changes it in
  place; "our version" keeps the original intact and re-rated separately. The adapted
  version of 15 and our version can coexist; the ADR decides how they stack.

## 44 Nutrient gaps during elimination

- During an elimination phase (diary, ADR 0025) a removed food group can leave a gap
  (dairy: calcium; grains: fibre). From the nutrition values (12c) the diary shows a calm
  hint "Calcium is low this week" with recipes from the household that cover it and suit
  the person. Reference intake from the same published source as 12; wording without
  medical claim, with the dietitian note. Counting only.
- **Design (44a):** [ADR 0063](../adr/0063-nutrient-gaps-compare-the-person-with-themselves.md),
  plan [auto-2026-12-08-nutrient-gaps-design.md](auto-2026-12-08-nutrient-gaps-design.md):
  fibre and calcium, last week's meals against the person's own weeks before the phase, a
  quiet block in the phase card with up to three suitable recipes.

## 45 Accessibility for everyone

- Large text mode (beyond the browser zoom: layout tested at 200 %), read-aloud of steps
  in the cooking mode (shares the speech synthesis of 22), a plain-language variant of the
  key texts (verdict, "why", disclaimer) as an optional locale-like setting. The a11y gate
  in CI (#120, #130) grows with each.
- Design (45a, [ADR 0069](../adr/0069-display-settings-for-text-size-and-plain-language.md),
  plan `auto-2026-12-08-a11y-plus-design.md`): text size and plain language are device display
  settings next to theme and accent; plain language is a `.Plain` overlay on a small key set,
  not a locale; read-aloud of each new step is a cooking-mode choice. Measured: the layout
  holds at 150 %, breaks at 200 % (tab bar, recipe page).

## 46 Restaurant memory

- Per household: restaurants visited (name, place, optional map point from OpenStreetMap
  like markets, ADR 0014), what each person ordered and whether it was tolerated (same
  "Tolerated it?" answers). Shown in "Eating out" (14) before the next visit. No ratings
  of restaurants for others, no public data.
- **Design (46a):** [ADR 0066](../adr/0066-restaurant-memory-as-a-household-store.md), plan
  [auto-2026-12-08-restaurant-memory-design.md](auto-2026-12-08-restaurant-memory-design.md):
  `restaurants.json` per household, a third segment "Restaurants" in "Auswärts essen",
  answers are the "Tolerated it?" yes/no, a kept menu can be linked to a restaurant; no map
  point and no stars for now.

## 47 Restock the basics

- The household marks its staple substitutes (lactose-free milk, oat cream). When the
  pantry (20) says one is running low or was used up in cooking, it goes onto the shopping
  list automatically (a quiet line "restock"), and into the daily reminder (30) only if
  the person opted in.
- **Design (47a):** [ADR 0068](../adr/0068-restock-staples-by-item-key.md), plan
  [auto-2026-12-08-restock-design.md](auto-2026-12-08-restock-design.md): `staples.json`
  per household (item keys), marked in the two item sheets, a restock line is added when a
  pantry change crosses into "used up" or below "Nachkaufen ab", never on a timer.

## Order and dependencies

| Stage | Depends on | Parallel with |
|---|---|---|
| 13a, 14a, 15a, 16a, 17a, 18a | – | each other |
| 13b–13e | 13a; 13d also wish 7b | 14, 15, 17 |
| 14b | 14a | 13, 15 |
| 14c, 14d | 14b | |
| 15b | 15a | |
| 15c, 15d | 15b | |
| 16b, 16c | 16a, wish 7b | |
| 17b–17f | 17a, in order | |
| 18b–18f | 18a; 18d also 13b | 13, 14, 15 |
| 18g | 18c, Marvin's account decision | |
| 19a, 20a, 21a, 22a, 23a, 24a | – | each other and the first six `a` stages |
| 19b, 19c | 19a | |
| 20b–20d | 20a; 20c also 13c | |
| 21b, 21c | 21a | |
| 22b | 22a | |
| 23b | 23a | |
| 24b, 24c | 24a; 24c also 20b | |
| 25a–32a | – | each other and all other `a` stages |
| 25b | 25a, 14b | |
| 26b | 26a | |
| 27b | 27a | |
| 28b, 28c | 28a, 27b (`basic` stamp, ADR 0048); 28c also 28b | |
| 29b | 29a | |
| 30b | 30a, Marvin (VAPID secret) | |
| 31b | 31a; guest votes also 21b | |
| 32b | 32a | |
| 33a–40a | – | each other and all other `a` stages |
| 33b | 33a, 21c | |
| 34b | 34a, 23a | |
| 35b | 35a | |
| 36b, 36c | 36a | |
| 37b | 37a, 35b | |
| 38b | 38a | |
| 39b | 39a, 23b | |
| 40b | 40a | |
| 40c | – | |
| 41a–47a | – | each other and all other `a` stages |
| 41b | 41a | |
| 42b, 42c | 42a | |
| 43b | 43a, 15a | |
| 44b | 44a, 12f, 8b or diary phases | |
| 45b–45d | 45a; 45c also 22a | |
| 46b | 46a, 14b | |
| 47b | 47a, 20b | |
