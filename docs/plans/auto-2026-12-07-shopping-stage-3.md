# Plan: shopping list stage 3, favorite markets

Status: implemented · Date: 2026-12-07 · Origin: automated (Marvin's wish #2,
stage 3 from `docs/plans/shopping-list.md`) · stacked on stage 2 (#74)

## Problem and benefit

When shopping, you want to know which market nearby is open right now and how to
get there. Retailers have no interface; OpenStreetMap knows the branches including
opening hours. The favorite markets appear directly on the shopping list.

## Alternatives considered

- Map with Leaflet and OSM tiles (original plan): rejected, see ADR 0014
  (IP sent to third parties on every view, new dependency). Instead a „Weg“ ("Route") link
  into the phone's maps app.
- Overpass at runtime: breaks ADR 0001.
- Location by postal code: needs a geocoding service, OSM data for it is inconsistent.
- Loading markets in the background (a job like import): more building blocks; an Overpass
  query takes seconds, so it runs in the form post with a 45 s time limit.

## Design

- Ingest `ingest/daolicious_ingest/markets.py`: rounds the location (2 decimals), asks
  Overpass for `shop=supermarket|convenience` with the brand/name of the chains (Migros,
  Coop, Denner, Aldi, Lidl, Volg, Spar, Edeka, REWE) within 3 km (max. 10 km),
  removes duplicates, sorts by distance, at most 60, writes `markets.json`
  atomically. Exit 2 for an invalid location, 3 for a network error (the file then stays unchanged).
- Web: `MarketStore` (reads `markets.json`, favorites in `market-favourites.json`),
  `PythonMarketLoader` (starts the module without a shell, time limit, errors to the log),
  `MarketEndpoints` (`/einkauf/maerkte/laden`, `/einkauf/maerkte/favorit`).
- UI: page `/einkauf/maerkte` (load, your markets, nearby, attribution);
  `MarketRow` (name, address, distance, opening hours, „Weg“, heart). On `/einkauf`
  the section „Deine Märkte“ ("Your markets") with a link „Märkte wählen“ ("Choose markets").
- JS (`app.js`): forms with `data-geolocate` fetch the location before submitting
  (rounded to 2 decimals); without permission an understandable message at the button.
- Backup: `markets.json` and `market-favourites.json` in the package and in `restore-data.sh`.

## Architecture

Network only in the ingest module, at the push of a button like an import (ADR 0001, ADR 0014).
The runtime reads files next to the DB like `shopping-list.json`. No new project, no
new dependency, no schema change.

## Test strategy

- Python `tests/test_markets.py`: rounding, query, parsing (chains, duplicates, sorting,
  `center` for ways), writing the file with the rounded location, network error.
- C# `MarketTests.cs`: store (missing/broken, favorites only for known IDs),
  invariant arguments, integration (empty page, loading with a fake loader, favorite on the
  shopping list, invalid location, load error, antiforgery).
- Phone screenshots light/dark; location flow with Playwright geolocation.

## Risks

- Overpass is a free service without guarantees; on an outage an error message, old data stays.
- OSM data can be incomplete (missing address/opening hours): fields are omitted.
- Opening hours in OSM format, not translated.

## Acceptance criteria

- „Märkte in der Nähe laden“ ("Load markets nearby") asks for the location and then shows
  markets by distance.
- A heart marks a market; it appears on the shopping list under „Deine Märkte“.
- „Weg“ opens the maps app with the market as the destination.
- Without a location or on an outage: an understandable message, no raw errors.

## Out of scope

- "Open now" (parser for `opening_hours`), map in the app, choosing your own chains,
  stage 4 (hints per chain).
