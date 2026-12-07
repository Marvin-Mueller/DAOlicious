# Week plan

Marvin's wish (2026-12-07): "Essensplan und sowas". Backlog entries `week-plan` and
`week-plan-shopping` (`docs/automation/ideas.md`), feature map "Planning and shopping".

## Goal

Plan what is eaten on which day, for exactly the people at the table, and buy the week in
one tap. Flow: recipe → plan → shop → cook.

## Stage 1 (built)

- **Data**: `meal-plan.json` next to the DB (like `shopping-list.json`), store
  `Web/Planning/MealPlanStore`. One entry per planned dish: day, meal
  (breakfast/lunch/dinner), recipe id and title, and the "Today for" selection key
  (group id, person ids or `alle`) at the time of planning. Past days older than 28 days
  are dropped on the next change. Part of the daily backup.
- **Runtime rule unchanged** (ADR 0001): only the key is stored. The week page resolves
  each key with `AudienceResolver` and evaluates the recipe with `EvaluatedFor` (flags vs.
  settings). A deleted person falls back like the cookie does (default group, then
  everyone).
- **Page `/woche`** (tab "Woche" between recipes and shopping): Monday to Sunday, previous/
  next week, per day the dishes with meal, traffic light and party, "+ Rezept" per day
  (up to 28 days ahead, at most 9 dishes per day). Phone: one column; tablet/desktop:
  two or three columns of days.
- **Planning**: on the recipe page "In den Wochenplan" (day + meal, for the party chosen
  right above under "Today for"). From "+ Rezept" on a day, a short-lived cookie
  (`dao-plan`, 1 h) remembers day and meal: the list shows "Choose a recipe for …", the
  recipe page opens the form with that day preset, and planning returns to the week.
- **Week onto the shopping list** (`week-plan-shopping`): one button for the shown week,
  days from today on. Each dish is converted with `ShoppingList.FromRecipe` for its own
  party (substitute instead of original); a recipe planned twice is bought twice, and the
  list's merge adds up the amounts per unit. Entries carry their origin (`Batch`:
  null for a single recipe, `week:<monday>` for a week): sending a week again replaces its
  own entries and single-recipe entries of the same dish, never another week's.
- Planning the same dish on the same meal again for another party moves it to that party.
- **Offline** (ADR 0017): `/woche` is a stored page; planned recipes of today and later
  are prefetched (`data-offline-keep`). Changing the plan needs a connection, like adding
  to the shopping list. The offline page links to the plan.
- Tour `woche` (3 steps), changelog entry with tour link, texts in all Locales.

## Later (ideas)

- Move a dish to another day (drag on desktop, "move" sheet on the phone).
- Servings per dish and scaled amounts (needs `store-servings`).
- "Fill the week": suggest green recipes for empty days, varied categories (plain DB
  query + `VerdictRule`, no LLM at runtime).
- Leftovers: plan the same dish for the next day without buying again.
- Export the week as a calendar file (ICS).
