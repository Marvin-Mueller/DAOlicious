# 0009. Operations: backup, rollback and monitoring without extra cost

- Status: accepted
- Date: 2026-12-07

## Context
Agents merge fully automatically and in parallel to `master`, every merge goes live
right away. Since 2026-12-07 real recipes, people and groups live on the one
Fly volume. A bad deploy, a full volume or data loss should
be noticed and be fixable, without the maintainer and without new accounts or cost.

## Decision
- **Backup twice:** daily Fly volume snapshots, 14 days (incl. images,
  free up to 10 GB), plus a daily backup outside Fly as a
  file in the private data repo (14 days): DB as a consistent snapshot (`VACUUM INTO`), people,
  groups, LLM cache. Without images. Every backup is
  restored with the same `deploy/restore-data.sh` into a throwaway directory and
  checked. Restoring into production only by hand.
- **Automatic rollback:** the deploy remembers the running image. If the
  deploy or the smoke test (health, start page, correct version) fails, the previous
  image runs again right away; an issue with label `prod-error` records the error.
- **Monitoring readable for agents:** errors (log level Error) end up in a small
  journal on the volume (`ops/errors.jsonl`, at most ~500 entries),
  `/ops/status` returns version, health, error counts, recent errors and
  free storage as JSON. Logs in production as JSON lines. The workflow
  "Betrieb" (operations) checks every 6 hours and opens a `prod-error` issue on an outage,
  error accumulation (3 or more in 6 hours) or an almost full volume.
- **A hang ends by itself** (added 2026-12-23, after the app hung until the next deploy):
  `deploy/watchdog.sh` asks `/alive` every 15 seconds and kills an app that stays silent four
  times in a row; `[[restart]]` in `fly.toml` starts it again. SIGKILL is safe for the data:
  stores are replaced in one step, SQLite rolls back. A running import is lost, and a photo, an import draft,
  a feedback message or the error log being written at that moment can end up cut off.
- **Memory is checked before a deploy goes live** (added 2026-12-23): `scripts/memory-check.py`
  runs the image with the server's 461 MB, waits for the demo household, saves recipes while pages are read, and fails when
  the processes hold more than 180 MB at once. Measured on GitHub's runner: 148 to 154 MB with
  the heap setting of ADR 0003, 225 MB with the heap .NET takes on the server without it, which
  is what left production 21 MB. The demo is lighter than real use, so the limit finds a change
  that needs more; it does not tell the exact amount left in production.
- **A low names what held the memory** (added 2026-12-25): the lowest moment of each hour under the
  warning mark is stored with the largest processes, the kind of the running import job, and the
  memory the host had taken back (`memory.lows` in `/ops/status`). Fly can do that through the
  balloon driver when a host is short itself; inside the machine it looks like memory in use that
  no process holds. Before, a low gave only a number and a time, so its cause was guesswork.
- **The watch runs in the public repo** (added 2026-12-23): `watch.yml` reads the lowest memory
  of 24 hours, restarts and the last call of the check from `/ops/status` every hour. The
  private repo's jobs had not started for a day, and nothing said so.
- **The watch is the hourly check** (changed 2026-12-31): outage, health, error accumulation,
  the volume, slow pages and the feedback moved from the data repo's workflow into `watch.yml`,
  one issue per kind. Nothing scheduled runs on the private repo's limited minutes any more.
- **The backup runs in the public repo and is stored in the private one** (changed 2026-12-23):
  `backup.yml` puts it into a release of the data repo, so it no longer depends on GitHub
  starting that repo's jobs, which had stopped. The log is public and says only that the backup
  was tested and stored. `DATA_REPO_TOKEN` needs `contents: write` for it; the script stops when
  that repo is not private. The watch looks at the stored files, not at who asked for one,
  and deletes each after 14 days, also when no new one comes: `/privacy` promises that deleted
  data leaves the backups by then.
- `/ops/*` sits behind the site password (Basic auth for machines); since ADR 0015 people sign
  in with passkeys and the password opens nothing else.

## Consequences
- The runtime stays read-only on the recipe DB; only the error journal is written.
- The check wakes the machine briefly 4 times a day (negligible).
- A rollback only resets the code. If a deploy changes the DB schema, the
  old image may not be able to read the new DB: schema changes stay
  backward compatible (skill `change-schema`).
- Images are not backed up outside Fly; they can be reloaded from the
  source URLs.

## Rejected alternatives
- External storage (S3, R2, Backblaze) for the backup: new account, declined
  without the maintainer. A file in the data repo is enough for DB and profiles.
- External monitoring (Sentry, Datadog, Better Stack): new account and data with
  third parties; a JSON endpoint plus a scheduled check is enough for two users.
- Restarting on a failed health check through Fly: its checks only steer routing and deploys.
- A memory killer such as earlyoom next to the watchdog: one more package for a case that
  `MemoryGuard` and the watchdog already cover.
- The backup as an artifact of the public repo, encrypted: everyone could download it, and one
  lost key would open the household's health data.
- The memory check on every PR: about four more runner minutes each. The deploy checks every
  image anyway, and a failed check keeps the running version.
- Hourly check: uses Actions minutes (quota tight) and wakes the
  machine too often. Taken back since: the check became hourly on 2026-12-20, and the watch adds
  one short wake-up an hour next to the two of the reminders, in a repo where minutes are free.
- The hourly check as a workflow of the private data repo, so that its log may show error texts:
  that was the first design. The account's included minutes for private repos ran out and the
  check failed unnoticed for nine days (2026-12-22 to 31). The watch does the check now; its
  public log names only kinds, the texts go into the private issues.
