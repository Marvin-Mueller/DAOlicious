# Shopping together: a split of the trip on top of the live list, no new channel

> Feature design, formerly ADR 0064 (2026-12-08). Open stages are in [`ideas.md`](../automation/ideas.md); once the feature is live, this plan is deleted and what lasts moves to `docs/features/`.

## Context
Wish 42 ([big-directions.md](../plans/big-directions.md#42-shopping-together-live)): two
or more people shop the same list at the same time, in one market or in several, and see
each other's ticks live.

What exists today:
- **The list is already live.** `GET /einkauf/live` (`ShoppingLiveEndpoints`) is a
  Server-Sent Events stream that carries only the list's version; every change in
  `ShoppingListStore` bumps it and open lists reload in place (`js/app.js`, `armLive`).
  Ticks from two phones already show up on each other's screen within a second.
- **Ticks are explicit states** (ADR 0017): the offline script and the native outbox
  (ADR 0037) send `key → done`, the last word per line wins, a replay never flips back.
- **The trip** (`MarketTrip`, `shopping-trip.json`)
  is one market per household, shared by everyone, shown as the card "Hier kaufst du ein"
  above the open lines. The list is grouped by department in the market's walking order
  (ADR 0024, own order per market #102).
- **Who is who:** a signed-in account may point to a person (`Account.ProfileId`,
  ADR 0015 point 5); with only the site password nobody is known. Lines already carry who
  added them (`ShoppingEntry.AddedBy`).
- **Several markets** per trip come with 48a/48b (`line-market`): each line gets a market;
  not built yet.

So "live" is solved. What is missing is **who takes which part** and seeing it while
walking: the open questions are where the split lives, what it is made of, how a phone
knows whose part is its own, and what the sync needs on top.

## Design
1. **A split of the trip, not a new page or mode.** "Gemeinsam einkaufen" is a quiet button
   in the trip card. It opens a sheet: who shops along (chips of the household's people,
   this device's person preselected) and a suggested split; "Los geht's" stores it. While
   it runs, the trip card shows each person's part with their open count, a chip "Nur
   meinen Teil" and "Beenden". Without a chosen market the button is not shown (the trip is
   where shopping happens; choosing a market is one tap above it).
2. **Same market (42b): parts are departments, in walking order.** The suggestion cuts the
   departments that have open lines, in the market's walking order, into one contiguous run
   per person, balanced by open line count (`ShoppingSplit.Suggest`, pure, in
   `DAOlicious.Data`, deterministic: ties go to the earlier person). Each person walks one
   stretch of the store. Tapping a department chip in the sheet moves it to the next person.
   Departments are the unit because the list is already grouped by them; single lines are
   not assigned (a line in someone else's aisle is fetched by them; a person can still tick
   any line).
3. **Different markets (42c): parts are markets.** Each person picks their market from the
   trip's markets; lines go to the person whose market the line is in (48b's per-line
   market, defaulting to the item's usual market from 11c). Lines without a market stay with
   the person who started. 42c waits for 48b; it adds no split of its own.
4. **Stored with the trip, household-wide.** `shopping-together.json` next to
   `shopping-trip.json` in the household folder (ADR 0036 `HouseholdStores`): started at,
   and per shopper the person id, their departments (42b) or market id (42c). Saving it bumps
   the list version, so every open list reloads with the split. It ends with "Beenden",
   with "Liste leeren", when the trip's market is cleared, and on its own after 6 hours
   (a forgotten split must not shape tomorrow's list). Listed in `DataFiles` and the
   restore script (backup).
5. **This device's person.** An account with a person is that person. Without one (site
   password only), the first tap on "Gemeinsam einkaufen" asks "Wer bist du?" once and keeps
   the answer in a device cookie `dao-ich` (like `dao-fuer`, ADR 0006); it only chooses which
   part "Nur meinen Teil" shows and is never a permission.
6. **"Nur meinen Teil" is a view, per device.** A cookie for the length of the split;
   default on for every shopper. Other parts stay one tap away; their department headings
   carry the person ("Milchprodukte · Tom"). Search, adding a line and ticking work in both
   views.
7. **Who ticked it.** A tick records the person of the account that sent it
   (`ShoppingEntry.DoneBy`, display only, like `AddedBy`); ticked lines of other people say
   "Tom hat es". Offline ticks get it when the sync arrives. No new sync field: the server
   knows the account; the native outbox (ADR 0037) gets it the same way.
8. **No new channel, no new service.** The existing version stream carries the split's
   changes; ticks stay the explicit states of ADR 0017. One machine stays one machine
   (cost brake). Nothing evaluated on the device, no network or LLM at runtime (ADR 0001).

## Consequences
- 42b is one pure split function with tests, a small store, a sheet component on the trip
  card (`TogetherSheet.razor`, styles in `css/together.css`), the "Nur meinen Teil" filter on
  the department groups, and `DoneBy` on ticks. No schema change, no ingest change.
- A person who joins later appears as soon as they are picked in the sheet; editing the
  split is the same sheet.
- With one person in the household the button is hidden (nobody to split with).
- Sharing as text, print and Bring! stay the whole list; the split is for walking the store.
- Native app (18c): the sync routes return the split as part of the list (`/api/app/v1`),
  later; the web stage does not block it.

## Rejected alternatives
- **Websockets, SignalR or a Blazor circuit for live ticks:** the version stream already
  does it with one idle connection per open list and works with the offline sync; a second
  live path would double the code and the failure modes.
- **A separate "shopping together" page or tab:** the trip card is where the household
  already says where and how it shops; a page would split the list in two places.
- **Assigning single lines to people:** dozens of taps before leaving; departments are what
  people actually split ("du nimmst Gemüse und Milch").
- **Claiming lines live ("Ich nehm's")**: a race between two phones in the same aisle that
  ticking already settles; revisit if people ask.
- **Splitting by recipe:** a recipe's lines are spread over the whole store; walking it
  twice is what splitting should avoid.
- **Location tracking to suggest parts:** privacy cost for a choice people make in a second.

## Design stage plan

From the design stage (Shopping together, live: design (wish 42a)).

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 42a
(`shop-together-design`), direction 42 of [big-directions.md](big-directions.md#42-shopping-together-live).
Decision: [plans/shopping-together.md](#design).
Mock-up: [`docs/design/mockups/shop-together.js`](../design/mockups/shop-together.js).

### Problem and benefit
Two people in one supermarket with one list walk past each other: both go to the produce,
one finds the cream already gone from the list, the other fetches it twice. Splitting by
aisle ("du nimmst Gemüse und Fleisch, ich den Rest") halves the time, but only if each
phone shows its own part and the other's ticks arrive at once. In two different markets
(Migros for most, the Asian shop for the rest) the split is by market instead.

### What already exists (checked in the code)
- Live list: `ShoppingLiveEndpoints` (`/einkauf/live`, Server-Sent Events with the list
  version), `js/app.js` reloads open lists in place. Ticks from two phones already show up
  live, so the "live" half of the wish is built.
- Explicit tick states and offline sync (ADR 0017, `ShoppingSync`), native outbox (ADR 0037).
- Trip card with one market per household (`TripMarketCard`, `shopping-trip.json`),
  departments in walking order (ADR 0024, own order per market #102).
- `Account.ProfileId` (ADR 0015) tells which person a signed-in phone is; `AddedBy` on lines.

### Alternatives considered
See [plans/shopping-together.md](#design), "Rejected alternatives" (websockets/SignalR, a separate page, single-line
assignment, live claims, split by recipe, location). Also considered: **a share link for a
partner without an account** (like the public shopping share, #74) — the public page is
read-only on purpose; a guest helper would need ticking without an account,
a security change for a rare case. Later idea, not part of 42.

### Fit (developer.md 4b)
1. **Flow and navigation:** shopping together is a way of doing the trip, so it lives in the
   trip card ("Hier kaufst du ein") on `/einkauf`: one quiet button, one sheet, then the card
   shows the parts. No new page, tab, header button or setting.
2. **Concepts:** reuses the trip (market choice), departments and walking order, the live
   version stream, explicit tick states, `AddedBy` (as `DoneBy`) and the household's people.
   The only new concept is "dein Teil" (glossary). Different markets reuse 48b's per-line
   market instead of a second market split.
3. **Design system:** the sheet (`.sheet`), chips with `aria-pressed` (people and
   department chips; on the soft trip card the pressed chip gets the surface and an accent
   outline, the same rule as the vote card), the trip card's soft accent surface, department
   headings with a quiet suffix (`· Tom`), the done line's second line in `--color-text-2`.
   New pattern for the catalogue in 42b: **owner suffix** on a group heading
   (`.shop-group__owner`) and **"by" line** on a ticked row (`.shop-item__by`).
4. **Code architecture:** `ShoppingSplit` (pure, `DAOlicious.Data`, next to
   `ShoppingDepartments`), `ShoppingTogetherStore` (`DAOlicious.Web/Shopping`, household
   folder via `HouseholdStores`, bumps the list version), endpoints next to the trip endpoint
   in `ShoppingEndpoints` (or its own `ShoppingTogetherEndpoints` if that file is near 450
   lines), `TogetherSheet.razor` and `css/together.css`. `ShoppingListPage` gets one line for
   the card slot and one filter on `_groups`. No schema, ingest or contract change.

### Design
- **Start:** trip card with a chosen market, at least two people in the household: under
  the market line "Zu zweit schneller: teilt die Liste nach Abteilungen auf." and the button
  "Gemeinsam einkaufen" (secondary, surface background on the soft card).
- **Sheet "Gemeinsam einkaufen":** chips of the household's people ("Lena (du)" preselected
  with the device's person, others off), the lead "Jede Person nimmt einen Teil des Ladens,
  in eurer Laufrichtung. Tippe eine Abteilung an, um sie zu tauschen.", per chosen person
  their part ("Du · 4 Sachen", department chips), primary "Los geht's", quiet "Abbrechen".
  Without a known person on this device, the sheet first asks "Wer bist du?" (same chips).
- **While shopping:** the trip card shows "Gemeinsam mit Tom, live", one row per person
  ("Du: Obst & Gemüse, Fleisch & Fisch · 4 offen", "Tom: … · 6 von 8 offen"), the chip
  "Nur meinen Teil" (on by default) and quiet "Beenden". With the chip on, the list shows
  only this person's departments; off, other parts carry "· Tom" in their heading and
  lines ticked by others read "Tom hat es".
- **All done:** when every line of a part is ticked, its row says "fertig"; the existing
  "all ticked" state of the list stays as it is.
- **Different markets (42c):** the sheet shows a market per person instead of departments;
  the card rows read "Tom: Asia Shop Langstrasse · 3 offen".

Texts (draft wording, de): "Gemeinsam einkaufen", "Zu zweit schneller: teilt die Liste nach
Abteilungen auf.", "Wer kauft mit?", "Wer bist du?", "Jede Person nimmt einen Teil des
Ladens, in eurer Laufrichtung. Tippe eine Abteilung an, um sie zu tauschen.", "Du · {0}
Sachen", "Los geht's", "Gemeinsam mit {0}, live", "{0} offen", "{0} von {1} offen", "Nur
meinen Teil", "Beenden", "{0} hat es", "fertig". All as keys in de, en, es, gsw-zh, gsw-be
in 42b.

Screens (mock-up rendered on the demo list, light and dark): project files
`shop-together/start-*.png`, `sheet-*.png`, `mine-*.png`, `all-*.png`.

### Stages
- **42b `shop-together-same-market`:** `ShoppingSplit`, store, sheet, card rows, "Nur
  meinen Teil", `DoneBy`, auto-end after 6 h. Tour on "Gemeinsam einkaufen" (`tour:` in the
  fragment). Changelog fragment `new`.
- **42c `shop-together-markets`:** after 48b; parts by market, sheet variant, card rows.

### Test strategy (for 42b)
- Data: `ShoppingSplitTests` — contiguous runs in walking order, balance by open count,
  ties to the earlier person, more people than departments (extra people get nothing and
  are said so), departments with no open line skipped, determinism.
- Web: store round trip, ends on "Beenden", "Liste leeren", cleared market and after 6 h
  (fake `TimeProvider`); saving bumps the list version; household isolation (17d tests);
  `DoneBy` set from the account on tick and sync, absent without account.
- E2E (phone, fresh household): start together with two people, see only the own part,
  switch the chip off and see "· Tom", tick in a second page and see "Tom hat es" live in
  the first, end it; sheet in `sheets.spec.ts`.

### Risks
- Two devices editing the split at once: last save wins, both lists reload; the sheet is
  small, a lost edit is one tap.
- Households without accounts: "Wer bist du?" per device cookie can be wrong on a shared
  phone; it only changes a view, never data or permissions.
- Live streams: one per open list already; shopping together adds none.

### Acceptance criteria (42b)
- With a market chosen and two people, "Gemeinsam einkaufen" splits the open departments
  into contiguous parts in walking order; each phone shows its part, the card the counts.
- A tick on one phone shows on the other within a few seconds with "{0} hat es".
- "Beenden", "Liste leeren" and 6 h end it; nothing else changes on the list.

### Out of scope
Assigning single lines, live claims, location, splitting by recipe, a guest helper without
an account, the native app's screens (18c).
