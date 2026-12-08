# Third-party material

DAOlicious's own code is licensed under the AGPL-3.0 (`LICENSE`). It does not
apply to the following third-party material; the stated terms apply there.

| What | Where | License |
|---|---|---|
| Font Fraunces (© The Fraunces Project Authors) | `src/DAOlicious.Web/wwwroot/fonts/fraunces-*` | SIL Open Font License 1.1, see `OFL-Fraunces.txt` alongside |
| Font Hanken Grotesk (© The Hanken Grotesk Project Authors) | `src/DAOlicious.Web/wwwroot/fonts/hankengrotesk-*` | SIL Open Font License 1.1, see `OFL-HankenGrotesk.txt` alongside |
| Histamine rating of individual ingredients from the food list of SIGHI (Swiss Interest Group Histamine Intolerance) | `data/sighi-demo.json` (13 entries for the demo recipes) | Excerpt for demo and tests. The full list is not part of this repo (ADR 0016) and is not under an open license. |
| Food photos in the README screenshots and social preview (Wikimedia Commons) | `docs/assets/screenshots.png`, `docs/assets/social-preview.png` | CC0 1.0, authors listed in `docs/assets/README.md` |
| Nutrient values per 100 g from the Bundeslebensmittelschlüssel (BLS), version 4.0. Source: Max Rubner-Institut (2025): Bundeslebensmittelschlüssel (BLS), Version 4.0 — Deutsche Nährstoffdatenbank. Karlsruhe. DOI: [10.25826/Data20251217-134202-0](https://doi.org/10.25826/Data20251217-134202-0) | `data/nutrition-cache.json`, provided by the private data repo at deploy time (not in this repo); 8 of the 138 components, values below detection and traces counted as 0 | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |
| Supermarket branch data (© OpenStreetMap contributors) | loaded at runtime via Overpass, not in the repo | ODbL 1.0, attribution in the app (ADR 0014) |
| Leaflet 1.9.4 (© Volodymyr Agafonkin, CloudMade) | `src/DAOlicious.Web/wwwroot/lib/leaflet/` | BSD 2-Clause, see `LICENSE.txt` alongside |
| Map tiles (© OpenStreetMap contributors) | loaded by the browser from tile.openstreetmap.org on the markets page, not in the repo | ODbL 1.0 data, attribution on the map (ADR 0020) |

NuGet, npm and PyPI dependencies are fetched at build time and are under their
own licenses (see the respective package information).

The recipes under `ingest/sample_recipes/` and the test fixtures were written for
this project. Recipes that users import from portals end up only in their own
database and never in the repo.
