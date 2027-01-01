# Simpler structure: a start page "Today" and four tabs

Status: stage 1 built, the maintainer chose this direction on 2026-12-25 out of three.

## Problem

The app grew feature by feature. Five tabs, a "?" in every header and up to five buttons above a
page make a daily task longer than it has to be. No feature goes away; each one gets one place.

Taps from opening the app, counted on the phone:

| Task | Before | After |
|---|---|---|
| Cook tonight's planned dish | 2 | 1 |
| Log a complaint | 4 | 3 |
| Plan a dish for a day, from the week | 6 | 3 |
| Open the full diary | 1 | 2 |
| Open a restaurant | 2 | 3 |

The last two get longer on purpose: they are rarer than the first three.

## Fit

1. **Flow:** the day decides the order. "Today" (`/`) answers what we eat, how you are, and what
   else is there. The recipe list is the second tab (`/recipes`).
2. **Concepts:** no new term. The today card, the diary's mood card and the finds are the
   existing parts in a new place.
3. **Design system:** settings rows, buttons and cards that exist; one main action per card.
4. **Architecture:** only stored fields are read, nothing is rated at runtime (ADR 0001). This
   replaces the diary tab of [ADR 0025](../adr/0025-food-diary.md) and the eating-out tab
   of [ADR 0033](../adr/0033-eating-out.md); both pages and their data stay as they are.

## Where things go

| Part | Place |
|---|---|
| Today's dishes, vote, a shared cooking session, setup and news hints | Today |
| "How are you?" (good, with complaints), for the person whose phone it is | Today, and still the diary |
| Diary, eating out (allergy card first) | rows on Today |
| One idea a day: new find, journey dish or a fitting recipe | Today |
| Search, filters, new finds, shelves | Recipes |
| Adding a recipe | the one round button beside the tabs (links, photos, own recipes) |
| Journey, cookbook | tiles on Recipes (stage 3) |
| Time, people, nutrition | one strip under the recipe title (stage 2) |
| "How was it?", photos, voices, notes and versions, category and source | list "More about this recipe" (stage 2) |
| Print and budget of the week | "⋯" of the week (stage 3) |
| "Shop together" | the quiet symbol at the end of the market line, where it already takes no words |
| Product scanner in the shopping header | the round button (ADR 0095); products checked last are folded on its page (stage 3) |
| Help, tours, news | first row of the settings, no "?" in the headers (stage 4) |

## Stages

| Stage | Content | State |
|---|---|---|
| 1 | start page and four tabs, recipe list at `/recipes` | live |
| 2 | recipe page: fact strip, "More about this recipe" | live |
| 3 | week and shopping: two buttons, a sheet with fitting dishes per day, one button instead of "Fill week" and "Surprise me", a swipe (and a visible button) swaps a dish, tiles on Recipes; the cookbook card and the menu of an occasion or of a day with several dishes show the printed sheet itself | built |
| 4 | help in the settings, tours and README pictures | live |
| 5 | "Today" adapts by itself | built |

## Design notes for stage 1

- The four tabs always show, also when areas are off: Today and Recipes are never an area.
- Diary and eating-out pages keep Today active and lead back to it.
- "Good" and "With complaints" answer in place: the form says where it was sent from (`from=today`)
  and the answer goes back there.
- The idea rotates by the day, so it stays the same all day. Dishes that fit as they are come first,
  then those that need a swap; red ones never.
- Old links to the list with a query (`/?q=…`) are not redirected; saved links have to be renewed.
- The native app keeps its own first tab (the recipe list) until its shell gets the same four tabs.

## Tests

Core jobs in taps (`core-jobs.spec.ts`), the way to diary and eating out and back
(`diary-tab.spec.ts`), areas switched off (`FeatureAreaTests`, `feature-areas.areas.spec.ts`), and
the page sweeps (contrast, text size, sideways scroll) run on `/` and `/recipes`.

## Risks

- Habit: people look for the diary in the tab bar. The changelog item points at the new row.
- Offline: the service worker keeps both `/` and `/recipes`.

## Out of scope

Removing or merging features, the look of the pages (ADR 0085), the scan button (its own change), and a
"paste a recipe" button on the start page: pasting stays behind the round button.

## Design notes for stage 2

- A value the recipe does not have leaves no cell in the strip. "People" opens "Heute für", the
  energy opens the nutrition label as a sheet.
- "More about this recipe" shows only rows that have something in them; adding stays behind "⋯".
- Where a recipe comes from (own change, written, not test-cooked) stands under the list, never folded.
- A saved voice opens its row, because the post cannot jump there.

## Design notes for stage 3

- One button fills the week, and a dish nobody wants is exchanged with a swipe or through its "⋯"
  sheet (built, [features/week-fill.md](../features/week-fill.md)).
- The trip card keeps the row that opens the list by itself in the shop.
- Before the household's usual shopping day a finished proposal for the week is ready. The day is
  learned from past shopping trips. It shows as a proposal: planned dishes stay, and nothing goes
  on the shopping list before somebody accepts it. No push beyond the reminders people turned on.

## Eating out

Stays a row on "Today". The page keeps only the allergy card and the remembered restaurants; the
round button reads menus, and a menu links to the card in its language and to its restaurant. Kept
menus are folded under the restaurants.

## Design notes for stage 5

- No layout settings: nobody arranges tiles or tabs. Switching areas off stays the only choice.
- By time: today's dish leads; on the usual shopping day a slim row above it leads to the list while
  something is open. It keeps that place all day, so nothing moves in the evening.
- By use: rows of "Today" that are never tapped sink below the others; nothing disappears.
- The tabs and the round button never move.
- The order is worked out when the page is opened and stays while somebody looks at it, also when
  the page refreshes itself.
- An area nobody in the household has used for about two months gets one quiet line on "Today"
  with "Hide" and "Keep": one area at a time, never again after "Keep", and it says where to switch
  the area back on. Areas are switched per household (`FeatureAreaStore`), so the use of everybody in
  it counts. Never for what protects: verdicts and allergies.
