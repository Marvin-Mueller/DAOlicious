# Architecture decision records (ADRs)

Short notes on decisions that shape the structure and will not be obvious later.
One file per decision, numbered consecutively, never
delete: superseded ADRs get the status "superseded by NNNN".

**When a new ADR?** New project or new layer, new dependency with
weight (framework, service, database), change to the data contract or to the
architecture split, new platform, deviation from an existing ADR.
The developer agent writes it in the same PR as the plan.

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
- [0021 Cooking mode: own page, step text read at display time, timers in the browser](0021-cooking-mode.md)
- [0022 Roadmap page from the public repository, read anonymously at runtime](0022-roadmap-page.md)
- [0023 Conflict-free parallel pull requests: changelog fragments and no shared lists](0023-conflict-free-parallel-prs.md)
- [0024 Store department per ingredient, set by the ingest](0024-store-departments.md)
- [0025 Food and symptom diary: own store per person, hints from counting](0025-food-diary.md)
- [0026 Versioned contract for recipes.db](0026-versioned-db-contract.md)
- [0027 Household data: plain JSON files in one household folder behind one gate](0027-household-data-folder.md)
- [0028 Amount class per flag for dose-sensitive traits](0028-dose-class-per-flag.md)
- [0033 Eating out: allergy card from reviewed templates, menu photo as a reviewed draft](0033-eating-out.md)
- [0029 Intolerance settings that scale: one picker, options inside the trait](0029-intolerance-settings-that-scale.md)
- [0030 Receipts feed the paid prices, through the "Note prices" form](0030-receipts-into-paid-prices.md)
- [0032 Products as one-line-per-ingredient recipes](0032-products-as-one-line-per-ingredient-recipes.md)
- [0034 Adapted recipes: variants next to the original, one switch the whole app follows](0034-recipe-variants.md)
- [0036 Several households: the household folder is the tenant, recipes join by membership](0036-households-as-tenants.md)
- [0035 Personal thresholds: suggested from counting, stored in the existing settings](0035-personal-thresholds-from-counting.md)
- [0031 Nutrition as its own axis: per-line values at ingest, sums at runtime](0031-nutrition-as-its-own-axis.md)
- [0037 Native app: one .NET MAUI codebase with native screens, small platform extensions](0037-native-app-with-dotnet-maui.md)
- [0038 Agent key: automated checks from the cloud read the live app without a passkey](0038-agent-key-for-cloud-checks.md)
- [0039 Seasonal and regional: calendar in the knowledge base, month masks stored at ingest](0039-seasonal-calendar-as-stored-month-masks.md)
- [0047 Cooking for guests: an expiring form link writes a dated guest person into the host household](0047-guest-invites-write-a-dated-guest-person.md)
- [0042 Meal prep: a batch is a planned meal that later meals are cooked in](0042-meal-prep-as-batches-in-the-week-plan.md)
- [0046 Travel mode: packs follow the kitchen card's language, dishes rated at ingest](0046-travel-packs-from-the-card-language.md)
- [0045 Kids: an age group on a person, a "mild" taste and a step tag from ingest](0045-kids-as-people-with-an-age-group.md)
- [0041 Knowledge articles: content files, linked from the stored reasons](0041-knowledge-articles-as-content-files.md)
- [0044 Budget planning: shopping cost from the household's paid prices](0044-budget-from-paid-prices.md)
- [0040 Pantry: "Zu Hause" is the shopping list's third state, inside the Shopping tab](0040-pantry-as-the-shopping-lists-third-state.md)
- [0043 Voice in the cooking mode: on-device recognition only, fixed commands, browser only](0043-voice-in-the-cooking-mode-on-device-only.md)
- [0049 Reminders: one opt-in daily digest per device, the today card's content as web push](0049-reminders-one-daily-digest.md)
- [0050 Vote on tonight's dish: a short-lived ballot in the "Today" card that writes one plan entry](0050-votes-on-tonights-dish.md)
- [0051 Sharing the diary with a doctor: the report stays a document the person hands over, no read-only link](0051-doctor-report-stays-a-document.md)
- [0048 Recipe from leftovers: a coverage filter on the recipe list, and an LLM draft only through the reviewed import](0048-leftovers-as-a-list-filter-and-a-reviewed-draft.md)
- [0052 Monthly review: a month card in the diary that only counts what is stored](0052-monthly-review-counts-stored-data.md)
- [0053 Occasions: a named meal slot with courses and a prep timeline counted back from serving time](0053-occasion-menus-with-a-backward-timeline.md)
- [0054 Technique how-tos: steps tagged at ingest, how-tos as knowledge articles](0054-technique-how-tos-as-tagged-steps.md)
- [0055 Rating per person: stars next to "Tolerated it?", never part of the traffic light](0055-rating-per-person.md)
- [0056 Substitutes: one sheet from the stored flag, household learning only reorders](0056-substitute-sheet-and-household-learning.md)
- [0059 Cookbook pages: the book is a household detail of the recipe, not a source URL](0059-book-source-as-a-household-detail.md)
- [0060 Step photos and videos: source images stored per step at ingest, own photos as household extras](0060-step-media-stored-per-step-index.md)
- [0057 "Surprise me" fills the week from dishes everyone liked, as a mode of "Fill the week"](0057-surprise-me-fills-the-week-from-dishes-everyone-liked.md)
- [0058 Cooking course paths: content files that point at kinds of dishes, progress read from "Vertragen?"](0058-cooking-course-paths-as-content-files-progress-from-answers.md)
- [0061 Plate photo: today's dishes first, a photo only picks among the household's own recipes](0061-plate-photo-matches-own-recipes.md)
- [0063 Nutrient gaps: compare the person with their own weeks before the phase, fibre and calcium only](0063-nutrient-gaps-compare-the-person-with-themselves.md)
- [0062 Our version of a recipe: a household base text next to the original](0062-our-version-as-a-household-base-variant.md)
- [0068 Restocking: staples are a household list of item keys, restock lines come from pantry changes](0068-restock-staples-by-item-key.md)
- [0065 One trip, several markets: a market per line and an ordered trip](0065-one-trip-several-markets.md)
- [0069 Accessibility for everyone: text size and plain language as device display settings](0069-display-settings-for-text-size-and-plain-language.md)
- [0066 Restaurant memory: a household store next to the menus, answers like "Tolerated it?"](0066-restaurant-memory-as-a-household-store.md)
- [0064 Shopping together: a split of the trip on top of the live list, no new channel](0064-shopping-together-splits-the-trip.md)
