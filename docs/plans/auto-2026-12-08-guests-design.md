# Cooking for guests: design (wish 21a)

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 21a
(`guests-design`), direction 21 of [big-directions.md](big-directions.md#21-cooking-for-guests).
Decision: [ADR 0047](../adr/0047-guest-invites-write-a-dated-guest-person.md).
Mock-up: [`docs/design/mockups/guests.js`](../design/mockups/guests.js).

## Problem and benefit
Cooking for friends is where an intolerance household is most unsure: the host's own
people are set up, but the guests' allergies arrive by chat message, half remembered, and
the host types them into the "Today for" guest sheet by hand. Those guests then stay in the
settings for good. A link the guest fills in themselves gets the data right, asks for
consent, and lets the app delete it after the meal. With all guests known, the traffic light
already rates every recipe for the whole table; 21c then suggests a menu.

## Alternatives considered
- **Keep the typed-in guest only**: fast, but the host guesses, there is no consent and no
  deletion. It stays as the quick path for "someone without restrictions".
- **Guest account**: a passkey for one dinner is far too heavy; wish 17c covers people who
  want the app.
- **A separate "guest dinner" event page**: a second planning concept next to the week
  plan. The dinner already is a week-plan slot (day and meal).
- **Public menu page for guests**: republishes recipe text (rejected `share-recipe-link`);
  voting on the dish is wish 31.

## Fit (developer.md 4b)
1. **Flow and navigation:** inviting belongs to planning a specific meal, so it starts on
   `/woche` in the day of the meal: a quiet "Gäste einladen" button next to "+ Rezept"
   (today and later days only) opens a sheet. Once a link exists, the day shows a guest strip
   under its dishes (names of who answered, share again, end). The "Today for" guest sheet
   gets one line "Gäste selbst ausfüllen lassen" that opens the same sheet for today. The
   guest's form is the only new page, and it is outside the app (no navigation), on the
   auth layout like the account invitation page.
2. **Concepts:** no new list of people and no event concept. A guest is a `PersonProfile`
   with a dated `Guest` marker, so verdict, "Today for", shopping list, portions and the
   coming menu read guests like people. The invitation reuses the pattern of the account
   invitations and share links (hashed token, expiry, throttle). The guest form reuses
   `TraitFields` and the histamine and lactose switches of the existing guest sheet.
3. **Design system:** the sheet, segmented control, share and copy buttons
   (`data-share`, `data-copy`), toggles and chips exist. One new pattern: the **guest strip**
   (`plan-guests`, a quiet surface block under a day's dishes with a title, chips and two
   small actions). It goes into the `/design` catalogue with 21b, so meal prep (24) and
   voting (31) can reuse it for "something attached to this meal".
4. **Code architecture:** fits ADR 0001 (no ingest step at all; the runtime only compares
   flags with the guest's settings), ADR 0027/0036 (one more household store, built through
   the household's stores) and ADR 0015's link pattern. Recorded in ADR 0047.

## Design

### Data
- `guest-invites.json` (household folder, new store `GuestInviteStore`):
  `[{ "id", "tokenHash", "day": "2026-12-12", "meal": "Dinner", "createdBy": "<personId>",
  "createdAt", "endsAt", "answers": ["<personId>"], "partyBefore": { "<plannedMealId>": "g-…" } }]`. At most one open invitation per
  day and meal; "share again" returns the same link only while it is shown (the token is
  never stored in clear text; after the sheet closes, "Link teilen" creates a fresh token
  and the old one stops working, like the shopping share link).
- `PersonProfile.Guest` (new, optional, domain record `GuestVisit`):
  `{ "inviteId", "day", "meal", "keep": false, "editHash" }`. Missing = normal person, so
  old `profiles.json` files read unchanged.

### Runtime rules
- **Expiry:** `endsAt` = end of the invitation's day in the household's time zone, or the
  moment the host ends it. A link that has ended shows a calm page ("Diese Einladung ist
  vorbei") with no data.
- **Answer:** the POST validates name (1 to 40 characters, required), settings (same parser
  as `POST /fuer/gast`), dislikes (same limits as the person page) and consent (required).
  It saves the guest person, adds the id to `answers` and to the party of every
  `PlannedMeal` of that day and slot (a group key or `alle` becomes explicit ids plus the
  guest; the dish's original key is kept in `partyBefore` the first time), and sets the edit cookie (`dao-gast-<inviteId>`, `HttpOnly`, `Secure`,
  `SameSite=Lax`, expires with the link).
- **Edit and withdraw:** the same device opens the link again and sees its answers with
  "Angaben ändern" and "Zurückziehen" (deletes the person and removes it from the party).
- **Party restored:** when the last guest of an invitation is withdrawn or deleted, every
  dish of that slot whose party is still "`partyBefore` plus guests" gets the `partyBefore`
  key back, so a dish planned for a group or for `alle` follows later changes to that group
  again. A party the host edited by hand in between stays as it is.
- **After the meal:** guests whose `day` is before the household's today are filtered from
  every read; the next write to people or invitations (and startup) deletes them and the
  ended invitation. If the guest switched on "keep", the person list on `/profile` shows
  them under "Gäste von gestern" with "Behalten" and "Löschen" until the host decides
  (deleted after 7 days without a decision).
- **Limits:** `Portions.MaxGuests` answers per link, `LoginThrottle` on the POST, form body
  size limit as the other forms.

### UI (draft wording, German; keys in all locale files under `Locales/` when built)
- Week plan day: button "Gäste einladen" (icon `users`); guest strip title
  "Gäste zum Abendessen" / "Gäste zum Mittagessen", hint "2 Antworten. Der Link gilt bis
  heute Abend; danach werden die Angaben gelöscht.", actions "Link teilen",
  "Einladung beenden". Party line of the dish: "Alle + Lena, Tom".
- Sheet "Gäste einladen": hint "Heute, Abendessen. Deine Gäste sagen im Link selbst, was sie
  nicht vertragen; die Ampel rechnet dann für alle am Tisch." (gender-neutral; check against
  the glossary in 21b), segmented "Mittagessen /
  Abendessen", field "Link für deine Gäste" with hint "Gilt bis heute 23:59. Gäste sehen nur
  das Formular, keine Rezepte und keine Angaben von anderen.", buttons "Link teilen",
  "Link kopieren". The share text: "Ich koche am Samstag. Sag mir hier kurz, was du nicht
  verträgst: <link>".
- Guest form: title "Robin lädt dich zum Essen ein", subtitle date and meal, lead "Sag kurz,
  was du nicht verträgst oder nicht magst. So kocht Robin etwas, das allen schmeckt.",
  fields as described, privacy block "Nur Robins Haushalt sieht sie. Sie werden am Tag nach
  dem Essen gelöscht. Kein Konto nötig." with switches "Einverstanden" (required) and "Für
  nächstes Mal behalten", button "Senden".
- Thanks: "Danke, Lena!", "Robin weiss jetzt Bescheid. Bis Samstagabend kannst du deine
  Angaben hier noch ändern.", button "Angaben ändern".
- Privacy page (`/datenschutz`): a short section on guest answers (who sees them, deletion,
  backups roll over after 14 days).
- Help: question "Wie lade ich Gäste ein?".
- Tour (21b): one step on "Gäste einladen" on today's day.

### Mock-up
Rendered at 390 px in light and dark from `docs/design/mockups/guests.js` (states `plan`,
`sheet`, `form`, `thanks`). Self-check: the strip reads as part of the day, not as a card of
its own; the form fits the thumb, consent sits right above the button; no colour carries
meaning except the existing verdict.

## Architecture
- `DAOlicious.Domain`: `GuestVisit` record and `PersonProfile.Guest`; pure helpers
  `GuestVisit.IsOver(today)` and the party rewrite (`AudienceKey` plus one id).
- `DAOlicious.Web/Guests/`: `GuestInviteStore` (household store), `GuestEndpoints`
  (`/gast/{token}` GET and POST, host actions under `/woche/gaeste/…`), `GuestSweep`
  (deletion on write and at startup). Pages: `GuestInvitePage.razor` (auth layout),
  components `PlanGuests.razor` (strip) and `PlanGuestSheet.razor`.
- `ProfileStore`: reads skip guests whose day is over; `AudienceResolver` ignores unknown ids.
- No ingest change, no contract change, no new dependency, no network at runtime.

## Stages
- **21b `guests-invite`**: data, link, form, strip, sheet, deletion, privacy and help text,
  tour, `/design` entry for the guest strip. E2E (phone): host creates the link on today's
  day, a second browser context without sign-in fills the form, the host's day shows the
  guest and the dish's party includes them; an ended link shows the "vorbei" page; the
  same device withdraws its answer.
- **21c `guests-menu`**: "Menü für alle vorschlagen" in the guest strip: starter, main,
  dessert Green or Yellow for the whole party into the plan, shopping list follows. E2E:
  suggest, the three dishes appear in the day.

## Test strategy
- Domain: `IsOver` around midnight, party rewrite for group key, `alle`, id list, id already
  present, restore of the original key when the last guest leaves (and not after a hand edit).
- Store: create, end, expiry, at most one open invitation per day and meal, answers limit,
  hash only on disk, sweep deletes guests and invitations, "keep" survives until decided.
- Endpoints: unknown or ended token gives the calm page (no difference between them),
  antiforgery, throttle, validation errors keep the input, edit cookie only works for its
  invitation.
- Isolation (with 17d): a link of one household never writes into another.

## Risks
- **Third-party health data:** consent, deletion and the privacy text ship with 21b, not
  later; wish 17f still owns the general public-readiness review.
- **Link forwarded beyond the guests:** anyone with the link can add a "guest". The host
  sees every answer by name in the strip and can remove one; the cap and the expiry bound
  the damage.
- **Time zones:** "end of the day" uses the household's today (same source as the week
  plan), never the server's UTC date.

## Acceptance criteria
- ADR 0047 proposed, plan and mock-up in the repo, ideas rows 21b and 21c match the stages.
- Mock-up rendered at 390 px in light and dark, no horizontal scrolling.

## Out of scope
- Any product code (stages 21b, 21c).
- Guests voting on the dish (wish 31), occasion timelines (wish 33), guest accounts (17c).
- Sending the link by e-mail or SMS from the app; the host shares it with the phone's share
  sheet.
