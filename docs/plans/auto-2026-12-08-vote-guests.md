# Guests vote too (wish 31c)

- Status: built, in review
- Date: 2026-12-08
- Origin: automatic (developer agent), wish 31c in `docs/automation/ideas.md`
- Stacked on #308 (31b, vote on tonight's dish)

## Problem and benefit
The vote on tonight's dish (31b, ADR 0050) counts only the household's party. Guests who
answered tonight's invitation link (21b, ADR 0047) eat the dish too, but neither their
settings nor their wishes reached the vote. ADR 0050 decision 8 already promised that guests
vote through their invitation link.

## Alternatives considered
- **Write guests into the vote's party key when they answer:** a guest who withdraws would
  need a second write path, and the key would no longer be the household's own. Rejected:
  guests are added when the vote is read.
- **Let the household's devices pick for guests (like for a child):** the guest answered on
  their own phone and has a page of their own; a host picking for them would override them.
- **A public vote page:** recipe pages are never public (rejected `share-recipe-link`).

## Fit
- **Flow:** no new page or tab. The ballot appears on the guest's existing invitation page
  under the thank-you, only while a vote on that day and meal runs; the household side stays
  the "Today" card.
- **Concepts:** reuses the vote store, `VoteCount`, the guest party rule of ADR 0047
  (`GuestParties.Next`) and the guest link's edit cookie. No new store, no new setting.
- **Design system:** the vote rows of `today-vote.css` and `PlanMealMeta`; one hairline
  rule in `guests.css` sets the section apart.
- **Architecture:** `Guests/VoteGuests` (service) joins the two stores; `VoteEndpoints.Cast`
  is shared by the household post and the guest post; `GuestHost.Seat` seats guests at a dish
  planned after they answered. Runtime only reads stored flags.

## Design
- `VoteGuests.PartyOf(vote)`: household party of `vote.PartyKey` plus the guests who answered
  the invitation of `vote.Day`/`vote.Meal`. Used for candidates at start, the verdict per
  candidate, who has voted, completeness and counting.
- Household voters (`VoteEndpoints.Voters`) never include guests.
- `POST /gast/{token}/wahl` (anonymous, antiforgery, throttle check, edit cookie): a ballot
  as the guest this device answered as. Only a candidate that suits the whole table counts.
- Guest page: titles with the guest's own traffic light ("für dich"), no links, "1 von 3
  haben gewählt", after the end "Entschieden: Es gibt …".
- Winner: planned for the household party, then `GuestHost.Seat` adds the guests and
  records the party from before, so a guest who withdraws gives the dish its own party back.
  The "Today" card recognises the dish with or without guests (`VoteGuests.IsPartyOf`).

## Test strategy
- Unit: `VoteGuestsTests` (party with and without guests, withdrawal, voters, guest ballot
  only for a fitting dish, the guest's last ballot decides and seats them, `Seat` without an
  invitation).
- E2E (`vote.fresh.spec.ts`, phone): a guest answers tonight's link, the household starts
  the vote, the guest picks on the invitation page, the household decides, the guest sits at
  the dish and sees the result. The fresh specs that plan today's meals no longer race:
  the vote specs remove only tonight's dinner and never vote for the dish `freezer.fresh`
  plans, and `plan-budget.fresh` plans a red dish the vote never suggests.

## Risks
- Guest names show in the household's "Gewählt: …" line: the host invited them, as in the
  week plan's guest strip.

## Acceptance criteria
- A guest of tonight sees and can use the ballot on their page; their pick counts; the
  household cannot pick for them; the decided dish has the guest at its table.

## Out of scope
- Guests starting a vote or pressing "Jetzt entscheiden".
- Seating guests at dishes planned by hand after they answered (see "Ideas for later" in
  the PR).
