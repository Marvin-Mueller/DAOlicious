# DAOlicious browser extension

A cross-platform browser extension (Chromium, Firefox, Safari) that shows a
tolerability traffic light (green/yellow/red) for your household (intolerances, allergens
and diets from the people in the app)
on [chefkoch.de](https://www.chefkoch.de) and on the Swiss portals Fooby, Betty Bossi,
Swissmilk, Migusto and GuteKüche, right next to the recipe title.

## What the extension does

- **Other portals** (`fooby.ch`, `bettybossi.ch`, `swissmilk.ch`, `migusto.migros.ch`,
  `gutekueche.ch`): every page that publishes a schema.org/Recipe (JSON-LD) gets the same
  traffic light next to its first heading; category and search pages publish none and stay
  untouched. The backend finds the recipe by the same `web-<hash>` ID the ingest stores
  (`WebRecipeId`, parity fixture `ingest/tests/fixtures/web_recipe_ids.json`); an unknown
  recipe is imported once, respecting the portal's robots.txt. On every page of these
  portals (lists, overviews, search, "more recipes" blocks) the cards of recipes that are
  already imported get a traffic light too: the extension sends the page's same-site
  links (not navigation or the page's header and footer; at most 300, in batches of 100) and the
  backend answers only for known recipes. Unknown recipes stay without a traffic light,
  **no** import is triggered.
- **Your own sites** (options page → „Eigene Rezeptseiten“): add any other recipe site;
  the browser asks once for access to exactly that site with its subdomains
  (`https://*.example.org/*`, `optional_host_permissions`), and
  the background worker registers the same detail-page script there
  (`scripting.registerContentScripts`, `src/lib/own-sites-sync.ts`). Pages that publish a
  schema.org/Recipe get the traffic light like on the built-in portals. Whether a site's
  terms of use allow this is your call; the server import still respects its robots.txt.
  Removing a site unregisters the script and gives the access back. If you revoke the
  access in the browser's own settings, the traffic light disappears there too.
- **Recipe detail pages** (`/rezepte/<id>/...`): the extension injects a traffic light
  next to the title. On the first visit to a recipe that isn't known yet, a one-time
  ingest is triggered automatically (scrape → parse → score → persist); after that it's a
  pure DB lookup. A spinner is visible during the ingest.
- **Search result and list pages** (`/rs/...`, `/rezepte/kategorien/...`, `/`):
  recipes that are already imported get a traffic light on their card. Unknown recipes
  stay without a traffic light — **no** automatic import is triggered.

**Architecture principle:** the extension sends nothing but the recipe URL to the
backend (default: the online app https://daolicious.fly.dev, alternatively the local
backend). All assessment logic and in particular the SIGHI histamine list stay
entirely server-side. No full crawl, no client-side assessment, no
store distribution.

---

## Prerequisites

- **Node.js** >= 18 (LTS) to build the extension
- A reachable backend:
  - **Online app** (default): https://daolicious.fly.dev, you need your personal
    token from the app (Settings → your person → „Zugang“ → „Browser-Erweiterung“).
  - **or local**: `DAOlicious.Web` with the .NET SDK, see below.

---

## Backend

### Online app (default)

Create your personal token in the app under Settings → your person → „Zugang“ → „Browser-Erweiterung“
(`dao_…`, shown once) and enter it on the extension's options page.

Note: the online app sleeps when idle (Fly.io). The first request can take a
few seconds until the machine is awake.

### Local backend (optional)

The local backend expects a shared secret in the config key `Daolicious:Api:Token`,
set in the user secrets (do not commit it in `appsettings.json`):

```bash
cd src/DAOlicious.Web
dotnet user-secrets set "Daolicious:Api:Token" "<your-secret>"
dotnet run
```

The default port is **`http://localhost:5241`** (http profile from `launchSettings.json`).
The https profile additionally uses `https://localhost:7061`.

### How the extension signs in

The extension sends the configured token as `X-DAO-Token` with every request: a personal
token for the online app, or the local `Daolicious:Api:Token`.

---

## Building the extension

### Install dependencies

```bash
cd extension
npm install
```

### One-off build

```bash
npm run build
```

The output goes to `extension/dist/` (excluded by `.gitignore`). The folder
contains: `background.js`, `content-detail.js`, `content-list.js`, `content-portal-list.js`, `options.js`,
`options.html`, `manifest.json`, `styles.css` and the icons.

### Build with automatic rebuild (development)

```bash
npm run build:watch
```

Starts esbuild in watch mode (`--watch`). Source changes in `src/` are
rebuilt immediately; then reload the extension in the browser (Chromium: the "Update"
button on the extensions page; Firefox: "Reload" in `about:debugging`).

### Typecheck (without building)

```bash
npm run typecheck
```

Runs `tsc --noEmit`. Finds type errors without writing a bundle.

### Tests

```bash
npm test
```

Runs the Vitest test suite once. For watch mode: `npm run test:watch`.

---

## Loading the extension

### Chromium (Chrome, Edge, Brave)

1. Open `chrome://extensions` (or the corresponding URL in the respective browser)
2. Turn on **Developer mode** at the top right
3. Click **Load unpacked**
4. Select the folder `extension/dist` and confirm

### Firefox

1. Open `about:debugging#/runtime/this-firefox`
2. Click **Load Temporary Add-on**
3. Select any file in `extension/dist/` (e.g. `manifest.json`)

Note: temporarily loaded Firefox extensions are removed when the browser restarts.
For permanent use the extension must be signed (Developer Edition
or Nightly with `xpinstall.signatures.required = false` in `about:config`).

---

## Configuring

After loading, the DAOlicious icon appears in the toolbar. Open the options
page:

- **Chromium:** right-click the icon → "Options", or on the extensions
  page → "Details" → "Extension options"
- **Firefox:** right-click the icon → "Manage Extension" → options

After installation the options page opens automatically as long as no
token has been entered. On the options page:

| Field | Value |
|------|------|
| **Backend-URL** (backend URL) | `https://daolicious.fly.dev` (default). For local: `http://localhost:5241` (quick-pick links below the field) |
| **Token** | Online: your personal token from Settings → your person → „Zugang“. Local: the secret from `dotnet user-secrets` |

After filling in, click **Speichern** (Save), then **Verbindung testen** (Test connection). On success
the message "Verbindung erfolgreich. Backend antwortet." ("Connection successful.
Backend responds.") appears. The options page itself is in German.

A custom backend URL (neither the online app nor localhost) is possible. On
saving, the browser then asks once for permission for that host.

Under **Eigene Rezeptseiten** (own recipe sites) you add further recipe sites: type the
site (e.g. `www.example.org`), click **Hinzufügen** (Add) and allow the access the browser
asks for. Reload a recipe page there to see the traffic light.

---

## Safari (Xcode wrapper)

Safari needs a native app wrapper, which is generated with `xcrun` from the finished
`dist/` folder. The generated folder `extension/safari/` is
gitignored; after every change you have to rebuild and reconvert.

### 1. Rebuild dist/

```bash
cd extension
npm run build
```

### 2. Generate the Safari wrapper

```bash
xcrun safari-web-extension-converter extension/dist \
  --project-location extension/safari \
  --app-name "DAOlicious" \
  --bundle-identifier dev.daolicious.extension
```

If `extension/safari/` already exists, add `--force` or delete the folder
beforehand.

### 3. Open in Xcode

```bash
open extension/safari/DAOlicious/DAOlicious.xcodeproj
```

### 4. Sign locally

In Xcode:

1. Select the project in the left sidebar
2. Tab **Signing & Capabilities**
3. Team: **None** or your own team; important: select **Sign to Run Locally**
4. Make sure no Apple Developer account is required

### 5. Build and run

Press **Run** (Cmd + R) in Xcode. The wrapper app starts on the Mac.

### 6. Enable in Safari

1. Safari → **Settings** → tab **Extensions**
2. Enable DAOlicious in the list (tick the checkbox)
3. If the extension doesn't appear: Safari → **Develop** →
   enable **Allow Unsigned Extensions** (only visible in Safari with
   the Develop menu enabled)

### After changes

```bash
# 1. Rebuild
npm run build

# 2. Delete the safari/ folder and run the converter again (or --force)
rm -rf extension/safari
xcrun safari-web-extension-converter extension/dist \
  --project-location extension/safari \
  --app-name "DAOlicious" \
  --bundle-identifier dev.daolicious.extension

# 3. Rebuild in Xcode (Cmd + R)
```

---

## Usage

After loading and configuring:

- **Detail page** (`chefkoch.de/rezepte/<id>/...`): next to the recipe title a
  spinner appears while the backend assesses the recipe (importing it if needed). Then
  the traffic light (green/yellow/red) is shown. A tooltip or hint text shows the
  reasoning (e.g. "Tomate (Histamin)").
- **List pages / search results**: only recipes already in the recipe DB
  get a traffic light. New recipes stay unmarked.

---

## Troubleshooting

### Backend not reachable

- Online app: is https://daolicious.fly.dev reachable in the browser? On the first
  request after a pause, wait a few seconds (cold start).
- Local: is `dotnet run` still running? No timeout/crash?
- Is the backend URL on the options page correct? Permanently allowed are
  `https://daolicious.fly.dev`, `http://localhost:5241` and `https://localhost:7061`.
  For other hosts, the permission requested on saving must be granted.
- Safari: allow access to `daolicious.fly.dev` or `localhost` under Settings →
  Extensions → DAOlicious → Websites.

### 401 Unauthorized

- Token entered and saved on the options page?
- Online app: is the token still active (Settings → your person → „Zugang“ → „Browser-Erweiterung“)? A renewed token replaces the old one.
- Local: does the token match the value from `dotnet user-secrets` (`Daolicious:Api:Token`)?
- Click "Verbindung testen" (Test connection) on the options page — the test sends an empty
  batch request and shows the exact error message.

### No traffic light on the recipe page

- Is the content script loaded for the matching URL? `*://www.chefkoch.de/rezepte/*`
  (except categories/search) and the portal hosts in `manifest.json` trigger the detail
  page script. On a portal, the page must publish a schema.org/Recipe as JSON-LD
  (`extension/src/lib/recipe-page.ts`).
- On an own site: is it still listed on the options page, and is the access still allowed
  in the browser's extension settings? Without the access the script is unregistered.
- Open the browser console (F12) on the Chefkoch page: error messages from the
  content script appear there.
- Has the DOM selector for the recipe title changed? Chefkoch occasionally changes
  its HTML structure. Selectors live in `extension/src/lib/selectors.ts`.

### Safari: extension doesn't appear

- Was the app actually started after building (Cmd + R in Xcode)?
- Safari → Settings → Extensions: checkbox ticked?
- If no unsigned extension appears: Safari → Develop →
  enable "Allow Unsigned Extensions" (enable the Develop menu under Safari →
  Settings → Advanced → "Show features for web developers").

### Safari: changes have no effect

`dist/` and `extension/safari/` are generated artifacts. After every source change:
`npm run build` → `xcrun safari-web-extension-converter` → rebuild/restart in Xcode.
