# Start page "Today" and four tabs

Live since 2026-12-31 (the maintainer's choice of 2026-12-25 out of three). The day decides the order:
"Today" (`/`) answers what we eat, how you are and what else is there. It replaces the diary tab of
[ADR 0025](../adr/0025-food-diary.md) and the eating-out tab of [ADR 0033](../adr/0033-eating-out.md).

## Where things go
Every feature has one place. A new one goes into one of these, never into a new tab or a header button.

| Part | Place |
|---|---|
| The one field ([one-field.md](one-field.md)) | top of Today, and of the recipe list |
| Today's dishes, vote, a shared cooking session, setup and news hints | Today |
| "How are you?", for the person whose phone it is | Today, and the diary |
| Diary, eating out (allergy card first, then remembered restaurants) | rows on Today |
| One idea a day: new find, journey dish or a fitting recipe | Today |
| Search, filters, new finds, shelves, tiles for journey and cookbook | Recipes (`/recipes`) |
| Adding a recipe, scanning a product, a menu or a receipt | the one round button beside the tabs |
| Time, people, nutrition | one strip under the recipe title |
| "How was it?", photos, voices, notes and versions, category and source | "More about this recipe" |
| Print and budget of the week | "⋯" of the week |
| Help, tours, news | first row of the settings |

## Rules
- Tabs: Today, Recipes, Week, Shopping, and the round button at the right. They never move. Today and
  Recipes are never an area, so they always show; diary and eating out keep Today active and lead back to it.
- Goal in taps from opening the app: cook tonight's dish 1, log a complaint 3, plan a dish for a day 3
  (`core-jobs.spec.ts`). The full diary (2) and a restaurant (3) take one more on purpose: they are rarer.
- "Good" and "With complaints" answer in place: the form says where it was sent from (`from=today`).
- The idea rotates by the day and stays the same all day. Dishes that fit as they are come first, then
  those that need a swap; red ones never.
- On the usual shopping day a slim row above the dish leads to the list while something is open, all day.
- The order is worked out when the page is opened and stays while somebody looks at it. What nobody uses
  sinks or is offered for hiding: [feature-areas.md](feature-areas.md), "Nobody uses it".
- A recipe value that is missing leaves no cell in the strip, and "More about this recipe" shows only rows
  that have something in them; adding stays behind "⋯". Where a recipe comes from is never folded.

## Deliberately not
- Settings to arrange tiles or tabs.
- A "paste a recipe" button on Today: pasting stays behind the round button.
- Redirects from old list links with a query (`/?q=…`).
- The same tabs in the native app, until its shell gets them: its first tab is the recipe list.
