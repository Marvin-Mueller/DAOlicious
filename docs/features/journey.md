# Culinary journey: a dish from another country each week

The recipe list shows one card, "Weltreise", with this week's country and dish. It leads to
`/journey`: a world map that fills with the countries the household cooked, this week's dish and
every dish by continent.

## How it works
1. **The dishes are our own.** 52 recipes, one per country, written for DAOlicious in
   `ingest/daolicious_ingest/journey.json`. A household's own recipes cover few countries, and
   the project publishes no third-party recipe texts. They are not test-cooked, and the recipe page
   says so. Where a country's best-known dish is built on tomato, pulses or soy sauce, the list
   takes another of its dishes, so most of the journey suits the default profile.
2. **They are ordinary recipes.** `journey.py` stores them at the start of the app (`rerate.py`) as `journey-<country>` with `origin = "journey"`. The scorer rates them, the
   rules stamp re-rates them, the translation job translates them. A changed text is written again;
   a recipe that leaves the file goes unless a household took it.
3. **A reserved household holds them.** They are members of the household `journey`
   ([ADR 0036](../adr/0036-households-as-tenants.md) decision 5), so no list, search or
   "Woche füllen" shows them. `JourneyRecipeQuery` lets a single one open anyway.
4. **Doing something takes the recipe.** The first form with its id under `/recipes`, `/week`,
   `/shopping`, `/diary` or `/today`, or a form of its own page (editing it), adds the household's
   membership (`UseJourneyTaking`); from then on it is one of its recipes, and the journey shows it
   with the household's own version and homemade parts (rated in the background). While the recipe
   DB cannot be read, the form goes through and the dish stays untaken. Restoring an export takes
   its journey recipes again.
5. **Cooked is read, not stored.** A country counts from the first "How was it?" answer, stars or
   diary meal with its recipe. Changing an answer or stars keeps the first day. Planning is not
   enough. Diaries follow
   [ADR 0025](../adr/0025-food-diary.md): only the ones the account may see count, so
   progress and the week's dish can differ between two accounts of a household.
6. **The week's dish is computed** (`JourneyWeek`): a fixed order per round of 52 weeks, the same for
   everyone. A dish that was cooked in an earlier week, does not suit the household's usual party or
   was deleted is replaced by another one, stable for the week. "Today for" changes the shown rating, not the dish.
7. **The map is drawn ahead of time** by `scripts/journey-map/build.cjs` from Natural Earth (public
   domain) into `Journey/world-map.json`. It loads nothing from elsewhere. Small countries get a dot.

## Limits
- A household with a recipe DB of its own (the agent's demo household) has no journey.
- A deleted dish is left out of the journey while it is in the trash.
- Deleting a taken recipe for good (7 days after "Löschen") also removes its answers and stars, so
  its country is open again unless a diary meal still names it.
- No badges, streaks or reminders: a week without the dish is fine.
- In the native app the page opens in the browser.

## Adding a country
Add the recipe to `journey.json` (with its `region`), run the map script, add
`Journey.Country.<code>` to the locales.

Not the same: the backlog's `travel-dishes`, which is about ordering abroad.
