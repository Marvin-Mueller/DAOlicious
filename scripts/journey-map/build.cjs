#!/usr/bin/env node
// Draws the culinary journey's world map (docs/features/journey.md) from Natural Earth's
// 1:110m countries (public domain, npm package world-atlas) into
// src/DAOlicious.Web/Journey/world-map.json: one path for the countries without a dish and one per country of
// ingest/daolicious_ingest/journey.json. Run it again when a country is added:
//   dir=$(mktemp -d) && npm i --prefix "$dir" world-atlas@2 topojson-client@3 d3-geo@3 i18n-iso-countries@7
//   NODE_PATH="$dir/node_modules" node scripts/journey-map/build.cjs
const fs = require("node:fs");
const path = require("node:path");

const WIDTH = 1000;
const HEIGHT = 460;
/** Countries smaller than this many square units get a dot, or nobody would see them. */
const SMALL = 90;

(async () => {
  const { geoNaturalEarth1, geoPath } = await import(require.resolve("d3-geo"));
  const { feature, merge } = require("topojson-client");
  const iso = require("i18n-iso-countries");
  const world = require("world-atlas/countries-110m.json");
  const root = path.join(__dirname, "..", "..");
  const recipes = JSON.parse(fs.readFileSync(path.join(root, "ingest/daolicious_ingest/journey.json"), "utf8")).recipes;

  const shapes = world.objects.countries.geometries.filter((g) => g.id !== "010");
  const all = merge(world, shapes);
  const stops = new Set(recipes.map(({ country }) => iso.alpha2ToNumeric(country.toUpperCase())));
  const rest = merge(world, shapes.filter((g) => !stops.has(g.id)));
  const projection = geoNaturalEarth1().rotate([-11, 0]).fitExtent([[4, 4], [WIDTH - 4, HEIGHT - 4]], all);
  const draw = geoPath(projection).digits(0);

  const countries = Object.fromEntries(
    recipes.map(({ country, region }) => {
      const shape = shapes.find((g) => g.id === iso.alpha2ToNumeric(country.toUpperCase()));
      if (!shape) throw new Error(`No shape for ${country}`);
      const area = feature(world, shape);
      const [x, y] = draw.centroid(area).map(Math.round);
      return [country, { region, path: draw(area), ...(draw.area(area) < SMALL ? { dot: [x, y] } : {}) }];
    }),
  );
  const out = { source: "Natural Earth 1:110m, public domain", width: WIDTH, height: HEIGHT, rest: draw(rest), countries };
  fs.writeFileSync(path.join(root, "src/DAOlicious.Web/Journey/world-map.json"), `${JSON.stringify(out, null, 1)}\n`);
})();
