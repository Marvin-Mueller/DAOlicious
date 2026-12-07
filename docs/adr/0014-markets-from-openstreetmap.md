# 0014. Favourite markets from OpenStreetMap, without a map in the app

- Status: accepted
- Date: 2026-12-07

## Context
Stage 3 of the shopping list (`docs/plans/shopping-list.md`): favourite markets with
opening hours and directions. No retailer has a public API; OpenStreetMap knows the
branches (Overpass, ODbL). The plan foresaw a map with Leaflet and OSM tiles for this.
At the same time the following apply: runtime without network (ADR 0001), no data to third
parties, no heavy new dependency without need.

## Decision
1. **Loading is ingest**: `daolicious_ingest.markets` asks Overpass once for
   supermarkets of well-known chains (Migros, Coop, Denner, Aldi, Lidl, Volg, Spar, Edeka,
   REWE) within 3 km and writes `markets.json` next to the DB. The app starts the
   module only at the push of a button ("Load nearby markets"), like an import.
2. **Sparing with location**: the browser rounds the location to two decimal places
   (about 1 km), the module rounds again. Only this point goes to Overpass, with a
   recognizable user agent; the page says so before loading.
3. **The runtime only reads**: `MarketStore` reads `markets.json`; favourite markets are stored as
   OSM IDs in `market-favourites.json`. Both are in the backup.
4. **No map in the app** (superseded by [ADR 0020](0020-market-map.md), 2026-12-07): instead of Leaflet and tiles (every page view would give the
   IP to the tile server) there is a "Directions" link per market that opens the phone's
   map app. Third parties only see what you tap.
5. Attribution "© OpenStreetMap contributors" with a link on every page with market data.

## Consequences
- No new dependency (Python standard library, no JS package), no cost, no account.
- Opening hours appear in the OSM format ("Mo-Sa 08:00-20:00"); "open now" would need
  a parser and is a later idea.
- The data gets outdated until someone reloads; the load date is in the file.
- If Overpass fails, the page shows an understandable error; saved markets remain.
- Amendment 2026-12-07: the main instance overpass-api.de is often "at capacity" (HTTP
  502/504/406, or HTTP 200 with an error page) and made loading fail in production. The
  module now tries several public instances in order (the Swiss instance overpass.osm.ch
  first for a location in Switzerland, then overpass-api.de, maps.mail.ru,
  overpass.private.coffee, overpass.kumi.systems), skips any that errors, times out or
  answers incompletely, and stops after 60 s. The same rounded point goes to each
  instance tried. A failed load can be retried after 10 s instead of 1 minute.

## Rejected alternatives
- Leaflet with OSM tiles: privacy (IP on every request), new dependency, and the
  tile usage policy asks for restraint; the added value over the directions link is small.
- Overpass at runtime on every page view: violates ADR 0001.
- Searching a place by postcode: needs a second service (geocoding) and is
  inconsistent in OSM.
