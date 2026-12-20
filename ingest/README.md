# Ingest pipeline

The Python half of DAOlicious: it reads recipes once, works out what each ingredient line
is and what role it plays in the dish, has the C# rules rate it, and writes the result into
`recipes.db`. The web app only reads that database ("ingest is expensive and offline,
runtime is cheap and read-only", [ADR 0001](../docs/adr/0001-ingest-and-runtime.md)).

Per recipe ([`pipeline.py`](daolicious_ingest/pipeline.py)): scrape (schema.org/Recipe
JSON-LD via `recipe-scrapers`) → parse ingredient lines → structural role (heuristics,
Claude only for borderline cases, cached) → score through `DAOlicious.Ingest.Cli`
(`score_bridge.py`, the same C# rules as the app) → write the row (`write_db.py`).

## Run it

Python 3.12+ and a built solution (`dotnet build`, the scorer runs as a process).

```bash
cd ingest
python3 -m venv .venv && .venv/bin/pip install -e ".[dev]"

# Demo database from sample_recipes/ (no network, no API key)
.venv/bin/python seed_demo.py                 # writes ../data/recipes.db
.venv/bin/python seed_demo.py --db /tmp/x.db  # or anywhere else

# Import recipes by URL (rate-limited, respects robots.txt)
.venv/bin/python -m daolicious_ingest.import_recipes --db ../data/recipes.db <url> [<url> …]
.venv/bin/python -m daolicious_ingest.import_recipes --db ../data/recipes.db --refresh-all
```

The web app starts the same modules itself for imports from `/import`, the browser
extension and the re-rating after an update (`rerate.py`). Without `ANTHROPIC_API_KEY`
everything still works: borderline roles fall back to the heuristics, nothing is
translated and photo or text drafts are off.

## Checks

```bash
scripts/check.sh python    # from the repo root: ruff, ruff format, mypy, pytest
```

Tests live in `tests/`, with sample pages and recipes in `tests/fixtures/`.

## More

- [Architecture](../docs/architecture.md): what runs in the ingest and what at runtime
- [Data contract](../docs/data-contract.md): the `recipes.db` schema between Python and C#
  (changing it: skill `.claude/skills/change-schema`)
- [Knowledge base sources](../docs/knowledge-base/sources.md) and the skill
  `.claude/skills/maintain-knowledge-base` for ingredient data
- [Hosting](../docs/hosting.md): API key and limits for imports on the server
