# Cooking for guests: guests fill in themselves (wish 21b)

Status: done · 2026-12-08 · origin: automatic (developer agent), wish 21b
(`guests-invite`), stacked on the design (#272). Design and decision:
[guests design](auto-2026-12-08-guests-design.md),
[ADR 0047](../adr/0047-guest-invites-write-a-dated-guest-person.md).

## Problem and benefit
Guests' intolerances reach the host by chat, half remembered, and typed-in guests stay in
the settings for good. A link the guest fills in themselves gets the data right, asks for
consent and lets the app delete it after the meal. The traffic light then rates the dishes
of that meal for the whole table.

## Alternatives considered
See the design plan: typed-in guest only (stays as the quick path), guest accounts, a
separate guest-dinner page, a public menu page. Rejected there for the reasons given.

## Fit
1. **Flow:** "Gäste einladen" sits next to "+ Rezept" on every plannable day of `/woche`
   and opens a sheet (meal: lunch or dinner, "Link erstellen"). After making the link the
   week comes back with the sheet open and the link in it, once (share or copy). The day
   then shows a guest strip under its dishes. The guest's form is the only new page,
   outside the app on the auth layout like the account invitation.
2. **Concepts:** no second list of people. A guest is a `PersonProfile` with a `Guest`
   marker (`GuestVisit`), so verdict, party labels and the coming menu (21c) read guests like
   people. "Alle" and the fallbacks of "Today for" mean the household's own people; guests
   count only where they are named (a dish's party). The link follows the pattern of the
   other secret links (hash only, expiry, throttle). The guest form reuses the switches,
   `TraitFields` and `ChipInput` of the person page and the parser of the "Today for" guest
   sheet.
3. **Design system:** sheet, segmented control, share and copy, toggles, chips exist. New:
   the guest strip (`plan-guests`, "attached to this meal"), added to `/design`.
4. **Architecture:** one more household store (`guest-invites.json`, ADR 0027/0036), built
   in `HouseholdStores`, backed up, left out of the export. No ingest change, no contract
   change, no network or scoring at runtime (ADR 0001).

## Design (as built)
- `DAOlicious.Domain`: `GuestVisit(InviteId, Day, Keep, EditHash)` and `PersonProfile.Guest`;
  `IsOver(today)` (day passed, or a week after a "keep" without the host's answer).
  The meal is not repeated on the guest: the invitation holds it.
- `Web/Guests/GuestInviteStore`: invitations per day and meal, SHA-256 of the token only;
  a new link for the same meal replaces the token (the old one takes no new answers), answers
  and parties stay. Replaced token hashes are kept (`RetiredHashes`, last 10) only so that a
  guest who already answered keeps their page to change or withdraw (edit cookie); the same
  holds after "end link", until the meal is over. The strip and the sheet say this where the
  host decides (review round 1).
- `Web/Guests/GuestHost`: answer, remove, end, sweep, all under the household gate. The
  guest joins the party of every dish of that day and meal; the invitation remembers each
  dish's party before the guests and the key it last wrote (`GuestParty`), and gives the
  dish its own party back when the last guest leaves, unless the host changed it by hand.
  Pure rule: `GuestParties.Next`.
- `ProfileStore`: guests whose meal is over are left out of every read (the store gets the
  household's "today") and deleted by the next write; `GuestHost.Sweep` runs at start-up
  and whenever the week is shown and also removes past invitations.
- Endpoints (`GuestEndpoints`): `POST /woche/gaeste/link|beenden|entfernen` (host, signed
  in), `GET /gast/{token}` (page) and `POST /gast/{token}` plus `/zurueckziehen` (open,
  `AllowAnonymous`, antiforgery, `LoginThrottle` on unknown tokens, `no-store`, `noindex`,
  `no-referrer`). The guest's edit secret is an `HttpOnly` cookie per invitation on `/gast`.
- Settings overview: a "Gäste" section lists current guests and those of a past meal who
  asked to stay, with "Behalten" (becomes a normal person) and "Löschen".
- Privacy page: a "Gäste" entry; help: "Wie lade ich Gäste ein?"; News spot on the button.

## Test strategy
- Unit (`GuestInviteTests`): hash only on disk, new link replaces the token, answer writes
  the dated guest and the party of that meal only, last guest leaving restores the party
  but not a hand-edited one, "alle" excludes guests, ended/past/full links take no answer,
  a guest save never overwrites a household person, past guests vanish for readers and
  the sweep, the pure party rule; replaced and ended links still let an answered guest
  change (never a new one, never after the meal); the settings choice keeps a guest as a
  household person who counts for "alle", or deletes only guests.
- E2E (`plan-guests.spec.ts`, phone): plan a dish, make the link in the sheet, a second
  browser context answers, the host sees the guest in the strip and at the dish, the guest
  withdraws, the ended link shows the calm page; the host's × removes a guest from strip and
  dish; "Neuer Link" opens the sheet with a new link, the old link shows the calm page to
  others, while the guest who answered changes their prefilled answer through it (still one
  guest in the strip).

## Risks
- Third-party health data: consent is required, deletion the day after, privacy text
  ships with this stage.
- A forwarded link lets others add "guests": the host sees every name and can remove it;
  answers are capped (`Portions.MaxGuests`), the link ends with the day.
- Several households (ADR 0036, 17c): the guest page resolves the household of the request,
  today always household one. When further households exist, the token lookup must search
  across them (noted for 17c/17d).

## Acceptance criteria
- A host can invite guests for lunch or dinner of a plannable day and share the link.
- A guest without account answers; the dishes of that meal are rated for them.
- Withdrawing, ending the link and the day passing remove the guest as described.

## Out of scope
- Menu for everyone (21c), voting (31), guest accounts (17c), sending the link from the app.
- A "Today for" chip for today's guests beyond "Weitere" (they appear there like other people).
