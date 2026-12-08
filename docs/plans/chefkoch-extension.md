# Plan: Chefkoch tolerability browser extension

> Status: implemented (T1–T6 implemented and tested)
> Branch base: `feat/domain-core`
> Language of the docs: English. Code comments/identifiers as in the repo (English).

A cross-platform browser extension that, while browsing chefkoch.de, shows a
tolerability traffic light (green/yellow/red) for histamine and lactose intolerance
right next to the recipe title. The extension sends **nothing but
the URL** to a local backend, which reuses the existing C#/Python pipeline for
the assessment.

---

## 1. Goals & non-goals

### Goal
- When a Chefkoch **recipe detail page** is opened, a traffic light is shown inline
  next to the title. If the recipe is not in the DB yet, the request triggers
  a **one-time ingest** (scrape → parse → score → persist), after that it's a
  pure DB lookup. Loading state (spinner) visible during the ingest.
- On **search result/list pages** a traffic light is shown per recipe card,
  **but only for recipes already imported** (batch DB lookup, no import).
- Runs on Chromium (Chrome/Edge/Brave, MV3), Firefox and Safari from one
  shared codebase.

### Non-goals (deliberately excluded)
- **No full crawl** of Chefkoch and no background prefetch of unknown
  recipes. Ingest only happens when a human actually opens a detail page.
- **No client-side assessment.** The scoring logic and in particular the
  SIGHI histamine list never leave the server (see §3).
- **No live search across all of Chefkoch.** List traffic lights only show what is
  already in the local DB.
- **No store release.** Distribution unpacked (Chromium/Firefox) or via an
  Xcode wrapper (Safari). No web store, no add-ons portal.
- **No new backend project.** Endpoints live in the existing `DAOlicious.Web`.

---

## 2. Architecture & data flow

The extension consists of three parts: two content scripts (detail + list),
a background service worker (central fetcher) and an options page
(backend URL + token). All network calls go through the background worker,
which thanks to `host_permissions` is not subject to the page's CORS policy.

### 2a. Detail page (ingest path possible)

```
chefkoch.de/rezepte/<id>/...  (detail page, opened by a human)
        │
        │ 1. content-detail.ts finds the title element (defensive selectors)
        │    injects a traffic-light placeholder (spinner)
        ▼
content-detail.ts ──runtime.sendMessage({type:"verdict", url})──▶ background.ts
                                                                      │
                                              2. fetch POST /api/recipe-verdict
                                                 header X-DAO-Token   │
                                                      ▼
                                            DAOlicious.Web (localhost:5241)
                                                      │
                                       derives chefkoch-<id> from url
                                                      │
                                  ┌───────────────────┴───────────────────┐
                                  │ known? (IRecipeQuery.GetById)          │
                                  │                                        │
                              yes: DB lookup (runtime)       no: IRecipeImporter
                                  pure read                       .ImportAsync(url)
                                  fast                            (ingest, >=2s rate limit,
                                  │                               can take a few seconds)
                                  │                               then GetById
                                  └───────────────────┬───────────────────┘
                                                      │ { id, verdict, known, flagSummary }
                                                      ▼
background.ts ──reply to content-detail.ts──▶ spinner replaced by traffic light
```

### 2b. List page (runtime only, never ingest)

```
chefkoch.de search result/category page (opened by a human)
        │
        │ 1. content-list.ts collects all visible recipe cards,
        │    extracts the /rezepte/<id>/ ID from each card's href
        ▼
content-list.ts ──sendMessage({type:"batch", ids:[...]})──▶ background.ts
                                                                  │
                                          2. fetch POST /api/verdicts/batch
                                                  ▼
                                        DAOlicious.Web
                                          pure DB lookup per id
                                          UNKNOWN ids are NOT imported
                                                  │ { verdicts: { "chefkoch-<id>": "Green", ... } }
                                                  ▼
background.ts ──reply──▶ content-list.ts sets a traffic light only on cards
                         whose id appears in the result; others stay without one
```

The background worker is the only place with network access and the only one
that knows the backend URL + token (from `storage`, filled by the options page).

---

## 3. Architecture conformance (non-negotiable)

These points must be actively secured in code and tests, not just in docs:

1. **Ingest expensive & offline, runtime cheap & read-only.**
   - `/api/recipe-verdict`: checks the DB cache **first** (`GetById`); only on a
     cache miss is `ImportAsync` called. Viewing a recipe once is the ingest
     event; every further request is a pure read.
   - `/api/verdicts/batch`: exclusively `GetById` reads, **no** path to
     `ImportAsync`. This is the structural guarantee against a background crawl.
2. **The SIGHI list (histamine) is NOT public domain.** The assessment — and with it
   any contact with the SIGHI data — stays entirely server-side. The
   extension only receives the finished `Verdict` enum (Green/Yellow/Red) plus a
   short, displayable list of reasons. **No** scoring rules,
   thresholds or raw histamine data are delivered to the client.
3. **robots.txt / ToS are respected.** There is no automated crawl:
   only the one page the human opened in the browser is scraped,
   and that via the existing Python pipeline, which checks robots.txt and keeps the
   `>=2s` rate limit. The extension never fetches chefkoch.de directly — it
   only talks to the local backend.
4. **Determinism at runtime.** Same ID → same verdict without network, because
   the list and cache-hit paths are pure DB reads over precomputed fields.

---

## 4. Backend (DAOlicious.Web)

### 4.1 Starting point (verified)
- `src/DAOlicious.Web/Program.cs` already registers via DI:
  - `IRecipeQuery` → `SqliteRecipeQuery` (singleton)
  - `IRecipeImporter` → `PythonRecipeImporter` (scoped)
  - Razor components (static SSR). **There are currently no minimal API routes.**
- `IRecipeQuery.GetById(string id)` → `RecipeDetail?` (with `Verdict`,
  `HasUnfixableCore`, `Flags`).
- `IRecipeImporter.ImportAsync(string url, CancellationToken ct)` →
  `ImportOutcome` (`Kind` ∈ {Success, Invalid, Failed}, `Message`).
- `RecipeImportHelper` is `static partial` and already contains
  `ValidateChefkochAddress(string)`; the URL pattern is additionally checked in
  `PythonRecipeImporter` via the regex `^https://www\.chefkoch\.de/rezepte/\d+/`.
- ID scheme (verified in `ingest/.../import_recipes.py`,
  `recipe_id_from_url`): regex `/rezepte/(\d+)/` → `f"chefkoch-{digits}"`.
- `Verdict` enum: `Green=0, Yellow=1, Red=2` (`DAOlicious.Domain/Enums.cs`).
- Default URL (from `launchSettings.json`): `http://localhost:5241`
  (https profile additionally `https://localhost:7061`).

### 4.2 New/changed files

| File | Kind | Content |
|---|---|---|
| `src/DAOlicious.Web/Api/VerdictEndpoints.cs` | new | Extension method `MapVerdictApi(this IEndpointRouteBuilder)`; registers both routes, encapsulates token check and ID derivation. |
| `src/DAOlicious.Web/Api/VerdictContracts.cs` | new | Request/response records (System.Text.Json). |
| `src/DAOlicious.Web/Api/ApiTokenOptions.cs` | new | Options record for the shared secret (`Daolicious:Api:Token`). |
| `src/DAOlicious.Web/Import/RecipeImportHelper.cs` | changed | New method `RecipeIdFromAddress(string)` → `chefkoch-<digits>` or `null` (mirrored Python logic, source-generated regex). |
| `src/DAOlicious.Web/Program.cs` | changed | Options binding for `Daolicious:Api`; `app.MapVerdictApi();` after `MapRazorComponents`; CORS deliberately NOT opened (the fetch runs in the worker, not in the page context). `public partial class Program {}` at the end of the file for `WebApplicationFactory` (tests). |
| `src/DAOlicious.Web/appsettings.json` | changed | Placeholder section `Daolicious:Api:Token` (empty; the real secret via user secrets / `appsettings.Development.json`, **do not** commit). |

### 4.3 Endpoint contract: `POST /api/recipe-verdict`

Purpose: tolerability for one specific detail page; cache hit = read,
cache miss = one-time ingest.

Request:
```json
{ "url": "https://www.chefkoch.de/rezepte/4432551781096876/Shakshuka.html" }
```

Success response (200), recipe was already known (runtime):
```json
{
  "id": "chefkoch-4432551781096876",
  "verdict": "Yellow",
  "known": true,
  "imported": false,
  "flagSummary": ["Tomate (Histamin)", "Sahne (Laktose)"]
}
```

Success response (200), recipe freshly imported (ingest):
```json
{
  "id": "chefkoch-4432551781096876",
  "verdict": "Green",
  "known": true,
  "imported": true,
  "flagSummary": []
}
```

Server-side flow:
1. Check the token from the header `X-DAO-Token` → missing/wrong ⇒ `401`.
2. `RecipeImportHelper.RecipeIdFromAddress(url)`; `null` ⇒ `400`
   (`{ "error": "invalid_url" }`).
3. `IRecipeQuery.GetById(id)`:
   - Hit ⇒ response with `known:true, imported:false`.
   - No hit ⇒ `IRecipeImporter.ImportAsync(url, ct)`:
     - `Success` ⇒ `GetById(id)` again; response `imported:true`.
       (If, against expectations, there is no row after Success: `502`,
       `{ "error": "import_inconsistent" }`.)
     - `Invalid` ⇒ `400` `{ "error": "invalid_url", "detail": "<Message>" }`.
     - `Failed` ⇒ `502` `{ "error": "import_failed", "detail": "<Message>" }`.
4. `verdict` is serialized as the enum **name** (`JsonStringEnumConverter`),
   so the client needs no number magic.
5. `flagSummary` projected from `RecipeDetail.Flags` (short strings for the
   tooltip/reasoning display; NO raw SIGHI data, only display text).

Note on latency: because of the rate limit (>=2s) and the Python subprocess, the ingest
path can take several seconds. The endpoint answers synchronously; the content script
shows a spinner meanwhile. Choose a generous server timeout (CancellationToken
from the request).

### 4.4 Endpoint contract: `POST /api/verdicts/batch`

Purpose: list traffic lights. **Pure DB lookup, never import.**

Request:
```json
{ "ids": ["chefkoch-123", "chefkoch-456", "chefkoch-789"] }
```

Response (200):
```json
{
  "verdicts": {
    "chefkoch-123": "Green",
    "chefkoch-789": "Red"
  }
}
```
- Only **known** IDs appear in the map; `chefkoch-456` (unknown) is deliberately
  missing — the client shows no traffic light for missing IDs.
- Token check as above (`401` when missing/wrong).
- Defensive: limit an empty/too large `ids` list (e.g. max. 100 per request,
  above that `400`), validate IDs against `^chefkoch-\d+$` and ignore invalid ones.
- Addresses (since 2026-12-08, portal list pages): `{"ids": [], "urls": ["https://fooby.ch/…"]}`.
  The backend maps each address with `WebRecipeId.RecipeIdFor` (same rule as the ingest),
  answers under the address as sent and adds `"urlIds": {"<address>": "web-…"}` for the
  link into the app. `ids` and `urls` together at most 100; addresses over 2048 characters
  are skipped. Still a pure lookup, never an import.
- Implementation: `GetById` per ID; only add hits to the map.
  (Optional later step: a dedicated batch query in `IRecipeQuery`; for the
  first iteration the loop over existing reads is enough.)

### 4.5 Token validation & localhost binding
- Shared secret in `ApiTokenOptions` (`Daolicious:Api:Token`), read from
  config/user secrets. Constant-time comparison (`CryptographicOperations
  .FixedTimeEquals` over UTF-8 bytes) against the header `X-DAO-Token`.
- If **no** token is configured: in development the endpoints are still active, but
  log a warning; when in doubt `503`/`401`, so no open endpoint is exposed
  without protection. (The default setup is localhost-only, see below.)
- Binding: the backend runs on `localhost`/`127.0.0.1` (launchSettings). No
  binding to `0.0.0.0` in the plan. Token + localhost together are enough for the private
  tool.
- Helper function `RequireToken(HttpRequest, ApiTokenOptions) -> IResult?`
  (null = ok), reused by both routes, so auth stays unit-testable.

### 4.6 Registration in Program.cs
- After `var app = builder.Build();` and the existing middlewares:
  - `app.MapVerdictApi();` (own map extension, keeps Program.cs lean).
- Bind options: `builder.Services.Configure<ApiTokenOptions>(builder
  .Configuration.GetSection("Daolicious:Api"));`
- JSON options for the minimal API: register `JsonStringEnumConverter`
  (either globally via `ConfigureHttpJsonOptions` or per endpoint with
  explicit `JsonSerializerOptions`).
- Add `public partial class Program {}` at the end of the file (for `WebApplication
  Factory<Program>` in the tests).

---

## 5. Extension (`extension/`)

### 5.1 Tech decision: build tool
**esbuild** (recommended) instead of bare `tsc`:
- Bundles `webextension-polyfill` and several TS modules per entry point into one
  file each (MV3 loads content scripts/worker as single files — bundling
  saves manual module wiring).
- Very fast rebuilds (`--watch`) for the unpacked dev loop.
- `tsc --noEmit` additionally runs only as a typecheck in CI/pre-commit.
Short rationale: esbuild = bundling + speed; `tsc` alone can't bundle and
would force relative ESM imports in the browser context.

### 5.2 Folder structure (top-level `extension/`)
```
extension/
├─ package.json            # deps: webextension-polyfill, esbuild, typescript, vitest
├─ tsconfig.json
├─ build.mjs               # esbuild script: builds all entry points into dist/
├─ src/
│  ├─ background.ts        # service worker: central fetcher, token from storage
│  ├─ content-detail.ts    # detail page: traffic light incl. spinner next to the title
│  ├─ content-list.ts      # list page: batch traffic lights only for known recipes
│  ├─ options.ts           # options page logic (save/load URL + token)
│  ├─ options.html         # options page markup
│  ├─ lib/
│  │  ├─ messages.ts       # message types (verdict/batch) + type guards
│  │  ├─ chefkoch-id.ts    # extractRecipeId(url) -> "chefkoch-<id>" | null
│  │  ├─ api.ts            # callBackend(...) wrapper around fetch + token header
│  │  ├─ traffic-light.ts  # traffic-light DOM construction (Verdict -> badge element)
│  │  └─ selectors.ts      # defensive Chefkoch selectors (one central place)
│  └─ styles.css           # injected styles (traffic-light badge, spinner)
├─ manifest.json           # MV3 (source; copied to dist/)
├─ icons/                  # 16/32/48/128 px
└─ dist/                   # esbuild output (gitignored); the "unpacked" directory
```
Add `extension/dist/` to `.gitignore`.

### 5.3 manifest.json (MV3)
- `"manifest_version": 3`
- `"permissions": ["storage"]` (for backend URL + token)
- `"host_permissions"`: backend URL(s), default
  `["http://localhost:5241/*", "https://localhost:7061/*"]` — lets the
  worker fetch without page CORS. (The user can set a different
  URL in the options; `host_permissions` must cover it — the default covers the
  launchSettings ports.)
- `"background": { "service_worker": "background.js", "type": "module" }`
  (Firefox: `background.scripts` fallback; handle via `webextension-polyfill` and
  a manifest adjustment in the Firefox build).
- `"content_scripts"`:
  - Detail: `"matches": ["*://www.chefkoch.de/rezepte/*"]`, loads
    `content-detail.js` + `styles.css`.
  - List: `"matches"` for search/categories (e.g.
    `"*://www.chefkoch.de/rs/*"`, `"*://www.chefkoch.de/rezepte/kategorien/*"`,
    home page with cards) — defensive, broad matches; the script does a
    graceful no-op if no cards are found.
  - Detail and list matches may overlap; each script decides
    itself via a DOM probe whether it is responsible (detail recognizes a single title,
    list recognizes card containers).
- `"options_ui": { "page": "options.html", "open_in_tab": true }`
- `"action"`: small popup optional (can open the options); for the MVP
  `options_ui` is enough.
- Firefox: additional `browser_specific_settings.gecko.id` for a stable ID.

### 5.4 Components

**background.ts (central fetcher)**
- Listens via `browser.runtime.onMessage` for `{type:"verdict", url}` and
  `{type:"batch", ids}`.
- Reads backend URL + token from `browser.storage.local`.
- Builds the fetch with the header `X-DAO-Token`; returns a structured answer
  (`{ok, verdict?, verdicts?, error?}`).
- Robust against backend down: timeout + `{ok:false, error:"backend_unreachable"}`.
- The only place with network access (bypasses CORS, keeps the token away from
  content scripts).

**content-detail.ts**
1. Derive the ID from `location.href` via `extractRecipeId`; no match ⇒ no-op.
2. Search for the title element defensively (`selectors.ts`, several fallback selectors,
   e.g. `h1[class*="recipe"]`, `h1`); not found ⇒ graceful no-op (no error).
3. Inject the traffic-light badge with a **spinner** next to the title (idempotent: check
   first whether it's already injected — because of SPA navigation/reinjection).
4. `sendMessage({type:"verdict", url})`; wait for the answer.
5. Replace the spinner with the traffic light (`traffic-light.ts`), on error with a neutral
   "?" badge with a tooltip (backend not reachable / import failed).
6. Show `flagSummary` as a tooltip/`title` on the badge ("why yellow?").

**content-list.ts**
1. Find card containers defensively; collect all recipe links (`a[href*="/rezepte/"]`),
   `extractRecipeId` per link.
2. Collect unique IDs ⇒ `sendMessage({type:"batch", ids})`.
3. For every ID in the answer map, inject the traffic light on the matching card;
   IDs without an entry stay without a traffic light (no import triggered).
4. For cards loaded later (infinite scroll): `MutationObserver` optional in a
   later iteration; the MVP processes the initially loaded DOM. Idempotency
   via a `data-dao-injected` marker.

**options.ts / options.html**
- Fields: backend URL (default `http://localhost:5241`), token.
- Save in `browser.storage.local`; a "Test connection" button calls the
  background worker with a dummy batch request (`ids:[]`) and shows
  ok/error. That way the auth configuration can be verified.

**lib/chefkoch-id.ts**
- `extractRecipeId(url: string): string | null` — regex `/rezepte/(\d+)/`,
  returns `chefkoch-<digits>` or `null`. Mirrors the Python/C# logic exactly
  (the single source of truth is the server; the client function is only for list IDs and
  pre-filtering). Pure function ⇒ unit-testable.

**Polyfill / cross-browser**
- `webextension-polyfill` as the `browser.*` namespace; esbuild bundles it into every
  entry point. Chromium understands `browser.*` via the polyfill, Firefox/Safari natively.
- Manifest differences (worker `type:module` vs. Firefox `background.scripts`)
  solved via build variants or a shared manifest with a Firefox override;
  document in the build script.

**Defensive DOM injection (cross-cutting)**
- All Chefkoch selectors central in `selectors.ts`; every lookup has fallbacks
  and on failure leads to a graceful no-op instead of an exception.
- Injection always idempotent (marker attribute), so re-runs (SPA/reload) don't
  create duplicates.

---

## 6. Safari packaging

Safari doesn't load unpacked extensions; packaging goes through an Xcode wrapper.

1. **Prerequisite:** macOS with Xcode + command line tools.
2. **Convert** (from the built `dist/`):
   ```
   xcrun safari-web-extension-converter extension/dist \
     --project-location extension/safari \
     --app-name "DAOlicious" --bundle-identifier dev.daolicious.extension
   ```
   Creates an Xcode wrapper project (a macOS app that hosts the extension).
3. Open **in Xcode**, signing (local developer team / "Sign to Run
   Locally" for private use), build, start the app.
4. In Safari: enable under *Settings → Extensions*; if needed *Develop →
   Allow Unsigned Extensions* for local builds.
5. On every relevant extension change: rebuild `dist/`, run the converter again
   or update the copied resources in the Xcode project,
   rebuild. Document this re-pack step in the README.
6. `extension/safari/` is generated output — either gitignore it or deliberately
   commit it (decision during implementation; default: gitignore, instructions in the README).

---

## 7. Test strategy (TDD mandatory)

Tests are written **before** the implementation (red → green → refactor).

### 7.1 C# backend (xUnit, net10.0)
Existing project `tests/DAOlicious.Web.Tests` (xunit 2.9, Test SDK 17.14).
Integration tests via `Microsoft.AspNetCore.Mvc.Testing`
(`WebApplicationFactory<Program>`) — for that, make `Program` partial and add
`Microsoft.AspNetCore.Mvc.Testing` to the test csproj. `IRecipeQuery` and
`IRecipeImporter` are replaced by fakes in the factory (cache hit/miss
deterministically controllable, no real Python subprocesses).

New test files:
- `RecipeIdFromAddressTests.cs` (pure unit tests of the new helper method):
  - valid URLs → `chefkoch-<digits>` (theory, incl. the example ID).
  - non-recipe URLs / missing digits → `null`.
  - parity with the Python rule (same examples as `test_import_recipes.py`).
- `VerdictEndpointsTests.cs` (integration):
  - `recipe-verdict` **cache hit**: `GetById` returns a recipe ⇒ `imported:false`,
    the fake importer is **not** called (assertion on call count = 0).
  - `recipe-verdict` **cache miss → import success**: `GetById` first null, after
    `ImportAsync` (fake = Success) a hit ⇒ `imported:true`, correct verdict.
  - `recipe-verdict` **import Invalid/Failed** → `400`/`502` with an error body.
  - `recipe-verdict` **invalid URL** → `400`, importer not called.
  - **Token auth**: missing/wrong `X-DAO-Token` → `401` (both routes).
  - `verdicts/batch` **lookup**: mixed known/unknown IDs ⇒ map contains
    only known ones; **the importer is never called** (central crawl guarantee).
  - `verdicts/batch` limit/validation: too many IDs → `400`; invalid
    ID formats are ignored.
  - Verdict serialization as the string name (not a number).

### 7.2 Extension (TS unit tests, vitest)
**vitest** (fits esbuild/TS, fast, no browser needed). In `extension/`:
- `chefkoch-id.test.ts`: `extractRecipeId` — valid/invalid URLs, parity with
  the C#/Python rule (same example IDs).
- `messages.test.ts`: type guards for the message discriminated union.
- `background.test.ts`: message handling with mocked `browser.runtime`/`fetch`
  (token header set? right route per message type? error mapping when the
  backend is down?). `webextension-polyfill` and `fetch` via vitest mocks.
- DOM-related functions (`traffic-light.ts`) optionally with jsdom; keep the injection logic
  with marker idempotency testable (pure DOM manipulation).

### 7.3 Manual verification
1. Start the backend (`dotnet run` → `http://localhost:5241`), set the token in
   `appsettings.Development.json`/user secrets.
2. Build the extension (`node build.mjs`), load `extension/dist` "unpacked" in Chrome under
   `chrome://extensions`; enter URL+token in the options,
   "Test connection".
3. Open a known recipe → traffic light immediately (cache hit). Open an unknown recipe
   → spinner, traffic light after ingest; DB row checked.
4. Open a search result page → only already imported cards carry a traffic light; no
   new DB rows are created (crawl guarantee confirmed manually).
5. Cross-checked in Firefox (`about:debugging` → temporary add-on).
6. Cross-checked in Safari via the Xcode wrapper (§6).

---

## 8. Open risks
- **Chefkoch DOM fragility:** selectors can break with redesigns.
  Mitigation: central `selectors.ts` with fallbacks, graceful no-op, marker
  idempotency. On breakage only one file needs adjusting.
- **Safari signing:** a local build requires a developer team/"Sign to Run
  Locally" and possibly "Allow Unsigned Extensions"; re-pack on every
  change. The most laborious packaging path.
- **Port/URL stability:** the backend URL is configurable, but the default ports
  (5241/7061) must match `host_permissions`. If the user deviates,
  `host_permissions` (and thus a rebuild) must be adjusted — highlight this
  in the README.
- **Ingest latency in the request:** a synchronous `recipe-verdict` call can block for several
  seconds (rate limit + subprocess). Mitigation: spinner UX,
  generous server/client timeout. If it gets annoying: a later iteration with a
  polling/job model (deliberately not in the MVP).
- **MV3 service worker lifecycle:** the worker can be frozen between messages;
  don't keep state in worker memory, read token/URL fresh from `storage` on every
  call.

---

## 9. Decision log (all final)
1. **Target browsers:** Chromium (MV3) + Firefox + Safari, shared codebase with
   `webextension-polyfill`; Safari additionally via
   `xcrun safari-web-extension-converter` + Xcode wrapper (doesn't run unpacked).
2. **Backend:** minimal API routes in the existing `DAOlicious.Web` (no new
   project); reuse of `IRecipeImporter` + `IRecipeQuery` via DI.
   `recipe-verdict` (cache-hit read or ingest), `verdicts/batch` (read only).
3. **Extension tech:** TypeScript with an **esbuild** build step, output to
   `extension/dist/` (rationale: bundling + fast rebuilds; `tsc` only for the typecheck).
4. **Repo location:** top-level folder `extension/`.
5. **Backend URL/CORS:** fetch in the background service worker with `host_permissions`
   (bypasses page CORS); backend URL + token configurable on the options page,
   default `http://localhost:5241`.
6. **Endpoint protection:** header `X-DAO-Token: <secret>` (stored in the options,
   validated by the backend in constant time) plus localhost binding.
7. **Overlay UX:** traffic light inline next to the recipe title on detail pages, spinner
   during ingest; list pages show a traffic light per card only for already known
   recipes (batch endpoint); defensive selectors, graceful no-op.
8. **Distribution:** unpacked dev extension (Chromium/Firefox), Safari via
   converter+Xcode. No store.

---

## 10. Subtasks & parallelization

Breakdown of the plan (§4–§7) into small, reviewable, collision-free subtasks.
Two independent strands (**backend** in C#, **extension** in TS) start in parallel.
Tests are part of **every** subtask (TDD red→green→refactor), not a separate task.

### 10.1 Cut invariants (apply to all subtasks)
- **No two concurrently running subtasks write the same file.**
- `Program.cs` is touched **exclusively** in T2.
- `manifest.json`, `package.json`, `build.mjs`, `tsconfig.json`, `.gitignore`,
  `vitest.config.*` and the entire build/scaffolding base are created **exclusively**
  in T3. T4/T5 only add **new** `src/` files, but change no
  scaffolding file.
- The **message/answer contract** (discriminated union request + response shape
  `{ok, verdict?, verdicts?, error?}`) is fully defined in T3 (`lib/messages.ts`),
  so that T4 and T5 can then run in parallel without collisions.
- The **endpoint contract** (§4.3/§4.4 JSON shapes, enum as name) is the
  data boundary between T2 (server) and T4 (worker) — both implement against
  this fixed contract, no file overlap.

### 10.2 Table of subtasks

| ID | Title | Files (new = n, changed = c) | blockedBy | Wave | Core tests (TDD, red first) |
|---|---|---|---|---|---|
| **T1** | Backend helper `RecipeIdFromAddress` | `src/DAOlicious.Web/Import/RecipeImportHelper.cs` (c); `tests/DAOlicious.Web.Tests/RecipeIdFromAddressTests.cs` (n) | – | 1 | `RecipeIdFromAddressTests`: valid URLs → `chefkoch-<digits>` (theory incl. example ID 4432551781096876); non-recipe/digitless URLs → `null`; parity with the Python examples from `test_import_recipes.py`. |
| **T2** | Verdict endpoints + token auth + Program wiring | `src/DAOlicious.Web/Api/VerdictEndpoints.cs` (n); `src/DAOlicious.Web/Api/VerdictContracts.cs` (n); `src/DAOlicious.Web/Api/ApiTokenOptions.cs` (n); `src/DAOlicious.Web/Program.cs` (c); `src/DAOlicious.Web/appsettings.json` (c); `tests/DAOlicious.Web.Tests/DAOlicious.Web.Tests.csproj` (c: `Mvc.Testing`); `tests/DAOlicious.Web.Tests/VerdictEndpointsTests.cs` (n); possibly `tests/.../Fakes/FakeRecipeQuery.cs` + `FakeRecipeImporter.cs` (n) | T1 | `VerdictEndpointsTests` (WebApplicationFactory, fakes): cache hit → `imported:false` & importer call count=0; cache miss→Success → `imported:true` + verdict; import Invalid/Failed → 400/502 + error body; invalid URL → 400, importer not called; missing/wrong `X-DAO-Token` → 401 (both routes); `verdicts/batch` mixed IDs → only known ones in the map & importer **never** called; batch limit (>100 → 400) + invalid ID formats ignored; verdict serialized as string name. |
| **T3** | Extension scaffolding + contracts | `extension/package.json` (n); `extension/tsconfig.json` (n); `extension/build.mjs` (n); `extension/vitest.config.ts` (n); `extension/manifest.json` (n); `extension/src/lib/messages.ts` (n); `extension/src/lib/chefkoch-id.ts` (n); `extension/icons/*` (n, placeholders); `.gitignore` (c: `extension/dist/`, `extension/safari/`); `extension/src/lib/chefkoch-id.test.ts` (n); `extension/src/lib/messages.test.ts` (n) | – | 1 | `chefkoch-id.test.ts`: `extractRecipeId` valid/invalid URLs, parity with C#/Python (same example IDs); `messages.test.ts`: type guards of the discriminated union (recognize verdict/batch, reject foreign shapes). Build smoke: `node build.mjs` produces the `dist/` files. |
| **T4** | Worker (fetcher) + options page | `extension/src/background.ts` (n); `extension/src/lib/api.ts` (n); `extension/src/options.ts` (n); `extension/src/options.html` (n); `extension/src/background.test.ts` (n); possibly `extension/src/lib/api.test.ts` (n) | T3 | `background.test.ts` (mocked `browser.runtime`/`storage`/`fetch`): `verdict` message → POST `/api/recipe-verdict` with `X-DAO-Token`; `batch` message → POST `/api/verdicts/batch`; backend down/timeout → `{ok:false, error:"backend_unreachable"}`; token/URL read fresh from `storage` on every call (no state in the worker). Options: save/load + "Test connection" calls the worker with `ids:[]`. |
| **T5** | Content scripts detail + list + UI building blocks | `extension/src/content-detail.ts` (n); `extension/src/content-list.ts` (n); `extension/src/lib/traffic-light.ts` (n); `extension/src/lib/selectors.ts` (n); `extension/src/styles.css` (n); `extension/src/lib/traffic-light.test.ts` (n); possibly `extension/src/lib/selectors.test.ts` (n) | T3, T4 | `traffic-light.test.ts` (jsdom): Verdict→badge element, `flagSummary` as `title`, `?` badge on error; injection idempotent (marker `data-dao-injected`, no double badge on re-run); `selectors`: fallback chain + graceful no-op (no hit ⇒ no throw). |
| **T6** | Safari packaging + README/dev guide | `extension/README.md` (n); possibly `.gitignore` polishing if not covered in T3 (otherwise none at all); **no** code/scaffolding file | T3, T4, T5 (runnable `dist/`) | No automated test (docs/packaging): manual verification §7.3 steps 1–6 (Chrome unpacked, Firefox `about:debugging`, Safari `xcrun safari-web-extension-converter` → Xcode build). README documents the re-pack step + `host_permissions`/port note. |

> Note on `extension/dist/`: it is not "written" by a subtask,
> but generated by `build.mjs` (T3) and gitignored — not a source of collisions.
> `.gitignore` is edited exclusively in T3 (T6 only creates the README), so there
> is no double writing.

### 10.3 Dependency graph (ASCII)

```
        Backend strand (C#)                 Extension strand (TS)
        ===================                 =====================

            ┌──────┐                            ┌──────┐
            │  T1  │  RecipeIdFromAddress        │  T3  │  scaffolding + contracts
            │Helper│  + unit tests               │Setup │  (messages, chefkoch-id,
            └──┬───┘                             └──┬───┘   manifest, build, gitignore)
               │ blockedBy                          │ blockedBy
               ▼                          ┌─────────┴─────────┐
            ┌──────┐                       ▼                   ▼
            │  T2  │  endpoints+auth    ┌──────┐            (T5 also
            │ API  │  +Program          │  T4  │  worker+     uses T4's
            └──────┘  (Mvc.Testing,     │Worker│  options     answer shape)
                      fakes)            └──┬───┘                  │
                                          │ blockedBy            │
                                          └──────────┬───────────┘
                                                     ▼
                                                  ┌──────┐
                                                  │  T5  │  content scripts
                                                  │ Inj. │  detail+list+UI
                                                  └──┬───┘
                                                     │ blockedBy (+ T2 contract
                                                     ▼  via a runnable backend)
                                                  ┌──────┐
                                                  │  T6  │  Safari + README
                                                  └──────┘
```

Edges: T1→T2 ; T3→T4 ; T3→T5 ; T4→T5 ; (T2,T4,T5)→T6.
T1 and T3 have no precondition and no shared file ⇒ a true parallel start.

### 10.4 Recommended parallel waves (collision-checked)

- **Wave 1 (parallel):** **T1** (backend helper) ‖ **T3** (extension scaffolding)
  - Collision check: T1 ⊂ `Import/` + `tests/`, T3 ⊂ `extension/` + `.gitignore`.
    Disjoint. ✔
- **Wave 2 (parallel):** **T2** (backend endpoints/auth/Program) ‖ **T4** (worker/options)
  - T2 waits for T1 (uses `RecipeIdFromAddress`). T4 waits for T3 (`messages`,
    `api` contract, manifest).
  - Collision check: T2 ⊂ `src/DAOlicious.Web/` + `tests/`, T4 ⊂ `extension/src/`
    (only **new** files `background.ts`, `lib/api.ts`, `options.*`). No
    scaffolding file from T3 is changed. Disjoint. ✔
- **Wave 3:** **T5** (content scripts + UI)
  - Waits for T3 (contracts/selector base) **and** T4 (the worker's answer
    shape). Runs alone, since as the only task of the wave there's no collision.
  - Alternative optimization: `traffic-light.ts`/`selectors.ts` are pure,
    worker-independent DOM building blocks and in fact only depend on T3. Whoever wants to
    parallelize earlier can pull them forward as **T5a** (T3 only) into wave 2 and
    leave only the wiring `content-detail/list.ts` as **T5b** (T3+T4) in wave 3
    — note: T5a and T4 must then not touch a shared file
    (given, since T5a only has `lib/traffic-light.ts`+`lib/selectors.ts`+`styles.css`).
    The default remains the simpler T5-as-a-whole in wave 3.
- **Wave 4:** **T6** (Safari packaging + README)
  - Waits for a runnable `dist/` (T3+T4+T5) and the backend contract (T2).
    Pure docs/packaging, no code collision.

### 10.5 Definition of done per subtask

- **T1 — DoD:** `RecipeIdFromAddressTests` green; the helper mirrors the Python rule
  1:1 (source-generated regex). The reviewer sees: one new static method + one
  test file, no contact with Program.cs/endpoints.
- **T2 — DoD:** all `VerdictEndpointsTests` green (cache hit/miss, auth 401,
  batch no-import, limits, string enum). The reviewer sees: endpoints isolated in
  `Api/`, Program.cs only extended by `MapVerdictApi()` + options binding + `partial class
  Program`; `appsettings.json` only a placeholder (no real secret).
  **Architecture gate:** the batch path provably never calls `ImportAsync`
  (call count assertion) — crawl guarantee structurally proven.
- **T3 — DoD:** `node build.mjs` builds all entry points into `dist/`;
  `chefkoch-id.test.ts` + `messages.test.ts` green; `tsc --noEmit` clean;
  `.gitignore` contains `extension/dist/`. The reviewer sees the complete,
  fixed message/answer contract (single source for T4/T5).
- **T4 — DoD:** `background.test.ts` green (right route per message type,
  token header, backend-down mapping, fresh storage read). The options page loads/
  saves URL+token and "Test connection" returns ok/error. The reviewer sees:
  only new `src/` files, no scaffolding touched.
- **T5 — DoD:** `traffic-light.test.ts` (+ possibly `selectors.test.ts`) green;
  injection idempotent; the detail script shows spinner→traffic light, the list script sets
  traffic lights only for IDs from the worker answer (no import triggered). The reviewer
  sees a graceful no-op for missing selectors.
- **T6 — DoD:** the README describes the build (`node build.mjs`), Chrome unpacked load,
  Firefox temporary add-on, Safari converter+Xcode re-pack and the
  `host_permissions`/port pitfall. Manual verification §7.3 1–6 run through once
  and ticked off. The reviewer sees only docs changes.

### 10.6 Summary
6 subtasks in 4 waves. Wave 1: T1 ‖ T3 — wave 2: T2 ‖ T4 — wave 3: T5 —
wave 4: T6. Maximum degree of parallelism 2 (two strands separated by language/folder);
all waves collision-free (no file written jointly within a wave).
