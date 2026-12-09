# 0049. Reminders: web push woken by a scheduled workflow, no extra machine or library

- Status: accepted (built in 30b, 2026-12-09)
- Date: 2026-12-08 (trimmed to the structural decision on 2026-12-08; amended 2026-12-09)

Feature design (digest, kinds, settings, privacy): [plans/reminders.md](../plans/reminders.md).

## Context
Reminders ("buy the fish fresh tomorrow") must reach a phone while nobody has the app open.
The Fly machine suspends when idle and must stay exactly one machine (ADR 0003), so a timer
inside the app does not run. Web push needs a VAPID key pair, a new secret.

## Decision
- **A scheduled GitHub Actions workflow in the code repo knocks** on `POST /ops/erinnerungen`
  every 30 minutes with the machine password that every `/ops` call already uses
  (`SITE_PASSWORD`; amended 2026-12-09, no second token to keep in sync). The call wakes the suspended machine, the app sends
  what is due and goes back to sleep. No second machine, no always-on machine, no change to
  `fly.toml`.
- **Web push without a new library:** RFC 8030, 8291 (`aes128gcm`) and 8292 (VAPID) with
  `System.Security.Cryptography` only, in a small tested `WebPushSender`. The server posts only
  to the browsers' push services (Apple, Google, Mozilla, Microsoft hosts on port 443,
  `PushEndpoint.PushHosts`), so a forged subscription cannot make it call any other host.
- **Subscriptions are household data** (`reminders.json` in the household folder, gate,
  backup, export and restore; ADR 0027, ADR 0036), one per device and account (ADR 0015).
- The push text comes from the same pure function as the today card, from stored data only.

## Consequences
- The VAPID key pair is created once by the deploy workflow and lives only as the Fly secret
  `VAPID_PRIVATE_KEY`; the app derives the public key (Marvin's go-ahead 2026-12-09). Replacing
  it ends every subscription, so the workflow never overwrites it.
- Wake-ups cost only the seconds the machine runs.

## Rejected alternatives
- **A timer inside the app:** never runs while the machine sleeps; keeping it awake costs.
- **A Fly scheduled machine:** breaks the one-machine rule.
- **The 6-hourly ops check in the data repo:** too coarse, and that repo's minutes are limited.
- **E-mail or SMS:** new accounts, running cost, more personal data leaves the app.
- **A web push NuGet package:** possible, but the BCL has every primitive.
