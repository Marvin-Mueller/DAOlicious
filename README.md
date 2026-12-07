<p align="center">
  <img src="docs/assets/logo.png" width="80" height="80" alt="DAOlicious logo">
</p>

<h1 align="center">DAOlicious</h1>

<p align="center">
  <strong>Recipes rated for histamine and lactose intolerance, per person, with clear substitutions.</strong>
</p>

<p align="center">
  <a href="https://github.com/Marvin-Mueller/DAOlicious/actions/workflows/ci.yml"><img src="https://github.com/Marvin-Mueller/DAOlicious/actions/workflows/ci.yml/badge.svg?branch=master" alt="CI"></a>
  <a href="https://github.com/Marvin-Mueller/DAOlicious/actions/workflows/deploy.yml"><img src="https://github.com/Marvin-Mueller/DAOlicious/actions/workflows/deploy.yml/badge.svg?branch=master" alt="Deploy"></a>
  <a href="LICENSE"><img src="https://img.shields.io/github/license/Marvin-Mueller/DAOlicious?color=2F6B4A" alt="License: AGPL-3.0"></a>
  <img src="https://img.shields.io/badge/.NET-11-512BD4?logo=dotnet&logoColor=white" alt=".NET 11">
  <img src="https://img.shields.io/badge/Python-3.12%2B-3776AB?logo=python&logoColor=white" alt="Python 3.12+">
</p>

<p align="center">
  <img src="docs/assets/screenshots.jpg" alt="DAOlicious on the phone: recipe list and recipe page, light and dark" width="100%">
</p>

DAOlicious is a recipe app for households where people live with **histamine
intolerance**, **lactose intolerance**, allergies or diets. You import recipes from
the web, and every recipe gets a traffic light for exactly the people you cook for
today, together with the reason and what to swap.

The name comes from **DAO** (diamine oxidase), the enzyme that breaks down histamine
and that is often lacking in histamine intolerance.

## Features

- **Traffic light per person.** 🟢 *Suits* as written, 🟡 *With changes* using clearly
  marked substitutes, 🔴 *Doesn't suit* when a load-bearing ingredient is the problem
  (tomato in shakshuka) and cannot sensibly be replaced.
- **Every verdict explains itself.** Each problematic ingredient is listed with the
  reason and a substitute ("Cream → lactose-free cream: whips and works in sauces the
  same way"). No black box.
- **Load and role are separate.** How problematic an ingredient is (its intrinsic load)
  and how much the dish depends on it (its structural role in the recipe) are two
  independent axes. A high load that can be swapped is yellow, not red.
- **Cooking for.** Profiles with their own intolerances, diets (vegetarian, vegan,
  pescatarian) and the 14 EU allergens. Pick who is eating today, add a guest in one
  tap, and the list shows the strictest verdict for everyone at the table.
- **Import from anywhere.** Any recipe page with schema.org markup, a photo or PDF of a
  printed or handwritten recipe, pasted text, Instagram/TikTok captions, the share
  sheet on the phone, and a browser extension for chefkoch.de.
- **Shopping list** that follows "Cooking for", lists the substitute instead of the
  original, can be sent to Bring! and shows nearby markets (OpenStreetMap).
- **Your collection.** Search while typing, filters, categories, favourites, notes,
  your own photos and videos, editing with re-rating.
- **Made for the phone.** Installable PWA, light and dark mode, multilingual UI
  (English, German, Spanish, Swiss German variants).

> **No medical advice.** "Suits" means tolerable according to the underlying food
> lists. Individual thresholds differ: test what works for you.

## How it works

**Ingest is expensive and offline. Runtime is cheap and read-only.**

```
 recipe URL / photo / text
          │
          ▼
 INGEST (Python + C#, once per recipe)            RUNTIME (C#, every request)
 scrape → parse ingredients → structural role  →  SQLite  →  compare flags with the
 → score against the knowledge base → flags                  people at the table → verdict
```

The ingest pipeline does the heavy lifting once per recipe: it reads schema.org/Recipe
data, parses ingredient lines, decides which ingredients carry the dish (heuristics,
and an LLM only for borderline cases) and stores every potentially problematic
ingredient as a flag with its load, role and substitute. At runtime the web app only
compares these flags with each person's settings: no network, no LLM, deterministic.

| Part | Location | Technology |
|---|---|---|
| Domain, knowledge base, rating rules | `src/DAOlicious.Domain`, `src/DAOlicious.Knowledge` | C# / .NET 11, pure and unit-tested |
| Web app and verdict API | `src/DAOlicious.Web`, `src/DAOlicious.Data` | Blazor SSR, SQLite |
| Ingest pipeline | `ingest/` | Python 3.12+, `recipe-scrapers` |
| Browser extension for chefkoch.de | `extension/` | TypeScript (Chromium, Firefox, Safari) |

More: [architecture overview](docs/architecture.md),
[architecture decision records](docs/adr/README.md),
[design system](docs/design/README.md),
[feature map](docs/product/feature-map.md),
[what's new](CHANGELOG.md).

## Quick start

Requirements: [.NET 11 SDK](https://dotnet.microsoft.com/download), Python 3.12+,
Node.js 22+ (only for the extension).

```bash
git clone https://github.com/Marvin-Mueller/DAOlicious.git
cd DAOlicious

# Ingest: set up and create a demo database with a few sample recipes
cd ingest && python3 -m venv .venv && .venv/bin/pip install -e ".[dev]"
.venv/bin/python seed_demo.py           # writes data/recipes.db
cd ..

# Web app on http://localhost:5241
ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/DAOlicious.Web --urls http://localhost:5241
```

Without a password configured, the local app runs without a login.

Run all checks the way CI does:

```bash
scripts/check.sh                 # everything
scripts/check.sh dotnet python   # or only some parts: dotnet, python, extension, guardrails
```

### About the histamine data

Histamine ratings are based on the food list of the Swiss Interest Group Histamine
Intolerance (SIGHI). That list is not openly licensed, so this repository only contains
a small excerpt for the demo recipes and tests (`data/sighi-demo.json`). The full list
lives in a private data repository ([ADR 0016](docs/adr/0016-public-code-private-data.md)).
Ingredients that are not in your data are treated as unknown.

## Hosting

There is **no public demo**. The instance at https://daolicious.fly.dev is a private,
password-protected installation that is deployed on every merge to `master`. How it is
hosted on a single Fly.io machine, and how to run your own:
[docs/hosting.md](docs/hosting.md).

## How this project is developed

Most changes are planned, built, reviewed and merged by AI agents under fixed
guardrails (cost caps, protected files, mandatory CI and review), with Marvin setting
direction. Details: [docs/automation](docs/automation/README.md).

## Contributing

Bug reports and ideas are welcome as [issues](https://github.com/Marvin-Mueller/DAOlicious/issues/new/choose).
Pull requests are limited to maintainers, because AI agents build and review most
changes; see [CONTRIBUTING.md](CONTRIBUTING.md). Report security issues privately as
described in [SECURITY.md](SECURITY.md). This
project follows a [code of conduct](CODE_OF_CONDUCT.md).

## License

Code under the [GNU AGPL-3.0](LICENSE). Fonts and the SIGHI demo excerpt have their own
terms, see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
