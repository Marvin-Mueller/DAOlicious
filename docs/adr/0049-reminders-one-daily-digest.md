# 0049. Reminders: one opt-in daily digest per device, the today card's content as web push

- Status: proposed
- Date: 2026-12-08
- Extends: [ADR 0015](0015-accounts-with-passkeys.md) (accounts), [ADR 0017](0017-offline-mode.md)
  (service worker), [ADR 0027](0027-household-data-folder.md) (household folder),
  [ADR 0036](0036-households-as-tenants.md) (households)

Design and stages: [auto-2026-12-08-reminders-design.md](../plans/auto-2026-12-08-reminders-design.md),
wishes 30a and 30b in [big-directions.md](../plans/big-directions.md#30-reminders-without-spam).
Mock-up: `docs/design/mockups/reminders.js`.

## Context
Marvin wants reminders that save food or health ("buy the fish fresh tomorrow", "move the
fish to the fridge tonight", "the opened sauce is due") without spam (2026-12-08). The app
already says most of this, but only while someone looks: the today card on the recipe list
(`TodayGlance`: today's dishes, fish or meat to buy fresh in the next days). Three facts shape
the decision:
- The Fly machine suspends when idle (`auto_stop_machines = "suspend"`,
  `min_machines_running = 0`, cost cap). A timer inside the app does not run while it sleeps,
  and keeping a machine running is a cost change only Marvin may make.
- Web push works for the installed app on Android and, since iOS 16.4, for home-screen apps
  on iPhone. Sending needs a VAPID key pair (a new secret: Marvin creates it).
- The service worker already handles `notificationclick` for finished cooking timers.

## Decision
1. **One digest, the same words as the today card.** A pure function
   `ReminderDigest.For(plan, pantry, people, today, kinds)` in `DAOlicious.Data` returns the
   lines for one person and day. The today card renders the same lines, so the push never
   says something the app does not show, and one test covers both. Nothing to say means no
   push: there is no "nothing today" message.
2. **Kinds, each opt-in, each from stored data only (no LLM, no lookup):**
   - `fresh`: fish or meat planned in the next days for a party with someone
     histamine-sensitive (`TodayGlance.FreshAhead`, #154/#182), "buy it on the day";
   - `thaw`: frozen fish or minced meat planned tomorrow, "move it to the fridge tonight"
     (the Ready idea `thaw-in-fridge` builds the line for the today card first);
   - `opened`: pantry items opened longer than their source-backed storage rule (20d,
     `storage-rules.json`);
   - `freezer`: frozen portions near their freezer date (24c).
   A kind is offered only once its data source exists; 30b ships `fresh` (and `thaw` when
   that idea is merged).
3. **Who gets it: a device of a signed-in person.** A push subscription belongs to one device
   and one account (ADR 0015), so to one person. It is stored per household in
   `reminders.json` (household folder, gate, in backup, export and restore; ADR 0027/0036):
   subscription id, account id, endpoint and keys, the kinds switched on, the hour, created
   date, the last day sent. A person only gets lines for meals whose party includes them and
   pantry items of their household. Without accounts (shared password only) there is no
   person, so reminders are not offered.
4. **When: one hour a day, chosen per device.** Choices 7, 12, 17 (default) and 20 o'clock in
   the household's time zone; at most one push per subscription and day (`lastSentDay`).
   That one hour is the quiet-hours rule: nothing else is ever sent.
5. **How the sleeping machine wakes: a scheduled workflow knocks.** A GitHub Actions
   workflow in the public code repo (free minutes) calls `POST /ops/erinnerungen` every
   30 minutes with its own token. The call wakes the suspended machine (auto start), the app
   sends what is due for the hours that have passed today and goes back to sleep. No second
   machine, no always-on machine, no change to `fly.toml`. The workflow file is a protected
   path and the token is a new secret, so 30b is built in two parts: the app side by the
   automation, the workflow and both secrets by Marvin (or a manual thread with his
   go-ahead).
6. **Sending without a new library.** Web push (RFC 8030), message encryption (RFC 8291,
   `aes128gcm`) and VAPID (RFC 8292) need ECDH P-256, HKDF, AES-GCM and ES256, all in .NET's
   `System.Security.Cryptography`. A small `WebPushSender` in `Web/Reminders/` (tested with
   the RFC 8291 example values) avoids a dependency for about 150 lines. Timeouts on every
   call; `404`/`410` from the push service deletes the subscription; errors are logged
   without endpoint or content.
7. **Where it is switched on: one row in Settings, one quiet link where it matters.**
   Settings, section "App", gets the row "Erinnerungen" (`/profile/erinnerungen`) next to
   language: like language and theme it is about this device. The page shows the device's
   state (supported, needs "Add to Home Screen" on iPhone, blocked in the browser), one
   switch "Auf diesem Handy erinnern", the hour and the kinds as checkboxes with one example
   line each. The today card gets a quiet bell link "Auch als Erinnerung" only on a device
   that supports push and has no subscription; a tap opens that page.
8. **Privacy.** The payload is end-to-end encrypted for the device (RFC 8291); the push
   service (Apple, Google, Mozilla) sees only that a message was sent. The payload holds the
   digest text and a link (`/` or `/woche`), no names of other people. The privacy page names
   the push services as processors of that signal (30b, same PR).

## Consequences
- 30b needs from Marvin: a VAPID key pair as Fly secrets and a reminder token as a Fly secret
  and a GitHub Actions secret, plus the workflow file. The idea table marks 30b with
  "Marvin" already.
- `reminders.json` joins `DataFiles`, `deploy/restore-data.sh` and the household isolation
  checks (17d).
- The today card and the push share `ReminderDigest`; adding a kind later is one rule, one
  text key and one checkbox.
- Wake-ups cost nothing on Fly beyond the seconds the machine runs; 48 short wake-ups a day
  are well inside the free Actions minutes of a public repo.

## Rejected alternatives
- **A timer inside the app**: never runs while the machine is suspended; keeping it awake is a
  cost change.
- **A Fly scheduled machine**: a second machine breaks the "exactly one machine" rule.
- **The 6-hourly ops check in the data repo as the trigger**: too coarse for "tonight", and
  that repo's Actions minutes are limited.
- **Notifications triggered from the open page** (Notification API without push): only work
  while the app is open, which is when the today card already says it.
- **E-mail or SMS**: new accounts and running cost, and more personal data leaves the app.
- **Reminders per kind at their own times**: more messages; one bundle a day is the
  minimal-notifications principle.
- **A web push NuGet package**: possible, but the BCL has every primitive and the protocol is
  small and fixed; fewer dependencies to update.
