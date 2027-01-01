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
- **Settings:** row "Areas" in the app section opens `/profile/areas`, one switch per
  area with its symbol instead of a sentence, costs as a dependent switch under shopping. A switch
  saves on its own; while one is off, a line says that its entries stay.
- Today and Recipes are no areas, so the tab bar always shows; week and shopping leave it when
  they are off, diary and eating out leave the start page.

## A new household settles in
Since 2026-12-25 ([ADR 0099](../adr/0099-new-households-settle-in.md)). A new household starts with
the core: people and what they don't tolerate, recipes with their verdicts, the shopping list, and
eating out with the allergy card. The rest joins later, one part a day at most:

| Part | Joins by itself | Joins at once with |
|---|---|---|
| Diary with "How are you?" | the day after the first dish cooked, or after 1 week | the first entry |
| Week | the day after 3 different dishes cooked, or after 2 weeks | the first planned dish |
| Nutrition | the day after 5 different dishes cooked, or after 4 weeks | a score chosen for a person |
| Costs | never | the first paid price or a budget |
| "At home" beside the shopping list | never | the first thing at home (also the first shopping, which goes home by itself), or an open walk along the shelves |

- "Cooked" means answered after cooking (tolerated, stars) or logged as a meal.
- Parts join by themselves overnight, never in the middle of a day.
- Places where a waiting part gets its first entry stay (`AreaGate WayIn`, `FeatureAreaChoice.Offers`):
  scanning or photographing a dish, noting paid prices, the week's budget,
  the score on a person.
- What joined today by itself is marked where it lives, that day only and without a sentence: the
  diary row carries the "New" badge, the week tab a dot.
- On the start page one symbol per area that joins later stands beside "Show everything": coloured =
  joined, pale = to come, left out once switched off. They lead to the switches.
- The market line on the shopping page follows the same idea for everybody: it is there once a
  market is known; choosing one by hand is under "⋯".
- "Show everything" (end of the start page, and settings) ends it. A switch in the settings brings
  in one area. Links and "⋯" reach every page meanwhile.
- Households from before are settled, also with nothing but their people: nothing waits.

**Adding a feature:** decide which of these it is.
1. Core or protection (verdict, allergy, warning): always there, no rule.
2. Part of an area: joins with it, nothing to do.
3. Something of its own: show it once it has something to show, already filled in. If a new household
   has to wait for it, add one line to `SettlingRule.All` and one to the table above.
Never an empty part that asks to be set up, and no introduction that starts by itself.

## Nobody uses it
Since 2026-12-31. The start page adapts to what a household uses; nobody arranges anything.
- **Sinks:** the row of diary or eating out goes below the other one after 4 weeks without use. The
  order is the same all day, so nothing moves while somebody looks. Tabs and the round button never move.
- **Suggestion:** after 2 months without use one quiet line at the end of "Today" asks about one area:
  "Keep" (never asks again) or "Hide" (with undo, and where to switch it on again). Only diary, week and
  shopping, and one question a day at most. Never eating out, because it holds the allergy card, and never costs or nutrition, which
  only show on other pages.
- **What counts:** a page opened or something saved, by anybody in the household, and what the area
  holds from these 2 months wherever it was entered. Pages stored ahead, what a script looks up,
  pages for people without an account and automated checks do not count. The native app counts when it syncs, so it rather asks too late than hides something in use.
- **Time away:** after 2 weeks or more without anybody in the app (holiday, illness) the clock goes on
  where it stopped, so nobody comes home to a question.
- **What is stored:** `area-use.json` (`AreaUseStore`): per area the last two days of use and whether it
  was kept, since when it is there, the last day anybody used the app and the last day a question was
  answered. No person, page or time. Counting starts with this version; an area that joined later gets
  its own two months. Switching a hidden area on again keeps it for good.

## Rules
- Store: `feature-areas.json` (`FeatureAreaStore`), one record with the names of the areas
  that are off. No file = all on; a new household gets one when it is created.
- New page parts that belong to an area: wrap them in `<AreaGate Area="…">` or check
  `FeatureAreaStore` in the component.
- News and tours: their area comes from the page they point at (`/week`, `/shopping…`,
  `/eating-out…`, `/diary…`); cost and nutrition spots on other pages are listed by target
  in `News/NewsAreas.cs`.
