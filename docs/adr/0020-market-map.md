# 0020. Market map with Leaflet and OpenStreetMap tiles

- Status: accepted
- Date: 2026-12-07
- Amends: [0014](0014-markets-from-openstreetmap.md), point 4 ("No map in the app")

## Context
ADR 0014 loaded supermarkets only around the person's own location (3 km) and left the
map out: tiles would send the IP to the tile server on every view, and Leaflet would be a
new dependency. The maintainer wants to pick markets farther away and on a map, and more chains
(Kaufland and others). A list without a map cannot show "farther away" in a usable way.

## Decision
1. **Map on the markets page only**: Leaflet 1.9.4 is vendored under
   `wwwroot/lib/leaflet` (BSD-2-Clause, no npm build step for the web app) and loaded by
   `js/pages/market-map.js` only when the page has a `[data-market-map]` element. Tiles come
   from `tile.openstreetmap.org` with the required attribution; no other tile service,
   no API key, no account. The page hint says the map loads its tiles from
   openstreetmap.org. Other pages make no request to third parties.
2. **Search this area**: moving the map shows "Search this area". It posts the map
   centre, rounded to two decimals (about 1 km) like the location, and a radius that
   covers the visible map, clamped to 0.5–25 km (`MarketRadius`, same bounds in the
   ingest module). The load stays an ingest step on button press (ADR 0014, points 1–3);
   the runtime still only reads `markets.json`.
3. **Markers from the server**: the page renders the markets as JSON in a data attribute;
   a marker's popup has the favourite switch (it submits the row's existing form) and
   the directions link. Without JavaScript the lists are the page, as before.
4. **Dark mode** inverts the light tiles with a CSS filter (token `--map-tiles-filter`)
   instead of a second tile style from another provider.
5. **More chains**: Kaufland, Penny, Netto, Norma, Globus, Manor, Landi, Alnatura, tegut,
   Billa, Hofer and MPreis join the list; up to 200 markets per search, nearest first.
6. **Distances only from the person**: a map search writes `origin: "map"` and no
   distances (`distanceM: null`); a distance from a map centre would read as a distance
   from the person. Favourites are sorted by name, and their stored copies keep no
   distance (it would read as "from here" long after the search); a favourite shows a
   distance only while it is part of the current search around the person. When more than 200 markets are found the file says
   `truncated` and the list asks to zoom in.
7. **Gentle on Overpass**: the throttle keeps at least 15 s between any two requests; a
   request that comes too soon, or while a load runs, gets "one moment, try again in a
   few seconds" at once instead of waiting inside the request. It reuses a result only for the same search (rounded
   place, radius, origin), and wide searches (> 10 km) give Overpass 45 s instead of 25 s
   per query (run deadline 75 s, web app 85 s). A 25 km query around Zurich took 4.5 s on
   overpass.osm.ch with 960 hits (2026-12-07).
8. **Tap targets**: pins are 44 px Leaflet `divIcon`s around a small dot; "Search this
   area" appears only after the person moves the map (not on a popup's auto-pan or a
   resize). The map view is kept per load (`loadedAt`), so a new load always fits its
   results, and only those (favourites elsewhere stay on the map but do not widen the
   view). The centre is wrapped before it is posted (panning across the date line).

## Consequences
- Opening the markets page sends the IP to the OSM tile servers (only there). That is the
  price of the map; the OSM tile usage policy allows this light, attributed use.
- 150 KB of Leaflet are loaded on the markets page only; updates of Leaflet are manual.
- A wide search (25 km in a city) can hit the 200-market cap; zooming in narrows it.

## Rejected alternatives
- Commercial map services (Mapbox, Google, MapTiler): accounts, keys, costs.
- Map without tiles (markers on a blank canvas): no orientation.
- A tile proxy on our own server: hides the IP, but costs traffic on the single Fly
  machine and breaks the tile policy's caching expectations.
