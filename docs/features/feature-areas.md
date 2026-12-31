# Switchable areas

Live since 2026-12-10 (the maintainer's wish, decision in [ADR 0078](../adr/0078-switchable-feature-areas.md)).

## What it does
A household chooses which big areas of the app it uses. What it switches off disappears:
the tab, its parts on other pages, its news and its tours. Its entries stay and come back
when it is switched on again.

| Area | Hidden when off |
|---|---|
| Week (`WeekPlan`) | tab, "Plan" and the dish vote on a recipe, the week parts of the "Today" card |
| Shopping | tab, "On the shopping list" on a recipe and "Shop the week" on the week plan, opened pantry items on "Today" |
| Costs (`Budget`, needs shopping) | cost lines on recipe and week, weekly budget, paid prices on the list |
| Eating out | row on "Today", "Tolerated it?" on "Today" |
| Diary | "How are you?" and row on "Today", "Cooked" on "Today", the diary link under "Tried it" |
| Nutrition | nutrition label on a recipe, score badges in the list, the score choice on a person, nutrition in the diary report and the nutrient gaps |

Rating, substitutes and the recipe collection are the core: no switch.

## Where
- **First start:** the setup card on the start page ("What's your name, what don't you
  tolerate?") ends with "What do you want to use?", one chip per area, all on.
- **Settings:** row "Areas" in the app section opens `/profile/areas`, one switch per
  area with its symbol instead of a sentence, costs as a dependent switch under shopping. A switch
  saves on its own; while one is off, a line says that its entries stay.
- Today and Recipes are no areas, so the tab bar always shows; week and shopping leave it when
  they are off, diary and eating out leave the start page.

## Rules
- Store: `feature-areas.json` (`FeatureAreaStore`), one record with the names of the areas
  that are off. No file = all on.
- New page parts that belong to an area: wrap them in `<AreaGate Area="…">` or check
  `FeatureAreaStore` in the component.
- News and tours: their area comes from the page they point at (`/week`, `/shopping…`,
  `/eating-out…`, `/diary…`); cost and nutrition spots on other pages are listed by target
  in `News/NewsAreas.cs`.
