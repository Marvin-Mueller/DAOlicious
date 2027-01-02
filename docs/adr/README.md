# Architecture decision records (ADRs)

Short notes on decisions that shape the **structure** of the app and will not be obvious
later. One file per decision, numbered consecutively, never deleted: a superseded ADR gets
the status "superseded by NNNN".

## When an ADR, when not

**An ADR** is for a structural decision: a new project, layer or platform; a new
dependency with weight (framework, library, external service, database); a new kind of
data store or a change to the data contract or its versioning; a change to the
ingest/runtime split, to hosting, security boundaries (sign-in, secrets, who may reach
what) or to how CI and the automation enforce rules; a deviation from an existing ADR.
An ADR stays short (about one page) and states the decision, not the feature around it.

**Not an ADR** is the design of a feature: where it lives in the flow, its pages, texts,
rules, stages and limits. That goes into a plan, `docs/plans/<feature>.md`
([plans README](../plans/README.md)), and once the feature is live into a short
description in `docs/features/<feature>.md` ([features README](../features/README.md)).
A feature that also makes a structural decision gets both: the plan for the design and a
short ADR for the decision, linking each other. Adding a store file, a table column or a
page in the way existing ADRs already describe is not a new decision.

The developer agent writes a needed ADR in the same PR as the plan; the reviewer blocks a
structural change without one and a feature design written as an ADR.

## Template

```markdown
# NNNN. Title

- Status: proposed | accepted | superseded by NNNN
- Date: YYYY-MM-DD

## Context
What forces the decision?

## Decision
What applies from now on?

## Consequences
What becomes easier, what harder, what needs attention?

## Rejected alternatives
Briefly, with a reason.
```

## List

- [0001 Ingest expensive and offline, runtime cheap and read-only](0001-ingest-and-runtime.md)
- [0002 C# for domain and runtime, Python for scraping](0002-csharp-and-python.md)
- [0003 Hosting on Fly.io with exactly one machine and SQLite](0003-hosting-fly-one-machine.md)
- [0004 Platform strategy: web and PWA first, native later](0004-platform-strategy.md)
- [0005 Enforce architecture rules automatically](0005-automated-architecture-rules.md)
- [0006 "Today for": choosing people and groups](0006-today-for-and-groups.md)
- [0007 Diets and allergens as traits of the ingredient](0007-diets-and-allergens.md)
- [0008 Multilingual UI: text catalog per language, dialects as a variant](0008-multilingual-ui.md)
- [0009 Operations: backup, rollback and monitoring without extra cost](0009-operations-backup-rollback-monitoring.md)
- [0010 News and tours from the changelog](0010-news-and-tours.md)
- [0011 More import sources: recipe pages directly, photo and text via a reviewed draft](0011-import-sources-draft.md)
- [0012 Own details on the recipe next to the DB, search and filters at runtime](0012-own-details-and-search.md)
- [0013 Delete recipes with undo; the runtime may delete rows](0013-delete-with-undo.md)
- [0014 Favourite markets from OpenStreetMap, without a map in the app](0014-markets-from-openstreetmap.md)
- [0015 Accounts with passkeys only, instead of a shared site password](0015-accounts-with-passkeys.md)
- [0016 Public code, private non-open data](0016-public-code-private-data.md)
- [0017 Offline mode: stored pages and a shopping list that syncs later](0017-offline-mode.md)
- [0018 When a native app becomes worth it](0018-when-native-apps.md)
- [0019 Re-rate automatically after updates, via a fingerprint of the rules](0019-re-rating-after-updates.md)
- [0020 Market map with Leaflet and OpenStreetMap tiles](0020-market-map.md)
- [0022 Roadmap page from the public repository, read anonymously at runtime](0022-roadmap-page.md)
- [0023 Conflict-free parallel pull requests: changelog fragments and no shared lists](0023-conflict-free-parallel-prs.md)
- [0024 Store department per ingredient, set by the ingest](0024-store-departments.md)
- [0025 Food and symptom diary: own store per person, hints from counting](0025-food-diary.md)
- [0026 Versioned contract for recipes.db](0026-versioned-db-contract.md)
- [0027 Household data: plain JSON files in one household folder behind one gate](0027-household-data-folder.md)
- [0028 Amount class per flag for dose-sensitive traits](0028-dose-class-per-flag.md)
- [0029 Intolerance settings that scale: one picker, options inside the trait](0029-intolerance-settings-that-scale.md)
- [0030 Receipts feed the paid prices, through the "Note prices" form](0030-receipts-into-paid-prices.md)
- [0031 Nutrition as its own axis: per-line values at ingest, sums at runtime](0031-nutrition-as-its-own-axis.md)
- [0032 Products as one-line-per-ingredient recipes](0032-products-as-one-line-per-ingredient-recipes.md)
- [0033 Eating out: allergy card from reviewed templates, menu photo as a reviewed draft](0033-eating-out.md)
- [0034 Adapted recipes: variants next to the original, one switch the whole app follows](0034-recipe-variants.md)
- [0036 Several households: the household folder is the tenant, recipes join by membership](0036-households-as-tenants.md)
- [0037 Native app: one .NET MAUI codebase with native screens, small platform extensions](0037-native-app-with-dotnet-maui.md)
- [0038 Agent key: automated checks from the cloud read the live app without a passkey](0038-agent-key-for-cloud-checks.md)
- [0039 Seasonal and regional: calendar in the knowledge base, month masks stored at ingest](0039-seasonal-calendar-as-stored-month-masks.md)
- [0041 Knowledge articles: content files, linked from the stored reasons](0041-knowledge-articles-as-content-files.md)
- [0049 Reminders: web push woken by a scheduled workflow, no extra machine or library](0049-reminders-one-daily-digest.md)
- [0070 Knowledge gaps are stored as flags, not as a separate list](0070-knowledge-gaps-as-flags.md)
- [0072 A pure runtime library shared by the server and the native app](0072-shared-runtime-library-for-server-and-app.md)
- [0071 Heat state per flag for heat-labile traits](0071-heat-state-per-flag.md)
- [0073 Homemade ingredients: a household's own recipe stands in for a line, merged at ingest](0073-homemade-ingredients-as-stored-flag-overlay.md)
- [0074 Lines no list knows make a recipe "uncertain": Yellow with its own label](0074-unknown-lines-make-a-recipe-uncertain.md)
- [0075 Measured histamine contents are a detail under "Why?", never part of the verdict](0075-measured-histamine-as-detail.md)
- [0076 Split point per recipe line: where a portion can be taken out, decided at ingest](0076-split-point-per-line.md)
- [0077 Page transitions on top of enhanced navigation, glass as a token layer](0077-page-transitions-and-glass.md)
- [0078 Switchable feature areas, one household setting read by every page](0078-switchable-feature-areas.md)
- [0079 Walking order learnt from ticks, kept as a household tick log](0079-learned-walking-order.md)
- [0080 Recipes are stored in German and metric; US measures are a display choice](0080-german-metric-recipes-and-display-measures.md)
- [0081 Share key: an iOS Shortcut sends images to the photo import](0081-share-key-for-the-image-shortcut.md)
- [0082 English page addresses and query parameters](0082-english-addresses.md)
- [0083 Hard-to-find ingredients: alternatives stored at ingest, filtered per party at runtime](0083-hard-to-find-ingredients-stored-at-ingest.md)
- [0084 Native app screens with Blazor Hybrid: one UI for web and app](0084-native-app-screens-with-blazor-hybrid.md)
- [0085 Redesign "cookbook under glass": two layers, platform CSS first, three small libraries](0085-redesign-cookbook-under-glass.md)
- [0086 Too much left out is Red; the broth of a soup is load-bearing](0086-too-much-left-out-is-red.md)
- [0087 The bowl mark and blueberry as the one brand colour](0087-bowl-mark-and-blueberry-brand-colour.md)
- [0088 Native frame around shared content in the app](0088-native-frame-around-shared-content.md)
- [0089 Instant by default: answer on the device, confirm with the server](0089-instant-by-default.md)
- [0090 What a food overview may show of the histamine list](0090-what-a-food-overview-may-show.md)
- [0091 Family recipes: recordings are household files, speech stays on the device](0091-family-voices.md)
- [0092 A page without sign-in may show health data, for a host and for one day](0092-host-page-shows-health-data-by-link.md)
- [0093 QR codes come from a library (QRCoder)](0093-qr-codes-from-a-library.md)
- [0094 New recipes are found at night, from portals that do not forbid it](0094-discover-recipes-at-night.md)
- [0095 One scan that works out what it sees](0095-one-scan-for-everything.md)
- [0096 The parser reads the food names of the knowledge base](0096-parser-reads-knowledge-names.md)
- [0097 Foods only the steps or the title name are flags without a line](0097-foods-only-the-steps-name.md)
- [0099 A new household settles in: areas join one by one, by one list of rules](0099-new-households-settle-in.md)
- [0098 The camera stays open and works out what belongs together](0098-the-camera-stays-open.md)
- [0100 The server lays out the book for a printer (WeasyPrint)](0100-the-server-lays-out-the-book.md)
- [0102 Prices in two currencies: kept as paid, added up in the household's own](0102-prices-in-two-currencies.md)
- [0101 All tests run once, after the approval](0101-full-tests-after-the-approval.md)

## Numbers moved out (2026-12-08)

These were feature designs written as ADRs. Their numbers stay reserved and are not reused;
code and old pull requests may still say "ADR NNNN" for them. 0041 and 0049 were trimmed to
their structural decision above, their design moved to
[features/knowledge-articles.md](../features/knowledge-articles.md) and
[plans/reminders.md](../plans/reminders.md). 0067 is not on `master`.

- 0021 Cooking mode: own page, step text read at display time, timers in the browser: moved to [features/cooking-mode.md](../features/cooking-mode.md)
- 0035 Personal thresholds: suggested from counting, stored in the existing settings: moved to [features/personal-thresholds.md](../features/personal-thresholds.md)
- 0040 Pantry: "Zu Hause" is the shopping list's third state, inside the Shopping tab: moved to [features/pantry.md](../features/pantry.md)
- 0042 Meal prep: a batch is a planned meal that later meals are cooked in: moved to [features/meal-prep.md](../features/meal-prep.md)
- 0043 Voice in the cooking mode: on-device recognition only, fixed commands, browser only: moved to [features/voice-in-cooking-mode.md](../features/voice-in-cooking-mode.md)
- 0044 Budget planning: shopping cost from the household's paid prices: moved to [features/budget.md](../features/budget.md)
- 0045 Kids: an age group on a person, a "mild" taste and a step tag from ingest: moved to [features/kids.md](../features/kids.md)
- 0046 Travel mode: packs follow the kitchen card's language, dishes rated at ingest: moved to [features/travel-packs.md](../features/travel-packs.md)
- 0047 Cooking for guests: an expiring form link writes a dated guest person into the host household: moved to [features/guests.md](../features/guests.md)
- 0048 Recipe from leftovers: a coverage filter on the recipe list, and an LLM draft only through the reviewed import: moved to [features/leftovers.md](../features/leftovers.md)
- 0050 Vote on tonight's dish: a short-lived ballot in the "Today" card that writes one plan entry: moved to [features/dish-vote.md](../features/dish-vote.md)
- 0051 Sharing the diary with a doctor: the report stays a document the person hands over, no read-only link: moved to [features/doctor-report.md](../features/doctor-report.md)
- 0052 Monthly review: a month card in the diary that only counts what is stored: moved to [features/monthly-review.md](../features/monthly-review.md)
- 0053 Occasions: a named meal slot with courses and a prep timeline counted back from serving time: moved to [features/occasions.md](../features/occasions.md)
- 0054 Technique how-tos: steps tagged at ingest, how-tos as knowledge articles: moved to [features/techniques.md](../features/techniques.md)
- 0055 Rating per person: stars next to "Tolerated it?", never part of the traffic light: moved to [features/rating.md](../features/rating.md)
- 0056 Substitutes: one sheet from the stored flag, household learning only reorders: moved to [features/substitutes.md](../features/substitutes.md)
- 0057 "Surprise me" fills the week from dishes everyone liked, as a mode of "Fill the week": moved to [features/week-fill.md](../features/week-fill.md)
- 0058 Cooking course paths: content files that point at kinds of dishes, progress read from "Vertragen?": moved to [features/course-paths.md](../features/course-paths.md)
- 0059 Cookbook pages: the book is a household detail of the recipe, not a source URL: moved to [features/cookbook-pages.md](../features/cookbook-pages.md)
- 0060 Step photos and videos: source images stored per step at ingest, own photos as household extras: moved to [features/step-media.md](../features/step-media.md)
- 0061 Plate photo: today's dishes first, a photo only picks among the household's own recipes: moved to [features/plate-photo.md](../features/plate-photo.md)
- 0062 Our version of a recipe: a household base text next to the original: moved to [features/our-version.md](../features/our-version.md)
- 0063 Nutrient gaps: compare the person with their own weeks before the phase, fibre and calcium only: moved to [features/nutrient-gaps.md](../features/nutrient-gaps.md)
- 0064 Shopping together: a split of the trip on top of the live list, no new channel: moved to [features/shopping-together.md](../features/shopping-together.md)
- 0065 One trip, several markets: a market per line and an ordered trip: moved to [features/multi-market-trip.md](../features/multi-market-trip.md)
- 0066 Restaurant memory: a household store next to the menus, answers like "Tolerated it?": moved to [features/restaurant-memory.md](../features/restaurant-memory.md)
- 0068 Restocking: staples are a household list of item keys, restock lines come from pantry changes: moved to [features/restock.md](../features/restock.md)
- 0069 Accessibility for everyone: text size and plain language as device display settings: moved to [features/display-settings.md](../features/display-settings.md)
