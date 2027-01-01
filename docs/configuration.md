# Configuration reference

Every setting the web app and the Python ingest read, with its default, what it does and
where it is read. Nothing here is needed for a local start: the defaults run the demo
([quick start](../README.md#quick-start)). How the hosted instance sets its values is in
[hosting](hosting.md).

The web app uses the usual .NET configuration: `appsettings.json`, then
`appsettings.<Environment>.json`, User Secrets in development, then environment variables.
A key such as `Daolicious:Auth:Password` is written `Daolicious__Auth__Password` as an
environment variable. The Python ingest reads only environment variables; the web app
passes its own environment on to the ingest processes it starts.

## Web app (`src/DAOlicious.Web`)

### Data and storage

| Key | Default | Purpose | Read in |
|---|---|---|---|
| `Daolicious:DbPath` | `data/recipes.db` (Docker image: `/data/recipes.db`) | The shared recipe DB. A relative path counts from the repository root. Its folder also holds household one's files, own photos, drafts and the LLM caches. | `Program.cs` |
| `Daolicious:ProfilesPath` | `profiles.json` next to the DB | Profiles of household one; its folder is the data root with groups, accounts and further households. | `Program.cs` |
| `Daolicious:DataProtectionKeysPath` | unset (keys in memory) | Folder for the Data Protection keys, so sign-ins and forms survive a restart. The Docker image sets `/data/keys`. | `Program.cs` |
| `Daolicious:MarketLogosPath` | unset (names instead of logos) | Folder with the chains' logos, `<chain>.svg` or `.png`. Only for a private installation ([market logos](features/market-logos.md)). | `Shopping/MarketLogos.cs` |
| `Daolicious:ExchangeRates` | on in production, off elsewhere | Read the euro rate of the European Central Bank in the background (ADR 0102). | `Shopping/Currencies/ExchangeRateJob.cs` |
| `Daolicious:TimeZone` | `Europe/Zurich` | Zone in which "Today for" resets at night and the season month is taken (ADR 0006). | `Profiles/AudienceResolver.cs` |
| `Daolicious:SpeechPath` | unset (Docker image: `/app/speech`) | Folder with the speech model the devices load for "Erzählen", filled by `scripts/fetch-speech.sh`. Unset: typing only. | `Import/SpeechFiles.cs` |
| `Daolicious:SeasonMonth` | unset (current month) | Fixes the season month to `1`–`12`; for screenshots and tests. | `Recipes/SeasonMonth.cs` |

### Sign-in and access

| Key | Default | Purpose | Read in |
|---|---|---|---|
| `Daolicious:Auth:User` | `dao` | User name of the machine access to `/ops` (Basic auth). | `Security/SitePasswordMiddleware.cs` |
| `Daolicious:Auth:Password` | empty | Password of that machine access. Empty disables it; in development the app then stays open. Hosted: Fly secret from the repo secret `SITE_PASSWORD`. | `Security/SitePasswordMiddleware.cs` |
| `Daolicious:Api:Token` | empty | Shared secret of the Verdict API (`X-DAO-Token`). The API also accepts an account's personal extension token (ADR 0015) in the same header; it answers 401 to everything only when this is empty and no account exists. The site password is never checked there. | `Api/ApiTokenOptions.cs` |
| `SignUp:Households` | `20` | Most further households (household one not counted). | `Household/SignUpLimits.cs` |
| `SignUp:OpenStartLinks` | `3` | Most open links per account that start a household. | `Household/SignUpLimits.cs` |
| `SignUp:AccountsPerHousehold` | `12` | Most accounts per household, open invitations included. | `Household/SignUpLimits.cs` |
| `Daolicious:AgentDemo:Enabled` | unset (production only) | Builds the agent's demo household after every start (ADR 0038). | `Household/AgentDemoHousehold.cs` |
| `Daolicious:AgentDemo:DelaySeconds` | `20` | Wait after the start before the demo household is built. | `Household/AgentDemoHousehold.cs` |
| `Daolicious:AgentDemo:ReadyMade` | unset (the image sets it) | Folder with the demo recipes already rated: copied after a start instead of rating them again. | `Household/AgentDemoHousehold.cs` |
| `Daolicious:NativeApp:AppId` | `dev.daolicious.app` | Id of the native app on both platforms. | `Accounts/NativeAppIdentity.cs` |
| `Daolicious:NativeApp:AndroidCertificates` | none | SHA-256 fingerprints of the certificates the Android app is signed with; only these builds sign in ([hosting](hosting.md#native-app)). | `Accounts/NativeAppIdentity.cs` |
| `Daolicious:NativeApp:AppleTeamId` | none | Apple Developer team id that signs the app. | `Accounts/NativeAppIdentity.cs` |

### Import (the web app starting the Python ingest)

All under `Daolicious:Ingest`, bound to `RecipeImportOptions` (`Import/RecipeImportOptions.cs`).

| Key | Default | Purpose |
|---|---|---|
| `PythonPath` | `ingest/.venv/bin/python` | Python interpreter of the ingest. |
| `WorkingDirectory` | repository root | Working directory of the ingest process. |
| `Module` | `daolicious_ingest.import_recipes` | Module started as `python -m`. |
| `DbPath` | `Daolicious:DbPath` | DB the ingest writes; follows the app's DB unless set. |
| `TimeoutSeconds` | `120` | One recipe import (scrape, score, translate). |
| `RefreshTimeoutSeconds` | `600` | Batch re-rating and translation. The nightly search gets this time once per portal. |
| `ReevaluateOnStartup` | unset (production only) | Re-rate recipes, scanned products and label photos rated with older rules after a start. |
| `ReevaluateDelaySeconds` | `60` | Wait after the start before that job runs. |
| `ExtractTimeoutSeconds` | `200` | Reading a photo, PDF or text into a draft with Claude, or drafting a recipe. |
| `MenuReadTimeoutSeconds` | `660` | Reading a menu photo when eating out. |
| `ProductTimeoutSeconds` | `45` | Looking up one scanned product. |

### Roadmap page

All under `Daolicious:Roadmap`, bound to `RoadmapOptions` (`Roadmap/RoadmapSource.cs`, ADR 0022).

| Key | Default | Purpose |
|---|---|---|
| `Repository` | `Marvin-Mueller/DAOlicious` | Public repository whose backlog and pull requests the page shows. |
| `Branch` | `master` | Branch whose backlog counts. |
| `CacheFor` | `00:10:00` | How long one read from GitHub is reused. |

### Environment only

| Variable | Default | Purpose | Read in |
|---|---|---|---|
| `ANTHROPIC_API_KEY` | unset | Claude key. Without it the draft sources (photos, PDFs, text, posts) are hidden and the ingest stays heuristic. Hosted: Fly secret from the repo secret of the same name. | `Program.cs`, ingest |
| `DAOLICIOUS_LLM_FIXTURE` | unset | JSON file with a fixed Claude answer for end-to-end tests; no request leaves the machine. | `Program.cs`, `extract_draft.py` |
| `DAOLICIOUS_LLM_FIXTURE_PAUSE` | `0` | Seconds that fixed answer pauses between pieces of 24 characters, to look at results that arrive one by one. | `llm_fixture.py` |
| `VAPID_PRIVATE_KEY` | unset (reminders off) | Key pair of the daily web push reminder (ADR 0049); the first deploy creates it as a Fly secret. | `Reminders/PushKeys.cs` |
| `DAOLICIOUS_VERSION` | `dev` | Commit shown by `/ops/status`; the deploy sets it, the smoke test checks it. | `Program.cs` |
| `FLY_APP_NAME` | unset | Set by Fly.io; host name for links printed by the account commands. | `Program.cs` |
| `ASPNETCORE_ENVIRONMENT` | `Production` in the image | `Development` keeps the app open without a site password and turns off the production-only jobs. | ASP.NET Core |

## Python ingest (`ingest/daolicious_ingest`)

### Knowledge and tools

| Variable | Default | Purpose | Read in |
|---|---|---|---|
| `DAOLICIOUS_SIGHI_CACHE` | `data/sighi-cache.json` (scoring fails without it; point it at `data/sighi-demo.json` without the private list) | SIGHI list passed to the scoring CLI (ADR 0016); CI and E2E point it at `data/sighi-demo.json`. | `score_bridge.py` |
| `DAOLICIOUS_NUTRITION_TABLE` | `data/nutrition-cache.json` when present, else none | Food table for nutrition values (ADR 0031); without one no nutrition is stored. | `score_bridge.py` |
| `DAOLICIOUS_CLI_DIR` | Debug build of `DAOlicious.Ingest.Cli` | Folder of the built scoring CLI; relative paths count from the repository root. | `score_bridge.py` |
| `DAOLICIOUS_PRODUCT_API_URL` | Open Food Facts v2 product URL | Product lookup for the scanner, `{code}` is the barcode. | `product_import.py` |

### Claude helpers

Every helper needs `ANTHROPIC_API_KEY` and is off without it. Its switch set to `off`, `0`,
`false` or `no` turns it off even with a key. The model, the time budget per process (in
seconds) and the cache file (in the DB's folder unless set) can be changed per helper.

| Helper | Switch | Model | Time budget | Cache file | Read in |
|---|---|---|---|---|---|
| Structural roles | `DAOLICIOUS_LLM_ROLES` | `DAOLICIOUS_LLM_MODEL` (`claude-opus-5-5`) | `DAOLICIOUS_LLM_BUDGET_S` (`90`) | `DAOLICIOUS_LLM_CACHE` (`llm-role-cache.sqlite`) | `llm_role.py` |
| Translation | `DAOLICIOUS_TRANSLATE` | `DAOLICIOUS_TRANSLATE_MODEL` (`claude-opus-5-5`) | `DAOLICIOUS_TRANSLATE_BUDGET_S` (`120`) | `DAOLICIOUS_TRANSLATE_CACHE` (`llm-translation-cache.sqlite`) | `llm_translate.py` |
| Written variants | `DAOLICIOUS_VARIANTS` | `DAOLICIOUS_VARIANTS_MODEL` (`claude-opus-5-5`) | `DAOLICIOUS_VARIANTS_BUDGET_S` (`180`) | `DAOLICIOUS_VARIANTS_CACHE` (`llm-variant-cache.sqlite`) | `llm_variant.py` |

`DAOLICIOUS_LLM_MODEL` also covers recipes, labels, shopping lists, plate photos and a person in
own words (`extract_draft.py`), menu photos (`menu_photo.py`) and a host's list (`host_list.py`).
Receipts, the sorting of photos, menu designs and the stocktake always use their own small
model, whatever the variable says.

Recipes, labels, menu photos and a host's list are read with Claude Opus 5.5 at its fast speed,
which costs twice as much per token. Another `DAOLICIOUS_LLM_MODEL` is always asked at the
normal speed.

## Keeping this page right

`DocsTests` fails when a `Daolicious:*` key in the web app or a `DAOLICIOUS_*` variable in
the app or the ingest is missing here. Options bound from a section (the tables for
`Ingest` and `Roadmap`) are not checked; add a row when you add a property.
