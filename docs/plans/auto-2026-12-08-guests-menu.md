# Plan: menu for everyone (wish 21c)

- Status: built (automatic, developer agent), 2026-12-08
- Origin: Marvin's wish 21c in `docs/automation/ideas.md`; design
  `docs/plans/auto-2026-12-08-guests-design.md` (stage 21c), ADR 0047
- Stacked on #284 (guests fill in themselves, wish 21b)

## Problem and benefit

With guests at the table, the host has to find dishes that suit everyone: today that means
switching "Today for" to the whole table and browsing course by course. Once guests have
answered, the app already knows the whole party, so it can plan a starter, a main dish and
a dessert that are Green or Yellow for everyone in one tap; the existing "Add the week to the
shopping list" then buys for it.

## Alternatives considered

- **A menu page of its own** (occasion with courses): a second planning concept next to the
  week plan; occasions with timelines are wish 33 and build on this.
- **Only Green dishes**: with several intolerances at one table, Green-only is often empty;
  Yellow (marked substitutes) is the app's normal "fits with a swap". Green still comes first.
- **Ask which courses** (sheet with checkboxes): one more step for a rare need; courses the
  meal already has are skipped, and a dish can be removed with the existing ×.

## Fit

1. **Flow**: the guest strip (`PlanGuests`, the design-system pattern "something attached to
   this meal") gets one secondary button once someone has answered. No new page or setting.
2. **Concepts**: courses are the existing recipe categories (`vorspeise`, `suppe`, `salat`,
   `hauptgericht`, `dessert`, own categories included via `RecipeTags.Effective`); the dishes
   are normal plan entries; the guests join them through `GuestHost.Rejoin` exactly like the
   dishes planned by hand, so withdrawing gives every dish its party back.
3. **Design system**: existing button and `Notice`; one margin rule in `css/guests-menu.css`.
4. **Architecture**: `Guests/GuestMenu.Suggest` is pure runtime logic over the list already
   evaluated for the table (ADR 0001), next to `WeekFill`, whose stable shuffle and
   main-ingredient set it reuses. The endpoint lives with the other guest posts.

## Design

- `POST /woche/gaeste/menue` (antiforgery like all forms): party = household people of
  "Today for" plus the invitation's guests; list query with their settings (Red kept, so a
  planned dish that is Red for the table still fills its course; deleted recipes left out);
  `GuestMenu.Suggest(list, extras, plan, day, meal)` (never suggests Red; `OpenCourses` 0
  means the meal is complete) and `GuestHost.PlanMenu(invite, dishes, ownKey)` adds the dishes for the own party under the
  household gate, then rejoins the guests. Redirect to the week with
  `menue=<invite id>.<n | voll>`; no parameter when the invitation became past or disappeared.
- `GuestMenu.Suggest`: per course not yet in the meal, Green before Yellow, then the course's
  best category (starter before soup before salad), stable by day and meal; none planned that
  day; avoids main ingredients of the other dishes of the meal while possible.
- Guest strip of that invitation, right under the button (the enhanced post keeps the scroll
  position, so a notice at the top of the week would be out of view): "n courses planned for
  everyone" with the hint to the shopping button, "this meal already has every course", or
  "No suitable menu found" for the open courses with a next step.

## Test strategy

`GuestMenuTests` (order, skipping courses and the day's dishes, variety, own categories,
determinism), `GuestInviteTests` (planned dishes carry host and guest, party restored when
the guest leaves, past meals refused), E2E `plan-guests.spec.ts` on the phone (suggest after
the guest answered, the dish appears with the guest at its table).

## Risks

- Demo and small households have few starters and desserts; the course then stays open and
  the notice says so.
- The party is "Today for" at the moment of the tap; a host who plans for someone else first
  switches "Today for", as with "Fill the week".

## Acceptance criteria

- Never a Red dish for anyone at the table; Green preferred.
- The dishes appear in the meal with host and guests as their party; the guests leave them
  when they withdraw.

## Out of scope

Prep timelines and occasions (wish 33), drinks, voting (wish 31).
