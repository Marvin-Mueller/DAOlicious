# Reminders: one opt-in daily digest per device, the today card's content as web push

> Feature design, formerly ADR 0049 (2026-12-08). Open stages are in [`ideas.md`](../automation/ideas.md); once the feature is live, this plan is deleted and what lasts moves to `docs/features/`.

- Extends: [ADR 0015](../adr/0015-accounts-with-passkeys.md) (accounts), [ADR 0017](../adr/0017-offline-mode.md)
  (service worker), [ADR 0027](../adr/0027-household-data-folder.md) (household folder),
  [ADR 0036](../adr/0036-households-as-tenants.md) (households)

Design and stages: [reminders.md](reminders.md),
wishes 30a and 30b in [big-directions.md](../plans/big-directions.md#30-reminders-without-spam).
Mock-up: `docs/design/mockups/reminders.js`.

## Context
The maintainer wants reminders that save food or health ("buy the fish fresh tomorrow", "move the
fish to the fridge tonight", "the opened sauce is due") without spam (2026-12-08). The app
already says most of this, but only while someone looks: the today card on the recipe list
(`TodayGlance`: today's dishes, fish or meat to buy fresh in the next days). Three facts shape
the decision:
- The Fly machine suspends when idle (`auto_stop_machines = "suspend"`,
  `min_machines_running = 0`, cost cap). A timer inside the app does not run while it sleeps,
  and keeping a machine running is a cost change only the maintainer may make.
- Web push works for the installed app on Android and, since iOS 16.4, for home-screen apps
  on iPhone. Sending needs a VAPID key pair (a new secret: the maintainer creates it).
- The service worker already handles `notificationclick` for finished cooking timers.

## Design
1. **One digest, the same words as the today card.** A pure function
   `ReminderDigest.For(plan, pantry, people, today, kinds)` in `DAOlicious.Data` returns the
   lines for one person and day. The today card renders the same lines, so the push never
   says something the app does not show, and one test covers both. Nothing to say means no
   push: there is no "nothing today" message.
2. **Kinds, each opt-in, each from stored data only (no LLM, no lookup):**
   - `fresh`: fish or meat planned in the next days for a party with someone
     histamine-sensitive (`TodayGlance.FreshAhead`, #154/#182), "buy it on the day";
   - `thaw`: frozen fish or meat at home (a pantry row in the frozen department) or a dish
     from the freezer planned tomorrow, "thaw it in the fridge tonight" (`Thawing`, on the
     today card since `thaw-in-fridge`);
   - `opened`: pantry items opened longer than their source-backed storage rule (20d,
     `storage-rules.json`);
   - `freezer`: frozen portions near their freezer date (24c).
   - `takeAlong`: export slips, an ID and a cool bag before a trip across the border
     (`Departure`, [shopping-abroad.md](../features/shopping-abroad.md) stage 3c), offered once the household has had a slip.
   A kind is offered only once its data source exists; 30b ships `fresh` (and `thaw` when
   that idea is merged).
3. **Who gets it: a device of a signed-in person.** A push subscription belongs to one device
   and one account (ADR 0015), so to one person. It is stored per household in
   `reminders.json` (household folder, gate, in the backup; ADR 0027/0036):
   subscription id, account id, endpoint and keys, the kinds switched on, the hour, created
   date, the last day sent. A person only gets lines for meals whose party includes them and
   pantry items of their household. Without accounts (shared password only) there is no
   person, so reminders are not offered.
4. **When: one hour a day, chosen per device.** Choices 7, 12, 17 (default) and 20 o'clock in
   the household's time zone; at most one push per subscription and day (`lastSentDay`).
   That one hour is the quiet-hours rule: nothing else is ever sent.
5. **How the sleeping machine wakes: a scheduled workflow knocks.** A GitHub Actions
   workflow in the public code repo (free minutes) calls `POST /ops/reminders` every
   30 minutes (each run starts the next, ADR 0049) with the machine password `/ops` already uses (built: no own token). The call wakes the suspended machine (auto start), the app
   sends what is due for the hours that have passed today and goes back to sleep. No second
   machine, no always-on machine, no change to `fly.toml`. The workflow file is a protected
   path and the key is a new secret, so 30b was built in a manual thread with the maintainer's
   go-ahead (2026-12-09): the deploy creates the key once as a Fly secret.
6. **Sending without a new library.** Web push (RFC 8030), message encryption (RFC 8291,
   `aes128gcm`) and VAPID (RFC 8292) need ECDH P-256, HKDF, AES-GCM and ES256, all in .NET's
   `System.Security.Cryptography`. A small `WebPushSender` in `Web/Reminders/` (tested with
   the RFC 8291 example values) avoids a dependency for about 150 lines. Timeouts on every
   call; `404`/`410` from the push service deletes the subscription; errors are logged
   without endpoint or content.
7. **Where it is switched on: one row in Settings, one quiet link where it matters.**
   Settings, section "App", gets the row "Erinnerungen" (`/profile/reminders`) next to
   language: like language and theme it is about this device. The page shows the device's
   state (supported, needs "Add to Home Screen" on iPhone, blocked in the browser), one
   switch "Auf diesem Handy erinnern", the hour and the kinds as checkboxes with one example
   line each. The today card gets a quiet bell link "Auch als Erinnerung" only on a device
   that supports push and has no subscription; a tap opens that page.
8. **Privacy.** The payload is end-to-end encrypted for the device (RFC 8291); the push
   service (Apple, Google, Mozilla) sees only that a message was sent. The payload holds the
   digest text and a link (`/` or `/week`), no names of other people. The privacy page names
   the push services as processors of that signal (30b, same PR).

## Consequences
- 30b needed from the maintainer only a go-ahead for the VAPID key (given 2026-12-09): the deploy
  creates it once as the Fly secret `VAPID_PRIVATE_KEY`, the workflow `reminders.yml` reuses
  `SITE_PASSWORD`.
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

## Design stage plan

From the design stage (Reminders: design (wish 30a)).

- Status: design done (docs only), automatic (developer agent)
- Date: 2026-12-08
- Origin: The maintainer's wish 30a ([big-directions.md](big-directions.md#30-reminders-without-spam));
  decision in [ADR 0049](../adr/0049-reminders-one-daily-digest.md); mock-up
  `docs/design/mockups/reminders.js`

Docs only, no code. This stage fixes what a reminder says, who gets it, when, how the
sleeping app sends it and where it is switched on, so 30b can be built without re-deciding.

### Problem and benefit

Histamine-sensitive households lose food and comfort to small timing mistakes: fish bought
two days early, frozen fish thawed on the counter, an opened can kept too long. The app
knows these moments (week plan, fresh-buying flags, soon the pantry and the freezer) but
says them only on the today card, i.e. only when someone opens the app.

### Alternatives considered

Timer inside the app, a Fly scheduled machine, the 6-hourly ops check as trigger,
notifications only while the page is open, e-mail or SMS, one push per kind, a web push
NuGet package. Reasons in ADR 0049, "Rejected alternatives".

### Fit

Walked the recipe list (today card), the week plan and Settings with demo data.

1. **Flow and navigation:** what the reminder says already lives on the today card, so the
   reminder is that card delivered at a chosen hour, not a new feature area. It is switched on
   in Settings → "App" (one row next to the language: like language and theme it belongs to
   this device), and suggested once on the today card by a quiet bell link on devices that
   can receive it. No new tab, no new section.
2. **Concepts:** no second "today" logic: `ReminderDigest` feeds both the card and the push.
   Kinds map one-to-one to stored facts (fresh buying flags, the plan, pantry opened dates,
   freezer dates); the person is the signed-in account's person (ADR 0015), the household
   folder holds the subscriptions like every other household file (ADR 0027/0036).
3. **Design system:** the settings row (`Row`), `.segmented` for the hour, the existing
   switch pattern (`role="switch"`, as in the audience picker and the recipe finder) for "on
   this phone", checkbox rows with a `hint` example line for the kinds, `Notice` for the
   iPhone home-screen note, `btn--quiet btn--sm` with a bell icon on the today card. New: a
   `bell` icon only.
4. **Code architecture:** pure `ReminderDigest` in `DAOlicious.Data` next to `TodayGlance`
   (date and stored data as input); `Web/Reminders/` gets `ReminderStore` (household file),
   `WebPushSender` (BCL crypto, timeouts) and `ReminderEndpoints` (subscribe, settings,
   `POST /ops/reminders` behind its token). The wake-up comes from outside (ADR 0049,
   point 5), so the runtime path stays request-driven and deterministic; no hosted timer.

### Design

- **Settings row** (mock-up state `settings`): "Erinnerungen", meta "17 Uhr · frisch kaufen,
  auftauen" or "Aus".
- **Page `/profile/reminders`** (state `page`): back link, title, subtitle "Höchstens eine
  am Tag, nur wenn es etwas zu tun gibt."; device note (iPhone: only from the home screen;
  blocked: how to allow it in the browser; unsupported: says so, nothing else shown); switch
  "Auf diesem Handy erinnern"; hour as `.segmented` 7 · 12 · 17 · 20 Uhr; "Woran?" with one
  checkbox per kind and an example line; kinds whose data does not exist yet are shown
  disabled with "Kommt mit …" so the person sees what is coming, or left out (30b decided:
  left out, two rows read calmer than two working and two greyed ones; the mock-up shows
  them disabled). A last hint says it applies to this
  person on this device.
- **Today card** (state `push`): quiet "Auch als Erinnerung" bell link, only where push is
  supported and this device has no subscription; the notification shows "Für morgen" or
  "Heute" plus at most three lines, tapping opens `/` (or `/week`).

### Stages

| Stage | What it builds | Needs |
|---|---|---|
| 30b part 1 (done 2026-12-09) | `ReminderDigest` (fresh, thaw when merged), today card uses it, `reminders.json` + store, settings page and row, subscribe/unsubscribe in the service worker, `WebPushSender` with RFC 8291 test values, `POST /ops/reminders` (inactive without the secrets: answers 503 and logs once) | nothing from the maintainer |
| 30b part 2 (done 2026-12-09, same PR) | VAPID key pair created by `deploy.yml` as a Fly secret, workflow `reminders.yml` (every 30 min, `SITE_PASSWORD`) | The maintainer's go-ahead (given) |
| later | kinds `opened` (with 20d) and `freezer` (with 24c) | their stages |

### Visual check (mock-up)

Rendered with `docs/design/mockups/reminders.js` on demo data at 390 px, light and dark, all
three states: no horizontal scroll, no page error. Self-critique applied: the settings row
first put title and meta on one line, unlike "Sprache" above it; it now uses the same row
body (title over meta). The mock-up's "on this phone" control is a plain checkbox; 30b uses
the existing `role="switch"` pattern. The notification preview is drawn on the page only to
judge length: three lines are the limit.

### Test strategy

Docs only (links checked in CI). For 30b: unit tests for `ReminderDigest` (party filter,
leftovers excluded, nothing = no lines, date boundaries), `WebPushSender` against the RFC 8291
example, store tests (household gate, one push per day, 410 removes the subscription),
endpoint tests (token required, unsupported state), a phone E2E for the settings page
controls (switch, hour, kinds) without a real push service, and the a11y gate on the page.

### Risks

- iPhone users must add the app to the home screen first; the page says so plainly.
- A reminder arrives at the chosen hour while the runs start each other (ADR 0049). After a
  break it can be hours late or, past the three-hour window, skipped until the schedule starts
  a new chain.
- If the workflow stops (Actions outage), reminders stop silently; the ops status (30b) shows
  the last send time so the 6-hourly check can notice.

### Acceptance criteria

- ADR 0049 fixes content (shared digest), kinds, recipient, timing, the wake-up without a
  second or always-on machine, sending, place in the app and privacy, with alternatives.
- The mock-up shows the settings row, the page and the today card with a notification, light
  and dark.
- What needs the maintainer (two secrets, one workflow file) is named explicitly.
- No code, no new account, no cost.

### Out of scope

Any code; e-mail, SMS or native notifications (18e); reminders for other households or
people who are not signed in; anything that is not from stored data.
