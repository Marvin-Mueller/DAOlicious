# DAOlicious

Assesses and filters recipes by whether they are tolerable with **histamine**
and **lactose intolerance**, as they are or with labeled substitute
ingredients (traffic light Green / Yellow / Red). Domain rules are in
[`CLAUDE.md`](CLAUDE.md), the structure in [`docs/architecture.md`](docs/architecture.md),
what's new in [`CHANGELOG.md`](CHANGELOG.md).

| Part | Location | Technology |
|---|---|---|
| Domain, knowledge base, web app | `src/`, `tests/` | .NET 11, Blazor SSR, SQLite |
| Ingest pipeline (scraping, parsing) | `ingest/` | Python 3.12+ |
| Browser extension for chefkoch.de | `extension/` | TypeScript |

## App on the phone

The app runs at **https://daolicious.fly.dev** (user `dao`,
password = repo secret `SITE_PASSWORD`). Every push to `master` is
deployed automatically.

## Way of working (cloud first)

- Changes go through branches and pull requests against `master`.
- **CI** (`.github/workflows/ci.yml`) checks every PR: .NET build and tests,
  Python (ruff, mypy, pytest), extension (typecheck, tests, build) and the
  Docker build.
- **Deploy** (`.github/workflows/deploy.yml`) builds the image on Fly.io after
  the merge to `master` and restarts the app. Can be triggered manually under
  *Actions → Deploy (Fly.io) → Run workflow*.

- **Automated development:** agents design, build, review and merge
  features on their own, see [`docs/automation/`](docs/automation/README.md).

## Hosting (Fly.io)

- One `shared-cpu-1x` machine with 512 MB in Frankfurt, sleeps when idle
  and wakes up within a few seconds on the first request.
- The SQLite DB and the recipe images live on a 1 GB volume under `/data`.
  On the very first start the DB is created with the demo recipes; recipes added
  via *Import* are kept.
- Cost: deliberately below the free allowance ($5/month). Fly.io has no hard
  cost limit, so the size and number of machines are fixed (`fly.toml`,
  `--ha=false`). Do not scale up without re-checking the cost.

### One-time setup

1. Create an account on [fly.io](https://fly.io) (free plan, card required).
2. In the dashboard, create the app `daolicious` (empty) and create a deploy
   token there under *Tokens* (valid only for this app).
3. In the repo under *Settings → Secrets and variables → Actions*, add:
   - `FLY_API_TOKEN`: the token
   - `SITE_PASSWORD`: password for website access
   - optionally `ANTHROPIC_API_KEY`: Claude API key for structural-role edge
     cases during import (see below)
4. Start *Actions → Deploy (Fly.io) → Run workflow*. The workflow creates the
   volume itself on the first run.

If the secrets are missing, the deploy workflow skips the run with a warning.

## Developing locally

```bash
# Check everything like the CI
scripts/check.sh

# .NET
dotnet test DAOlicious.slnx
dotnet run --project src/DAOlicious.Web

# Python ingest
cd ingest && python3 -m venv .venv && .venv/bin/pip install -e ".[dev]"
.venv/bin/pytest
.venv/bin/python seed_demo.py        # demo recipes into data/recipes.db

# Extension
cd extension && npm ci && npm test
```

By default the extension talks to the online app and signs in with the
website password. The local backend can be set in the options
(see `extension/README.md`).

## LLM for edge cases during import

Whether an ingredient carries a dish (`defining`) is first decided by a
heuristic. Only when its score is close to the `defining` threshold does the
import ask Claude once per recipe (`ingest/daolicious_ingest/llm_role.py`).
The answers end up in `llm-role-cache.sqlite` next to the recipe DB (on Fly in
the volume), so re-imports cost nothing. There are no LLM calls at runtime.

- Without `ANTHROPIC_API_KEY` everything stays purely heuristic.
- `DAOLICIOUS_LLM_ROLES=off` turns it off despite a key.
- Per import run, the import waits at most 90 s in total for Claude
  (`DAOLICIOUS_LLM_BUDGET_S`); anything after that stays heuristic until the
  next run. That way even „Alle aktualisieren“ ("Update all") fits within the
  web app's time limit.
- Deleting the secret in GitHub and redeploying also removes the key on Fly.
- `DAOLICIOUS_LLM_MODEL` selects a different model (default `claude-opus-5-5`,
  cheaper e.g. `claude-haiku-5-5`).
- API errors or unusable answers are reported on stderr; the heuristic then
  still applies and the import runs through.

## Data that does not belong in the repo

`data/recipes.db`, `data/recipe-images/` and the SIGHI PDF are excluded via
`.gitignore` (copyright / license, see `CLAUDE.md`).
The full SIGHI list (`data/sighi-cache.json`) lives in the private repo
`DAOlicious-data` (ADR 0016). Deploy and cloud setup fetch it automatically;
without it, demo and tests run with the small excerpt `data/sighi-demo.json`.

### Uploading the local recipe DB to Fly.io

```bash
brew install flyctl && fly auth login   # one time
scripts/upload-data.sh
```

The script packs `data/recipes.db` (consistent snapshot) and
`data/recipe-images/`, uploads the package to the volume via `fly ssh sftp` and
restores it there with `deploy/restore-data.sh`. The DB on the server is
replaced; the previous version is kept under `/data/backups` (the last five).
Images are only added. Then the one machine restarts.

## License

Code under the [AGPL-3.0](LICENSE). Fonts and the SIGHI demo excerpt have their own
terms, see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). The full SIGHI list
is not part of the repo.
