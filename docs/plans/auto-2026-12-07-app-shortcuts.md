# App icon shortcuts

Status: built · Date: 2026-12-07 · Origin: automatic (backlog `app-shortcuts`)

## Problem and benefit

The installed app always opens on the recipe list. Shopping in the store or planning the week
needs two taps more every time. Android and desktop browsers (Chrome, Edge) show the
`shortcuts` of a web app manifest on a long press or right click of the app icon: one tap
straight into the shopping list, the week plan or the import.

## Alternatives considered

- **Static `shortcuts` in `wwwroot/manifest.webmanifest`**: simplest, but the names would be
  hard-wired German; the UI texts belong in the locale files (ADR 0008). Rejected.
- **One static manifest per language** (`manifest.de.webmanifest` …) with the `<link>` in
  `App.razor` picking one: five copies of the install data that drift apart. Rejected.
- **Recipes as a shortcut** (named in the backlog entry): the recipe list is already the
  start page, so the third shortcut is the week plan instead.

## Design

- `src/DAOlicious.Web/Pwa/AppManifest.cs` builds the manifest (same install data as the old
  static file) plus `shortcuts` from the page titles `Shopping.Title`, `Plan.Title`,
  `Import.Title` in the request's UI language (`LanguagePreference.Resolve`: cookie, then
  Accept-Language). `lang` follows the UI language. The JSON is cached per language.
- `GET /manifest.webmanifest` is a minimal-API endpoint, `AllowAnonymous` (browsers fetch the
  manifest while installing; it holds no data, as before via `IsInstallAsset`),
  `Cache-Control: no-cache` and `Vary: Cookie, Accept-Language`.
- The static file is removed (it would collide with the endpoint in `MapStaticAssets`).
- No new texts: the shortcuts reuse the page titles, so all languages are covered.

## Architecture

Web project only, runtime path: string assembly from the locale catalog, no DB, no network.
Fits `docs/architecture.md` (UI concerns in `DAOlicious.Web`).

## Test strategy

`AppManifestTests`: names and `lang` per language (cookie and Accept-Language), install data
unchanged (id, display, icons, share target), every shortcut URL answers 200, no raw keys
in any language. Existing `SitePasswordMiddlewareTests` keep the manifest open.

## Risks

- Browsers cache the manifest; a language switch reaches the shortcuts at the next manifest
  update (the browser decides when). Acceptable.
- iOS ignores `shortcuts`; nothing changes there.

## Acceptance criteria

- Installed app on Android: long press on the icon shows "Einkaufsliste", "Wochenplan",
  "Rezept importieren" (in the chosen language) and each opens its page.
- Install and share target keep working.

## Out of scope

Shortcut icons of their own per target (the app icon is used for all three).
