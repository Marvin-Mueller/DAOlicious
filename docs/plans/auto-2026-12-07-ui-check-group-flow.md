# UI check covers groups (automatic)

Status: built · 2026-12-07 · origin: developer agent, backlog entry `ui-check-group-flow`
(UX walkthrough 2026-12-07).

## Problem and benefit

The flicker check `.claude/skills/check-ui/interaction.cjs` clicks the main flows and reports
full reloads and layout shifts. Its group flow no longer ran: "Open group" was reported as
"skipped (element missing)" on every run, so changes to the group page went unchecked.
The backlog entry blamed the collapsed "Add group" section (#67); by now groups have their own
page (`/profile/gruppe/{id}`), and the real cause is that a fresh demo seed has one person,
and groups (and the "Add group" row) need at least two.

## Alternatives considered

- Seed a second person and a group in `seed_demo.py`: would break the first-visit setup paths
  of the same script (they need exactly one person, "Standard") and change the demo data the
  screenshots and E2E tests rely on. Rejected.
- Open the "Add group" section first, as the entry suggested: the section no longer exists.

## Design

Four paths at the end of the list (after the setup and shopping paths, so those still see one
person): "Add person" (Robin), "Add group" (both people), "Open group", "Save group" (open the
first group from the overview, save it unchanged). Each reports reload, scroll and layout shift
like the other paths.

## Architecture

Tooling only (skill script); no app code, no runtime change.

## Test strategy

Ran the script against a fresh demo seed: all paths calm, the four new ones with
`fullReload=false cls=0`, "Open group" no longer skipped.

## Out of scope

Deleting a group (destructive, has its own confirmation flow).
