# Architecture

One page to get started. All documentation: [`docs/README.md`](README.md). Domain rules:
`CLAUDE.md`; the traffic light end to end: [verdict.md](verdict.md). Decisions and their
reasons: [`docs/adr/`](adr/README.md). How live features work: [`docs/features/`](features/README.md);
plans of features in progress: [`docs/plans/`](plans/README.md). Product picture: [`docs/product/feature-map.md`](product/feature-map.md).

## Basic split

**Ingest is expensive and offline, runtime is cheap and read-only** ([ADR 0001](adr/0001-ingest-and-runtime.md)).

```
                 INGEST (once per recipe)                           RUNTIME (every request)
 ┌─────────────────────────────────────────────────────┐   ┌──────────────────────────────────┐
 │ Python  ingest/daolicious_ingest                    │   │ C#  DAOlicious.Web (Blazor SSR)  │
 │  scrape_web/chefkoch → parse_ingredients →          │   │   pages, verdict API, /healthz   │
 │  structural_role (+ llm_role for borderline) →      │   │        │                         │
 │  cooking_context → score_bridge ──┐                 │   │        ▼                         │
 │                                   ▼                 │   │ C#  DAOlicious.Data              │
 │  C#  DAOlicious.Ingest.Cli (RecipeScorer,           │   │   SqliteRecipeQuery (read-only)  │
 │      Knowledge: SIGHI, lactose, traits, substitutes)│   │   VerdictRule per profile        │
 │                                   │                 │   └────────────────┬─────────────────┘
 │  write_db ◄───────────────────────┘                 │                    │
 └──────────────────────────┬──────────────────────────┘                    │
                            ▼                                               │
                 SQLite  data/recipes.db  ◄─────────────────────────────────┘
                 (+ recipe-images/, profiles.json, groups.json, shopping-list.json, meal-plan.json, markets.json, recipe-extras.json, accounts.json, llm-role-cache.sqlite)
```

Import from the app (`/import`, extension) starts the Python ingest as a
background job (`ImportJobWorker` → `PythonRecipeImporter`), one at a time.
The app loads nearby markets the same way at the push of a button via the ingest
(`PythonMarketLoader` → `daolicious_ingest.markets`, OpenStreetMap, [ADR 0014](adr/0014-markets-from-openstreetmap.md)).

## Projects and allowed dependencies

| Project | Job | may use |
|---|---|---|
| `DAOlicious.Domain` | model, `RecipeScorer`, `VerdictRule`; pure, without I/O | nothing |
| `DAOlicious.Knowledge` | load the knowledge base (SIGHI cache, lactose, traits/allergens, substitutes; ADR 0007; seasonal calendar, ADR 0039; hard-to-find ingredients, ADR 0083) | Domain |
| `DAOlicious.Ingest.Cli` | rating in the ingest (JSON in/out) | Domain, Knowledge |
| `DAOlicious.Runtime` | pure runtime shared by server and native app (ADR 0072): read models of stored recipes, "Today for" resolution (`PartySelection`), verdict per party over stored flags (`RecipeEvaluation`, `ProductEvaluation`), portions, shopping-list and week-plan logic, the `/api/app/v1` contract; no I/O, types keep their namespace (`DAOlicious.Data`, contract `DAOlicious.Web.Api`) | Domain |
| `DAOlicious.App.Core` | the native app's logic without UI (ADR 0072 point 4): typed client for `/api/app/v1` (`AppApiClient`: timeouts, version check, failures as `AppApiFailure`), "Today for" party and verdicts on the device (`DeviceHousehold`), the household's data with or without a connection (`DeviceData`: SQLite cache of the server's answers and all recipes, outbox for changes), the recipe pictures (`DevicePhotos`), the sign-in (`AppSession`), the product lookup by barcode (`ProductLookup`), what keeps both in step for every page (`HouseholdSync`), and the recipes the pages show (`AppRecipes`) | Domain, Runtime |
| `DAOlicious.Data` | SQLite read path, stores, search (ADR 0012) | Domain, Runtime |
| `DAOlicious.UI` | Razor components shared by the web app and the native app (ADR 0084), the UI text catalogue (`Texts`, `Locales/*.json` embedded from `DAOlicious.Web`), the native app's route table and frame colours and what a page puts on its bars (`Navigation/`, ADR 0088), what the app's home screen widgets show (`Widgets/`); data through parameters or interfaces declared here; types keep their namespaces (`DAOlicious.Web.*`) | Domain, Runtime |
| `DAOlicious.Web` | UI, API, import jobs, profiles, accounts (`Accounts/`, ASP.NET Core Identity with passkeys, ADR 0015), operations (`/ops`, ADR 0009) | Domain, Runtime, Data, UI |
| `ingest/` (Python) | scraping, parsing, roles, writing the DB | Ingest.Cli as a process; reads the food names in the public data files of Knowledge (`known_foods.py`, [ADR 0096](adr/0096-parser-reads-knowledge-names.md)), so the parser knows a food without a list of its own |
| `extension/` (TS) | traffic light on chefkoch.de | verdict API |

These rules are checked by `tests/DAOlicious.Architecture.Tests` (layers) and
`scripts/guardrails.sh` (file size) in every CI run ([ADR 0005](adr/0005-automated-architecture-rules.md)).

## Where a new feature goes

| Part | Place |
|---|---|
| Rule that decides a verdict or a load | `DAOlicious.Domain` (pure, unit tests), never in the Web project |
| Ingredient data, substitutes, traits | knowledge base files (skill `maintain-knowledge-base`) |
| Something computed per recipe | ingest + new field in `flags_json` or a column (skill `change-schema`) |
| Read model or query over recipes | `DAOlicious.Data` behind `IRecipeQuery` / `IRecipeCommands` (ingredient check: `IIngredientCatalog`; scanned products: `IProductQuery`, answer rule `ProductAnswer` in the domain) |
| Household state (lists, plans, settings) | a store in the feature folder of `DAOlicious.Web`, file listed in `Operations/DataFiles.cs` (backup) |
| Endpoints, store, helpers of a feature | one folder per feature in `DAOlicious.Web` (`Shopping/`, `Planning/`, `Recipes/` …), `Map…Endpoints` extension |
| Pages and UI parts | `Components/Pages`, `Components/UI`; data through the services above, never SQLite directly (ADR 0004) |
| Visible texts | `Locales/*.json` (ADR 0008) |
| Explanations for people (background behind the "why", with sources) | `Articles/*.md` and `Articles/sources.json` in the web project, linked from the stored flag axes by `ArticleTopics` (ADR 0041) |
| Texts for third parties in their own language (kitchen card for restaurant staff) | reviewed templates in `EatingOut/allergy-card.json`, keys from the pure `AllergyCard` in the Domain; not UI locale keys (ADR 0033) |

A new project, layer, data store or contract change needs an ADR and an update of this
page in the same PR.

## Data stores

| Store | Written by | Notes |
|---|---|---|
| `recipes.db` (SQLite) | Python ingest; runtime only deletes (trash, a household's own version) | recipes, flags, nutrition per line (`nutrition_json`, ADR 0031), translations, products from Open Food Facts ([ADR 0032](adr/0032-products-as-one-line-per-ingredient-recipes.md)), written recipe variants and households' own versions (`recipe_variants`, [ADR 0034](adr/0034-recipe-variants.md), [features/our-version.md](features/our-version.md)), how long opened foods keep (`storage_rules`, [features/pantry.md](features/pantry.md) point 5); contract above |
| `llm-role-cache.sqlite` | ingest | cache of borderline role decisions |
| Household JSON files (list below) | the web app, one store class each, atomic write-then-move | household state, one folder per household ([ADR 0027](adr/0027-household-data-folder.md), [ADR 0036](adr/0036-households-as-tenants.md)) |
| `recipe-images/`, own photos | ingest / web app | photos only in the backup with `?images=1`; Fly volume snapshots cover them |
| `exchange-rates.json` | web app, in the background | newest euro rate of the ECB, public and not in the backup ([ADR 0102](adr/0102-prices-in-two-currencies.md)) |
| `ops/` (`errors.jsonl`, feedback) | web app | operations, ADR 0009 |

### Household files

JSON files next to the DB, one folder per household (`households/<id>/` for all but household
one), each written by one store class in the web app with an atomic write-then-move:

- People: `profiles.json`, `groups.json`, and their profile photos as files in `person-photos/`
  (one per person, named in `profiles.json`; backed up like own recipe photos). (`accounts.json` is the one global file: the
  account index in the data root, [ADR 0015](adr/0015-accounts-with-passkeys.md).)
- Recipes: `recipe-extras.json` (favourites, notes, tags, books), recordings of people telling a recipe
  in `recipe-voices/` ([ADR 0091](adr/0091-family-voices.md)), `cookbook.json` (how the printed
  cookbook looks, [features/printed-cookbook.md](features/printed-cookbook.md)), `dish-votes.json`,
  `substitute-experience.json` (which substitutes worked, wish 36c).
- Planning: `meal-plan.json`, `plan-occasions.json` (named meals with a serving time,
  [features/occasions.md](features/occasions.md)), `saved-menus.json` and `menu-designs.json` (menus and print designs of one's own,
  [features/menu-booklet.md](features/menu-booklet.md)).
- Cooking: `cook-together.json` (a recipe two people are cooking right now,
  [features/cooking-together.md](features/cooking-together.md)), `cook-now.json` (what each device is cooking, to go on with on
  another one, [features/cooking-on-another-device.md](features/cooking-on-another-device.md)),
  `cooked.json` (dishes finished in the
  last hours and what that changed, for the undo, [features/after-cooking.md](features/after-cooking.md)).
- Everything: `history.json` (what the app added lately, to undo it, [features/history.md](features/history.md)).
- Shopping: `shopping-list.json`, `shopping-share.json`, `shopping-prices.json`,
  `receipt-aliases.json`, `shopping-aisles.json`, `shopping-products.json`,
  `bought-products.json` (what was bought last per item and market),
  `checked-products.json` (barcodes checked last), `pantry.json`,
  `staples.json` (items always kept at home, wish 47b), `purchases.json` (what was bought when), `markets.json`,
  `market-favourites.json`, `market-notes.json`, `market-walk-orders.json`,
  `market-walks.json` and `market-aisles.json` (ticks of past trips and aisles per item the
  walking order is learnt from, [ADR 0079](adr/0079-learned-walking-order.md)),
  `border-trip.json` and `export-slips.json` (who comes along when shopping abroad, and the slips for the VAT,
  [features/shopping-abroad.md](features/shopping-abroad.md)).
- Eating out: `host-guides.json` (links for hosts, hashes only, ADR 0092), `menus.json` (rated menu dishes, wish 14c), `restaurants.json` (restaurants,
  visits and who tolerated what, [features/restaurant-memory.md](features/restaurant-memory.md)).
- App: `reminders.json` (devices that get the daily reminder, ADR 0049), `feature-areas.json`
  (areas the household switched off, [ADR 0078](adr/0078-switchable-feature-areas.md), and what still
  waits for a new household, [ADR 0099](adr/0099-new-households-settle-in.md)), `area-use.json` (the last
  days each area was used, [features/feature-areas.md](features/feature-areas.md)).

Rules that hold for all of them:

- Paths and the shared lock come from `Household/HouseholdFolder` ([ADR 0027](adr/0027-household-data-folder.md)).
- The folder also carries the household's change signal (`HouseholdStamp`): every store save
  that changes something bumps it, and open pages follow it over `/live`
  ([ADR 0089](adr/0089-instant-by-default.md)).
- The stores of a household are built once in `Household/HouseholdStores` and resolve per
  request through `HouseholdRegistry` (the signed-in account's household, household one
  without a request), never as root singletons ([ADR 0036](adr/0036-households-as-tenants.md)).
- The household id `journey` is reserved: it holds the culinary journey's recipes
  ([features/journey.md](features/journey.md)).
- Recipes join a household by membership (`recipe_households`, read through
  `SharedRecipes.For(id)`).
- Every file is listed in `Operations/DataFiles.cs`. The daily backup carries every kept
  household; export and ZIP restore only the requester's (`Operations/HouseholdFiles`).
- Deleting a further household removes its accounts, index entry, memberships and folder
  (`Household/HouseholdDeletion`, wish 17f).

## Data contract

The SQLite DB is the boundary between Python (writes) and C# (reads). The contract is
versioned and tested on both sides: `data/recipes-db-contract.json`, described in
[data-contract.md](data-contract.md) ([ADR 0026](adr/0026-versioned-db-contract.md)). Schema in
`ingest/daolicious_ingest/write_db.py`, reading in `src/DAOlicious.Data/SqliteRecipeQuery.cs`,
version of the flags in `flags_version`, fingerprint of the rating rules in `rules_stamp`
(after updates the ingest re-rates outdated rows at startup, [ADR 0019](adr/0019-re-rating-after-updates.md)).
Precomputed step data lives there too: `techniques_json` on `recipes` and `recipe_variants`
(kitchen techniques per stored German step, `techniques.py`, [features/techniques.md](features/techniques.md));
the runtime only maps the ids to embedded how-to articles (`Recipes/StepHowTos`).
`step_tags_json` on `recipes` holds tags per step (`["kids"]`: children can help,
`kids_steps.py`, [features/kids.md](features/kids.md) point 5; `oven`: the step needs the oven,
`step_appliances.py`, [features/one-field.md](features/one-field.md)); the
runtime reads it as `StepTags`, shows it and filters by it.
Change them only together: skill
`.claude/skills/change-schema`. The only exception: the runtime deletes rows permanently
(`SqliteRecipeCommands`, after 7 days in the trash, ADR 0013).

The words around a purpose ("zum Braten mit Speck") are one list for both sides:
`ingest/daolicious_ingest/purposes.json`, read by the parser and embedded in `DAOlicious.Knowledge`.

## Languages

All visible texts are in `src/DAOlicious.Web/Locales/<language>.json` (de, en,
es, de-CH, gsw-zh, gsw-be) and are read via `Texts` (`@T["Key"]`); the
language comes from the cookie `dao-lang` or the browser ([ADR 0008](adr/0008-multilingual-ui.md)).
A CI test checks for missing keys and hard-coded texts.
The ingest translates recipe contents and knowledge base names (Claude or `names.json`) and
stores them (`recipe_translations`, `display_names` in `flags_json`); `ContentLanguage`
only selects at runtime.
Every stored recipe is German and metric: a source in another language is translated (and
cups, oz, °F converted) at ingest before rating; metric or US measures are only a display
choice per device (`dao-masse`, `Measures`, [ADR 0080](adr/0080-german-metric-recipes-and-display-measures.md)).

## Access

Every page sits behind `SitePasswordMiddleware`: a passkey sign-in (cookie `dao-auth`,
Identity with an own store on `accounts.json`, [ADR 0015](adr/0015-accounts-with-passkeys.md)).
The site password (Basic auth, secret `SITE_PASSWORD`) only opens `/ops/*` for machines
(ops check, deploy, backups). With a passkey, only `GET /ops/status` opens, for accounts of household
one, the operator household ([ADR 0036](adr/0036-households-as-tenants.md)); every signed-in
browser may post its page timings to `/ops/vitals`. Endpoints marked `AllowAnonymous` (sign-in, invitation links,
passkey steps, static files) and `/api` (`X-DAO-Token`), `/healthz`, `/share/…` stay open;
they check for themselves. `POST /share/image` takes only the account's share key in
`X-DAO-Share` and can only add a photo draft ([ADR 0081](adr/0081-share-key-for-the-image-shortcut.md)).

The native app (ADR 0037) talks to `/api/app/v1` (`Api/AppApi.cs`; the contract records,
JSON settings and route prefix live in `DAOlicious.Runtime`, `AppApiContracts.cs` and
`AppApiSyncContracts.cs`, so server and app share one shape, ADR 0072; the snapshot
`tests/DAOlicious.Web.Tests/Snapshots/app-api-v1.txt` pins it, and a change to any record
the API sends, nested ones such as `PersonProfile` included, updates it on purpose): it signs in with the same passkeys and gets a token per device
(`Authorization: Bearer daoapp_…`, only its hash in `accounts.json`, `AppDevice`), which ends
with sign-out or when the account's security stamp changes. Recipes are read only (stored
flags, people, groups); the app rates on the device with `DAOlicious.Domain`. Shopping list,
week plan and diary (`Api/AppApiSync.cs`, `Api/AppApiDiary.cs`) are read and written through
an outbox sync: the app sends its changes in order, each safe to replay (explicit states, ids
made on the device), and gets the fresh state back; the shopping part shares `ShoppingSync`
with the PWA's offline sync (ADR 0017). A scanned product (`Api/AppApiProducts.cs`) is looked up
like on the web, as an import job when it is unknown, and rated on the device. The token check fixes the request's account and
household (`HouseholdRegistry.Pin`), so household stores are taken from the request services
after it, never as handler parameters. A breaking change gets a new version prefix.

## Operations

Fly.io, exactly one machine with volume `/data` ([ADR 0003](adr/0003-hosting-fly-one-machine.md)),
deploy on every merge to `master`, health check `/healthz`, smoke test.
Release process: `docs/automation/background.md`.

## Platforms

Web app first, installable on the phone as a PWA ([ADR 0004](adr/0004-platform-strategy.md)).
The native app is one .NET MAUI codebase for iOS, iPadOS, Android and macOS whose screens
show the web app's Razor components in a `BlazorWebView` (shared library `DAOlicious.UI`,
same CSS, [ADR 0084](adr/0084-native-app-screens-with-blazor-hybrid.md)) inside a native
frame of system tab bar, navigation bar, sheets and menus
([ADR 0088](adr/0088-native-frame-around-shared-content.md)), with the shared
`DAOlicious.Domain` rating offline on the device and small Swift parts for what only Swift can do
(`native/apple/Phone`: timers on the lock screen and home screen widgets; `native/apple/Watch`: shows what the phone cooks,
[ADR 0037](adr/0037-native-app-with-dotnet-maui.md), wishes 18b to 18g); the PWA stays.
