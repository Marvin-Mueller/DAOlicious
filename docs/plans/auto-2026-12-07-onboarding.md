# First-visit setup (onboarding)

Status: built · 2026-12-07 · origin: automatic (backlog `onboarding`, score 2.0)

## Problem and benefit

On a fresh start the only person is the built-in "Standard" with both intolerances. A new
household sees "Standard" under "Today for" and has to find Settings → People on its own
before the traffic light means anything for them. A short question on the recipe list
("What's your name, what don't you tolerate?") makes the rating personal in one step, and
only then offers the tour.

## Alternatives considered

- **A separate setup page / redirect on first visit**: interrupts people who opened the
  app to cook and adds a page to the navigation (breadth with guidance: hook into the
  existing flow). Rejected.
- **Per-browser only (cookie)**: the people are server state shared by the household; once
  someone named the person, nobody else needs the question. The card follows the server
  state; only "Later" is per browser.
- **Full profile form in the card** (diet, allergies, strictness): too long for a first
  card; those stay in Settings and the hint says so.

## Design

- `Profiles/FirstSetup.cs`: `Untouched(people)` = exactly the built-in person
  (`id = standard`, name `Standard`); `Pending` = untouched and no "Later" cookie
  (`dao-einrichten=spaeter`); `POST /einrichten` (name + two switches, antiforgery via
  `UseAntiforgery()`) renames the built-in person and keeps its id, so groups and the
  "Today for" cookie keep pointing at it; it only writes while the person is untouched, so
  a late post never overwrites a person set up in the meantime. `GET /einrichten/spaeter`
  sets the cookie.
- `Components/UI/SetupHint.razor`: the same quiet card as `NewsHint`/`DisclaimerHint`,
  with name field and the two switches the guest sheet uses (pre-checked, as "Standard"
  has both). Order on the list: disclaimer → setup → tour offer / news (one card at a
  time; `NewsHint` waits while setup is pending).
- Texts in `Locales/*.json` (`Setup.*`) for de, en, es, gsw-zh, gsw-be.

## Architecture

Web only (configuration in `profiles.json`, like the profile page). No domain change, no
ingest, no DB access; the runtime rating stays `VerdictRule` over the stored flags.

## Tests

`FirstSetupTests` (untouched rule, settings, card order before the tour, "Later" cookie
and foreign return URLs, saving keeps the id, empty name, no overwrite, antiforgery).
`NewsTests`/`DisclaimerTests` set the "Later" cookie where they test what follows. The E2E
first-visit flow dismisses the card when it shows (other tests may already have added
people on the shared demo app).

## Risks

Existing installations already have named people, so they never see the card. An
installation where someone deliberately keeps the name "Standard" sees the card until
"Later".

## Acceptance criteria

- Fresh app, note confirmed: the setup card shows, no tour offer yet.
- Saving names the person with the chosen switches, then the tour offer appears.
- "Later" hides it in that browser; a named person hides it for everyone.

## Out of scope

Diet and allergies in the card, a multi-step wizard, creating several people at once.
