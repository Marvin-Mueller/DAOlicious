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

Rating, substitutes and the recipe collection are the core: no switch, the settings page
says so in one line.

## Where
- **Settings:** row "Areas" in the app section opens `/profile/areas`, one switch per
  area, costs as a dependent switch under shopping. A switch saves on its own.
- Today and Recipes are no areas, so the tab bar always shows; week and shopping leave it when
  they are off, diary and eating out leave the start page.

## A new household settles in
Since 2026-12-25 ([ADR 0099](../adr/0099-new-households-settle-in.md)). A new household starts with
the core: people and what they don't tolerate, recipes with their verdicts, the shopping list, and
eating out with the allergy card. The rest joins later, one part a day at most:

| Part | Joins by itself | Joins at once with |
|---|---|---|
| Diary with "How are you?" | first dish cooked, or after 1 week | the first entry |
| Week | 3 different dishes cooked, or after 2 weeks | the first planned dish |
| Nutrition | 5 different dishes cooked, or after 4 weeks | a score chosen for a person |
| Costs | never | the first paid price or a budget |
| "At home" beside the shopping list | never | the first thing at home |

- "Cooked" means answered after cooking (tolerated, stars) or logged as a meal.
- What joined today by itself is marked where it lives, that day only and without a sentence: the
  diary row carries the "New" badge, the week tab a dot.
- Beside "Show everything" five symbols show how far the household is: coloured = joined, pale = to come.
- The market line on the shopping page follows the same idea for everybody: it is there once a
  market is known; choosing one by hand is under "⋯".
- "Show everything" (end of the start page, and settings) ends it. A switch in the settings brings
  in one area. Links and "⋯" reach every page meanwhile.
- Households from before, and any household with stored data, are settled: nothing waits.

**Adding a feature:** decide which of these it is.
1. Core or protection (verdict, allergy, warning): always there, no rule.
2. Part of an area: joins with it, nothing to do.
3. Something of its own: show it once it has something to show, already filled in. If a new household
   has to wait for it, add one line to `SettlingRule.All` and one to the table above.
Never an empty part that asks to be set up, and no introduction that starts by itself.

## Rules
- Store: `feature-areas.json` (`FeatureAreaStore`), one record with the names of the areas
  that are off. No file = all on, unless the household is new.
- New page parts that belong to an area: wrap them in `<AreaGate Area="…">` or check
  `FeatureAreaStore` in the component.
- News and tours: their area comes from the page they point at (`/week`, `/shopping…`,
  `/eating-out…`, `/diary…`); cost and nutrition spots on other pages are listed by target
  in `News/NewsAreas.cs`.
