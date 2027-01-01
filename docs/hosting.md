# Hosting and operations

How the private instance at https://daolicious.fly.dev is run, and how to set up your
own. Backups, rollback and monitoring: [ADR 0009](adr/0009-operations-backup-rollback-monitoring.md)
and [`automation/operations.md`](automation/operations.md). Every setting with its default:
[configuration reference](configuration.md).

- Every push to `master` is deployed automatically
  (`.github/workflows/deploy.yml`). It can also be started by hand under
  *Actions → Deploy (Fly.io) → Run workflow*.
- People sign in with passkeys (ADR 0015). The repo secret `SITE_PASSWORD` (Basic auth,
  user `dao`) only opens `/ops/*` for machines: deploy check, ops check, backups.
  The first account comes from the machine command `invite` (`docs/automation/operations.md`).

## Fly.io

- One `shared-cpu-1x` machine with 512 MB in Frankfurt, suspended when idle
  (`auto_stop_machines = "suspend"`, ADR 0003): it wakes within a few hundred
  milliseconds on the first request, after a deploy with a cold start of a few seconds.
- The SQLite DB, recipe images, own photos and the household's JSON files (people,
  groups, accounts, week plan, shopping list, diary and the like) live on a 1 GB volume
  under `/data`.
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
   - `SITE_PASSWORD`: password for machine access to `/ops` (same value in `DAOlicious-data`)
   - optionally `ANTHROPIC_API_KEY`: Claude API key for the import: structural-role
     edge cases (see below), reading recipes from photos, PDFs and text, and
     translating recipes into the other UI languages. Without it, imports by link
     still work, purely heuristic and untranslated
4. Start *Actions → Deploy (Fly.io) → Run workflow*. The workflow creates the
   volume itself on the first run.

If the secrets are missing, the deploy workflow skips the run with a warning.

### Reminders (web push)

The daily reminder (ADR 0049) needs no manual setup: the first deploy creates a VAPID key
pair and stores it only as the Fly secret `VAPID_PRIVATE_KEY` (the app derives the public
key from it). Never replace it: a new key ends every device's subscription. The workflow
`reminders.yml` wakes the app every 30 minutes with `POST /ops/reminders` and the same
`SITE_PASSWORD`; `/ops/status` shows `reminders.lastRunAt`, so a stopped workflow is visible.

One setting makes them punctual, because GitHub starts only a few scheduled runs a day: under
*Settings → Environments → reminders* (create it if it is not there), tick *Wait timer*, enter
**28** minutes and save. Each run then starts the next one. Without it, reminders depend on the
schedule and can fail to arrive on some days.

### Native app

Passkeys work in the native app (ADR 0037, point 5) once the site names the signed app. Set
in `appsettings.json` under `Daolicious:NativeApp` (public values, no secrets):

- `AndroidCertificates`: SHA-256 fingerprints of the signing certificates, as `keytool -list -v`
  or the Play Console print them (`AB:CD:…`). Served as `/.well-known/assetlinks.json`, and
  the only Android builds whose passkey answers the sign-in accepts.
- `AppleTeamId`: the team id of the Apple Developer account. Served as
  `/.well-known/apple-app-site-association`.

Without a value the file is a 404 and that platform cannot sign in. A fingerprint that is not
32 bytes stops the app at the start.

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
  cheaper e.g. `claude-haiku-5-5`); which readers follow it:
  [configuration.md](configuration.md).
- API errors or unusable answers are reported on stderr; the heuristic then
  still applies and the import runs through.

## Where the ingest finds the scoring CLI

The Python ingest scores through the C# CLI `DAOlicious.Ingest.Cli`
(`ingest/daolicious_ingest/score_bridge.py`). By default it uses the Debug build output
`src/DAOlicious.Ingest.Cli/bin/Debug/<tfm>`, where `<tfm>` is the target framework from
`Directory.Build.props` (e.g. `net11.0`; the Docker image publishes the CLI there too and
reads the same file, so a .NET major bump needs no edit in the ingest or the image), and without a build it falls back to `dotnet run`. To use another build, for example
a Release publish on your own machine, set `DAOLICIOUS_CLI_DIR` to its folder (relative
paths count from the repository root). A folder set there without the CLI in it is an
error instead of a silent fallback. The re-rating fingerprint (ADR 0019) hashes the
assemblies of the same folder.

## Data that does not belong in the repo

`data/recipes.db`, `data/recipe-images/` and the SIGHI PDF are excluded via
`.gitignore` (copyright / license, see [`CLAUDE.md`](../CLAUDE.md)).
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
