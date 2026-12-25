# Cooking for guests: an expiring form link writes a dated guest person into the host household

> How the feature works and why. Formerly ADR 0047 (2026-12-08); kept as a feature description since the feature is live.

## Context
Wish 21 (decided 2026-12-08, [big-directions.md](../plans/big-directions.md#21-cooking-for-guests)):
guests should enter their intolerances themselves through a link, and the host plans a menu
that suits everyone. What exists today:

- "Today for" (ADR 0006) already takes guests: its stepper counts a guest for the amounts, and
  "+ Person" opens the person page for someone with an intolerance and puts them at today's
  table. They are a normal `PersonProfile` in `profiles.json` that stays there for good. The switch
  "Part of the household" starts off (`PersonProfile.Visitor`), so on later days they count only when chosen. The host
  types what the guest said, and nothing ever removes the guest again.
- The week plan stores each dish with the party as a "Today for" key (`PlannedMeal.AudienceKey`);
  the verdict is computed when the week is shown (ADR 0001).
- Unauthenticated pages exist in three forms, all with a random token of which only a
  SHA-256 hash is stored and an expiry: account invitations (`/invite/{token}`, ADR 0015),
  the shopping share link and the agent key (ADR 0038). `LoginThrottle` limits guessing.
- Recipe pages are never public (rejected `share-recipe-link`, 2026-12-07).
- ADR 0036 makes the household folder the tenant: everything personal lives in it.

What is missing is a way for someone without an account to state their own health data,
with consent, for one meal, and for that data to disappear afterwards.

## How it works
1. **A guest invitation belongs to one meal.** It names a day and a meal slot of the week
   plan (`MealSlot`, default dinner) and is created on `/week` for that day ("Gäste
   einladen"); the "Today for" sheet links to the week plan. No new tab,
   page or event concept: the dinner is the week-plan slot.
2. **Link like the other secrets.** `/guest/{token}`: 24 random bytes, only the SHA-256 hash
   stored (constant-time compare), `noindex`, `no-referrer`, `[AllowAnonymous]` on exactly
   this GET and POST, antiforgery on the form, `LoginThrottle` on the POST. One link per
   meal; it expires at the end of that day (household time zone) or when the host ends it.
   At most `Portions.MaxGuests` answers per link.
   The host shows it as a QR code to scan or shares it (`InviteCode.razor`), once after making it.
   The link says whose household it is, whoever is signed in on the device
   (`GuestHousehold`): the page and its forms use that household's stores, an error page
   after them does not.
3. **Stored in the host household.** `guest-invites.json` in the household folder
   (`{ id, tokenHash, day, meal, createdBy, createdAt, endsAt, answers: [personId], partyBefore }`), built
   through the household's stores like every other store (ADR 0027, ADR 0036). Each answer
   is a `PersonProfile` in `profiles.json` with a new optional `Guest` record
   (`{ inviteId, day, meal, keep, editHash }`). So the verdict, "Today for", the shopping
   list and the menu read a guest exactly like a person: no second rating path, no second
   people list.
4. **The guest joins the party.** On save, the guest's id is added to the party of every
   dish planned for that day and slot (a group key or `alle` becomes the explicit ids plus
   the guest), and the guest appears as a chip in "Today for" on that day. The invitation
   remembers each dish's original party key (`partyBefore: { plannedMealId: key }`); when
   the last guest is withdrawn or deleted, a dish whose party is still "original plus
   guests" gets its original key back, so a group or `alle` keeps following later changes
   to the household. A dish whose party the host changed by hand in between keeps that.
   A dish planned for that meal after the guests answered (by hand, "Fill the week", the
   freezer, the app or a vote) or moved into it is seated the same way (`GuestHost.Plan`,
   `GuestHost.Move`); planning a dish again is the host's new choice of its own party. A dish
   moved out of the meal takes its own party back and joins the guests of its new meal. A guest is
   never a diary subject and has no settings page of their own.
5. **The form shows nothing of the household.** Host's first name, date and meal, the
   fields (name, histamine and lactose switches, the grouped allergy and diet picker
   `TraitFields` with "avoid traces too" per ticked allergen (`TraceFields`, counts for the
   host's scanned products), "don't like" words), a privacy note and two switches: consent (required)
   and "keep for next time" (optional). No recipe, no other guest, no household person.
   Language: the guest's browser language among the supported ones, else the host's.
   After sending, a cookie with a random edit secret (hash in `Guest.editHash`) lets the
   same device change or withdraw the answers until the link ends.
6. **Deleted the day after.** A guest whose day is over is filtered out of every read at
   once and removed with the ended invitation by the next write to the household's people
   or invitations (and at startup, in every household), so no new background job is needed, unless
   the guest switched on "keep" and the host confirms on the person list; then `Guest` is
   cleared and they become a normal person. Past plan entries keep their party key; an id
   that no longer exists is ignored when the key is resolved (the day is in the past and
   no longer re-rated). Backups roll over after 14 days (operations.md); the privacy page
   says so.
7. **Menu for everyone is a suggestion into the plan (21c).** Starter, main and dessert
   (categories `vorspeise`, `hauptgericht`, `dessert`, ADR 0012) Green or Yellow for the
   whole party, strictest verdict as today (Green first, then "Mit Anpassung", then
   "Ungeprüft", ADR 0074), offered in the guest strip of that meal and
   written as normal `PlannedMeal`s; the shopping list follows the plan as it does now.
8. **Guests are not households.** Nothing here creates an account. A guest who wants the
   app gets an invitation through wish 17c.

## Consequences
- People added with "+ Person" in "Today for" keep working; they stay normal people unless
  the host adds them through a link. Old `profiles.json` files read unchanged (`Guest`
  missing = normal person).
- One new household store and one more unauthenticated page; both follow existing patterns
  (hash, expiry, throttle), and the isolation tests of 17d cover them.
- Health data of third parties enters the household: consent on the form, deletion the day
  after, privacy page text and the "who sees it" line are part of 21b, not later.
- `AudienceResolver` must ignore unknown ids (verify and test in 21b).

## Rejected alternatives
- **Host types the guest's data (today's sheet) only**: no consent, often wrong, and it
  never goes away. Stays as the quick path, the link is the accurate one.
- **Guest account or passkey**: far too heavy for one dinner; 17c covers people who want
  the app.
- **A separate guests list or `guests.json` apart from people**: every reader (verdict,
  "Today for", shopping list, menu) would need a second path. A dated marker on the person
  keeps one list.
- **A public menu page for guests to vote on**: republishes recipe texts (rejected
  `share-recipe-link`); voting is wish 31.
- **Signed link without a stored record (HMAC with expiry)**: cannot be ended early and
  needs a new signing secret; a stored hash is what the other links already do.
