# Reminders: design (wish 30a)

- Status: design done (docs only), automatic (developer agent)
- Date: 2026-12-08
- Origin: Marvin's wish 30a ([big-directions.md](big-directions.md#30-reminders-without-spam));
  decision in [ADR 0049](../adr/0049-reminders-one-daily-digest.md); mock-up
  `docs/design/mockups/reminders.js`

Docs only, no code. This stage fixes what a reminder says, who gets it, when, how the
sleeping app sends it and where it is switched on, so 30b can be built without re-deciding.

## Problem and benefit

Histamine-sensitive households lose food and comfort to small timing mistakes: fish bought
two days early, frozen fish thawed on the counter, an opened can kept too long. The app
knows these moments (week plan, fresh-buying flags, soon the pantry and the freezer) but
says them only on the today card, i.e. only when someone opens the app.

## Alternatives considered

Timer inside the app, a Fly scheduled machine, the 6-hourly ops check as trigger,
notifications only while the page is open, e-mail or SMS, one push per kind, a web push
NuGet package. Reasons in ADR 0049, "Rejected alternatives".

## Fit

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
   `POST /ops/erinnerungen` behind its token). The wake-up comes from outside (ADR 0049,
   point 5), so the runtime path stays request-driven and deterministic; no hosted timer.

## Design

- **Settings row** (mock-up state `settings`): "Erinnerungen", meta "17 Uhr · frisch kaufen,
  auftauen" or "Aus".
- **Page `/profile/erinnerungen`** (state `page`): back link, title, subtitle "Höchstens eine
  am Tag, nur wenn es etwas zu tun gibt."; device note (iPhone: only from the home screen;
  blocked: how to allow it in the browser; unsupported: says so, nothing else shown); switch
  "Auf diesem Handy erinnern"; hour as `.segmented` 7 · 12 · 17 · 20 Uhr; "Woran?" with one
  checkbox per kind and an example line; kinds whose data does not exist yet are shown
  disabled with "Kommt mit …" so the person sees what is coming, or left out (30b decides
  after a visual check; the mock-up shows them disabled). A last hint says it applies to this
  person on this device.
- **Today card** (state `push`): quiet "Auch als Erinnerung" bell link, only where push is
  supported and this device has no subscription; the notification shows "Für morgen" or
  "Heute" plus at most three lines, tapping opens `/` (or `/woche`).

## Stages

| Stage | What it builds | Needs |
|---|---|---|
| 30b part 1 (automation) | `ReminderDigest` (fresh, thaw when merged), today card uses it, `reminders.json` + store, settings page and row, subscribe/unsubscribe in the service worker, `WebPushSender` with RFC 8291 test values, `POST /ops/erinnerungen` (inactive without the secrets: answers 503 and logs once) | nothing from Marvin |
| 30b part 2 (Marvin or a manual thread) | VAPID key pair and wake token as Fly secrets, the token as an Actions secret, workflow `reminders.yml` (cron every 30 min) | Marvin: two new secrets, one protected workflow file |
| later | kinds `opened` (with 20d) and `freezer` (with 24c) | their stages |

## Visual check (mock-up)

Rendered with `docs/design/mockups/reminders.js` on demo data at 390 px, light and dark, all
three states: no horizontal scroll, no page error. Self-critique applied: the settings row
first put title and meta on one line, unlike "Sprache" above it; it now uses the same row
body (title over meta). The mock-up's "on this phone" control is a plain checkbox; 30b uses
the existing `role="switch"` pattern. The notification preview is drawn on the page only to
judge length: three lines are the limit.

## Test strategy

Docs only (links checked in CI). For 30b: unit tests for `ReminderDigest` (party filter,
leftovers excluded, nothing = no lines, date boundaries), `WebPushSender` against the RFC 8291
example, store tests (household gate, one push per day, 410 removes the subscription),
endpoint tests (token required, unsupported state), a phone E2E for the settings page
controls (switch, hour, kinds) without a real push service, and the a11y gate on the page.

## Risks

- iPhone users must add the app to the home screen first; the page says so plainly.
- A wake-up every 30 minutes means a reminder can arrive up to 30 minutes after the hour.
  Accepted: the chosen hours are coarse on purpose.
- If the workflow stops (Actions outage), reminders stop silently; the ops status (30b) shows
  the last send time so the 6-hourly check can notice.

## Acceptance criteria

- ADR 0049 fixes content (shared digest), kinds, recipient, timing, the wake-up without a
  second or always-on machine, sending, place in the app and privacy, with alternatives.
- The mock-up shows the settings row, the page and the today card with a notification, light
  and dark.
- What needs Marvin (two secrets, one workflow file) is named explicitly.
- No code, no new account, no cost.

## Out of scope

Any code; e-mail, SMS or native notifications (18e); reminders for other households or
people who are not signed in; anything that is not from stored data.
