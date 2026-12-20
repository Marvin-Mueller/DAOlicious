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
  GitHub artifact (14 days): DB as a consistent snapshot (`VACUUM INTO`), people,
  groups, LLM cache. Without images (artifact quota 500 MB). Every backup is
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
  without the maintainer. Artifacts are enough for DB and profiles.
- External monitoring (Sentry, Datadog, Better Stack): new account and data with
  third parties; a JSON endpoint plus a scheduled check is enough for two users.
- Hourly check: uses Actions minutes (quota tight) and wakes the
  machine too often.
