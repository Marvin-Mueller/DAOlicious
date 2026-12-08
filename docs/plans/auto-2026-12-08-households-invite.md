# Invite another household (wish 17c)

Status: built (PR #325) · Date: 2026-12-08 · Origin: automatic (developer agent), Marvin's wish 17c
Stacked on 17b part 3 (#317, backup per household) and part 2 (#314, recipe memberships).

## Problem and benefit
Family and friends should get a household of their own (wish 17): their own people, lists,
plan and diary, and the recipes they import, without seeing ours and without us seeing
theirs. 17a decided how (ADR 0036), 17b made every store and the recipe DB household-aware.
What is missing is a way to create a second household at all: ADR 0036 decision 7 says
"creating a household is an invitation": an account of household one makes a link, whoever
registers a passkey with it becomes the first account of a fresh, empty household.

## Alternatives considered
- **A sign-up page for anyone**: needs sign-up limits and abuse handling first (wish 17f);
  rejected for now, the invitation is the only way in (as for people, ADR 0015).
- **The machine command creates households** (`invite --new-household`): useful for the
  operator, but Marvin works from the phone; the app's own invitation is the main way. The
  command can follow if needed.
- **Create the household when the link is made**: an unused link would leave an empty
  household behind (and in the backup). The household is created when its first passkey is
  saved instead.

## Fit
- **Flow:** inviting already lives on the household overview and the person pages
  (Settings, people, household and access are one thing, ADR 0015 amendment, #108). A new
  household is invited from the same place: one more choice next to "invite a person", only
  for accounts of household one. No new page, tab or menu item.
- **Concepts:** the existing invitation (one-time link, hash only, 7 days) gets two fields:
  the household it joins, and the name of a household it starts. No second kind of link.
  The household index is the `households.json` ADR 0036 decision 2 already named.
- **Design system:** the existing invitation card, link sheet and form controls.
- **Architecture:** everything household-specific stays in `Household/` (index, registry,
  invite rules); accounts stay the global index (`accounts.json`, decision 4).

## Design
- `Household/HouseholdIndex`: `households.json` in the data root, `{ id, name, directory,
  createdAt }`, id = 10 base32 characters, directory always `households/<id>` (an entry that
  names another folder is ignored, so a hand-edited index cannot point at household one).
- `HouseholdRegistry` builds a listed household's stores on first use (same file names in
  its folder) and keeps them; `Kept` lists household one plus every listed household, so
  the daily backup (17b part 3) carries them.
- `Invitation.HouseholdId` (null = household one, so old links keep working) and
  `Invitation.NewHousehold` (name). A person invited by an account joins the inviter's
  household; the new account's person is looked up in that household's people.
- `Household/HouseholdInvites`: who may start a household (accounts of household one), which
  invitations an account sees and may end (its household's, or its own), and `Join`, which
  creates the fresh household when the passkey is saved.
- `UnknownHouseholdMiddleware`: an account whose household is gone is signed out instead of
  every page failing (ADR 0036 amendment, precondition for 17c).
- Overview and person pages list only the household's accounts and invitations.

## Stages in this PR
1. Done: index, registry, invitations with household, join on passkey save, sign-out for
   an unknown household, overview and person pages filtered by household, unit tests.
2. Done (ADR 0036 amendment preconditions): import jobs carry the household that started
   them (link import and saved drafts pass `--household`; the import page lists only the
   household's jobs); import drafts live per household (household one's stay next to the DB,
   further ones in `households/<id>/import-drafts`); requests with an extension or app token
   work on that account's household (`UnknownHouseholdMiddleware` pins it before endpoint
   parameters are bound), a token of a gone household gets 401.
3. Done: the public shopping share link finds its household (the request's first, then
   every kept household in turn; few households, so no `links.json` index for now). Open:
   recipe photos of further households in their folder (photo names are random and follow
   the household's extras, so nothing is shown across households today).
4. Done: "Other households" on the household overview (Settings), only for accounts of
   household one: name field, one-time link (shared `InvitationLink` component with the
   person invitations), open links with "End"; the invitation page says which household is
   started; help question, changelog fragment with a spot, E2E in `accounts.spec.ts` on
   `handy` (the new account sees none of household one's people or accounts and cannot
   start households itself).

Known limit: recipe photos of further households still go to the shared photo folder next
to the DB (random names, reachable only through the household's own recipes and extras);
moving them is left for 17d with the isolation tests.

## Test strategy
Unit tests for the index (create, folder, hand-edited entry ignored), the registry (lazy,
same instance, kept), invitations (household carried, home written as none, new household
carries only its name), join (fresh household only on save, unknown household refused) and
the rules (who may start, which invitations an account sees). E2E with two households in
stage 2.

## Risks
- **Data crossing households** is the main risk: every place that reads accounts or
  invitations across the app was checked (`All()` vs `OfHousehold`), import jobs, drafts and
  tokens resolve their household; the share link and photos (stage 3) remain, so the
  feature is not reachable before that.
- **Empty households from failed sign-ups**: a passkey that cannot be saved after the
  household was created leaves an empty folder; harmless, cleaned up with 17f (delete a
  household).

## Acceptance criteria
- An account of household one can create a link for a new household; nobody else can.
- Registering with it creates exactly one new household; the new account sees none of
  household one's data, and household one sees none of the new one's.
- Invitations made inside the new household join it.
- Backup includes the new household.

## Out of scope
Sharing recipes between households (17e), deleting a household, sign-up limits and the
public-readiness work (17f), isolation architecture tests (17d).
