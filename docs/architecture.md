# Architecture

One page to get started. Domain rules: `CLAUDE.md`. Decisions and their
reasons: [`docs/adr/`](adr/README.md). Product picture: [`docs/product/feature-map.md`](product/feature-map.md).

## Basic split

**Ingest is expensive and offline, runtime is cheap and read-only** ([ADR 0001](adr/0001-ingest-and-runtime.md)).

```
                 INGEST (once per recipe)                           RUNTIME (every request)
 ┌─────────────────────────────────────────────────────┐   ┌──────────────────────────────────┐
 │ Python  ingest/daolicious_ingest                    │   │ C#  DAOlicious.Web (Blazor SSR)  │
 │  scrape_web/chefkoch → parse_ingredients →          │   │   pages, verdict API, /healthz   │
 │  structural_role (+ llm_role for borderline) →      │   │        │                         │
 │  cooking_context → score_bridge ──┐                 │   │        ▼                         │
 │                                   ▼                 │   │ C#  DAOlicious.Data              │
 │  C#  DAOlicious.Ingest.Cli (RecipeScorer,           │   │   SqliteRecipeQuery (read-only)  │
 │      Knowledge: SIGHI, lactose, traits, substitutes)│   │   VerdictRule per profile        │
 │                                   │                 │   └────────────────┬─────────────────┘
 │  write_db ◄───────────────────────┘                 │                    │
 └──────────────────────────┬──────────────────────────┘                    │
                            ▼                                               │
                 SQLite  data/recipes.db  ◄─────────────────────────────────┘
                 (+ recipe-images/, profiles.json, groups.json, shopping-list.json, meal-plan.json, markets.json, recipe-extras.json, accounts.json, llm-role-cache.sqlite)
```

Import from the app (`/import`, extension) starts the Python ingest as a
background job (`ImportJobWorker` → `PythonRecipeImporter`), one at a time.
The app loads nearby markets the same way at the push of a button via the ingest
(`PythonMarketLoader` → `daolicious_ingest.markets`, OpenStreetMap, [ADR 0014](adr/0014-markets-from-openstreetmap.md)).

## Projects and allowed dependencies

| Project | Job | may use |
|---|---|---|
| `DAOlicious.Domain` | model, `RecipeScorer`, `VerdictRule`; pure, without I/O | nothing |
| `DAOlicious.Knowledge` | load the knowledge base (SIGHI cache, lactose, traits/allergens, substitutes; ADR 0007) | Domain |
| `DAOlicious.Ingest.Cli` | rating in the ingest (JSON in/out) | Domain, Knowledge |
| `DAOlicious.Data` | SQLite read path, verdict per profile at runtime, search (ADR 0012) | Domain |
| `DAOlicious.Web` | UI, API, import jobs, profiles, accounts (`Accounts/`, ASP.NET Core Identity with passkeys, ADR 0015), operations (`/ops`, ADR 0009) | Domain, Data |
| `ingest/` (Python) | scraping, parsing, roles, writing the DB | Ingest.Cli as a process |
| `extension/` (TS) | traffic light on chefkoch.de | verdict API |

These rules are checked by `tests/DAOlicious.Architecture.Tests` (layers) and
`scripts/guardrails.sh` (file size) in every CI run ([ADR 0005](adr/0005-automated-architecture-rules.md)).

## Data contract

The SQLite DB is the boundary between Python (writes) and C# (reads). Schema in
`ingest/daolicious_ingest/write_db.py`, reading in `src/DAOlicious.Data/SqliteRecipeQuery.cs`,
version of the flags in `flags_version`, fingerprint of the rating rules in `rules_stamp`
(after updates the ingest re-rates outdated rows at startup, [ADR 0019](adr/0019-re-rating-after-updates.md)).
Change them only together: skill
`.claude/skills/change-schema`. The only exception: the runtime deletes rows permanently
(`SqliteRecipeCommands`, after 7 days in the trash, ADR 0013).

## Languages

All visible texts are in `src/DAOlicious.Web/Locales/<language>.json` (de, en,
es, de-CH, gsw-zh, gsw-be) and are read via `Texts` (`@T["Key"]`); the
language comes from the cookie `dao-lang` or the browser ([ADR 0008](adr/0008-multilingual-ui.md)).
A CI test checks for missing keys and hard-coded texts.
The ingest translates recipe contents and knowledge base names (Claude or `names.json`) and
stores them (`recipe_translations`, `display_names` in `flags_json`); `ContentLanguage`
only selects at runtime.

## Access

Every page sits behind `SitePasswordMiddleware`: a passkey sign-in (cookie `dao-auth`,
Identity with an own store on `accounts.json`, [ADR 0015](adr/0015-accounts-with-passkeys.md)).
The site password (Basic auth, secret `SITE_PASSWORD`) only opens `/ops/*` for machines
(ops check, deploy, backups). Endpoints marked `AllowAnonymous` (sign-in, invitation links,
passkey steps, static files) and `/api` (`X-DAO-Token`), `/healthz`, `/teilen/…` stay open;
they check for themselves.

## Operations

Fly.io, exactly one machine with volume `/data` ([ADR 0003](adr/0003-hosting-fly-one-machine.md)),
deploy on every merge to `master`, health check `/healthz`, smoke test.
Release process: `docs/automation/README.md`.

## Platforms

Web app first, installable on the phone as a PWA; native apps only on concrete
need via .NET MAUI Blazor Hybrid ([ADR 0004](adr/0004-platform-strategy.md)).
