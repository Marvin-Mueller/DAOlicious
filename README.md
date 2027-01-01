<p align="center">
  <img src="docs/assets/logo.png" width="80" height="80" alt="DAOlicious logo">
</p>

<h1 align="center">DAOlicious</h1>

<p align="center">
  <strong>Recipes, planning and shopping for households with food intolerances.<br>
  Rated per person, and every verdict shows why and what to swap.</strong>
</p>

<p align="center">
  <a href="https://github.com/Marvin-Mueller/DAOlicious/actions/workflows/ci.yml"><img src="https://github.com/Marvin-Mueller/DAOlicious/actions/workflows/ci.yml/badge.svg?branch=master" alt="CI"></a>
  <a href="https://github.com/Marvin-Mueller/DAOlicious/actions/workflows/deploy.yml"><img src="https://github.com/Marvin-Mueller/DAOlicious/actions/workflows/deploy.yml/badge.svg?branch=master" alt="Deploy"></a>
  <a href="LICENSE"><img src="https://img.shields.io/github/license/Marvin-Mueller/DAOlicious?color=2F6B4A" alt="License: AGPL-3.0"></a>
  <img src="https://img.shields.io/badge/.NET-11-512BD4?logo=dotnet&logoColor=white" alt=".NET 11">
  <img src="https://img.shields.io/badge/Python-3.12%2B-3776AB?logo=python&logoColor=white" alt="Python 3.12+">
</p>

<p align="center">
  <img src="docs/assets/screenshots.png" alt="DAOlicious on the phone: recipe list rated for the people at the table, and a recipe page with its substitute, light and dark" width="100%">
</p>

DAOlicious is a recipe app for households where people live with **food
intolerances, allergies or diets**: histamine, lactose, fructose and sorbitol, the 14 EU
allergens, vegetarian or vegan, and plain dislikes. Every person gets their own profile.
You import recipes from anywhere, and each one gets a traffic light for exactly the
people you cook for today, with the reason and what to swap. From there the app follows
the everyday flow: plan the week, shop, cook, and keep a diary of how it went.

The name comes from **DAO** (diamine oxidase), the enzyme that breaks down histamine
and that is often lacking in histamine intolerance, where the project started.

## Features

**Rate**
- **Traffic light per person.** 🟢 *Suits* as written, 🟡 *With changes* using clearly
  marked substitutes, 🔴 *Doesn't suit* when a load-bearing ingredient is the problem
  (tomato in shakshuka, the broth of a soup) and cannot sensibly be replaced, or when
  three or more ingredients would go without a substitute. A recipe with a line we have no
  data on is never *Suits*: it is 🟡 *Unchecked* and names that line.
- **Every verdict explains itself.** Each problematic ingredient is listed with the
  reason, a substitute and where to find it in the shop; one tap on the substitute shows
  how much to use, where it works and the other options. Lines we know nothing about are
  named too, instead of passing silently. No black box. Short articles with
  public sources explain the background ("why matured foods?", "what is DAO?", "how much
  lactose is fine?", allergens and "may contain", FODMAP, salicylates, nickel), one tap
  behind the reasons and listed in the help, plus a first cooking course path ("low-histamine
  cooking: the basics") that ticks off as you cook.
- **Per person, not per app.** Histamine and lactose intolerance, fructose and
  sorbitol, low FODMAP (all six groups, one by one if you like), salicylates, nickel, the 14 EU allergens plus single tree nuts, pine nuts, buckwheat, and wheat and rye apart from gluten, pork, red meat (alpha-gal), pollen allergy cross-reactions (birch, grass, mugwort, ragweed), latex cross-reactions (banana, avocado, kiwi, chestnut) and alcohol,
  nightshades and legumes (all, or pea, lentil, chickpea and bean one by one), diets (pescatarian, vegetarian, vegan), dislikes, "small
  amounts are fine" and "I do tolerate it" exceptions from your own experience (also up to an amount per
  serving, suggested from the diary). Set it up with one sentence ("coeliac, no nuts, vegetarian")
  or a photo of an allergy card, and confirm each setting it proposes.
- **The adapted recipe.** Switch between *Original* and *Adapted*: the substitutes go
  into the ingredient lines with scaled amounts and are named in the steps.
- **Homemade counts.** Say that your own stock, pesto or dough stands in for the bought one,
  and every recipe with that ingredient is rated with what is really in yours.
- **One pot, two portions.** When only some at the table avoid an ingredient that goes in
  late, "Why?" says before which step to take their portion out, and the recipe remembers it. Cooking mode reminds you at that step.
- **Our version.** Edit a recipe from the web the way you really cook it and keep it as
  *Our version*: rated like any recipe, followed by the list, cooking mode, plan and shopping list,
  with the original one tap away.
- **Today.** The app opens with today's dish and starts cooking in one tap; the diary, the allergy
  card and one idea for the day are right below.
- **Cooking for.** Pick who is eating today, add a guest in one tap, and every list,
  amount and substitute follows the strictest verdict at the table. Children get an age
  group and count as part of a portion, so amounts fit a family. Guests can also fill
  in what they can't eat themselves, through a link for one meal of the week plan, and
  the plan suggests a starter, main dish and dessert that suit everyone at the table.
- **Check an ingredient.** Type it into the search and see at once what it means for
  each person.
- **What can I eat?** A page per person sorts the ingredients of your own recipes into suits,
  depends (say, "up to 50 g per serving") and better not.
- **Nutri-Score and balanced plate.** Each person picks which score the recipe list
  shows, computed at import for the original and the substituted recipe.

**Collect**
- **One scan for anything.** A round button beside the tabs opens the camera, on a phone over the whole
  screen; paste and the photo library are right there. Barcode, ingredient list on a package, recipe, menu, dish, ingredient, shopping list or
  receipt: the app works out what it is, asks when it is not sure, and never gives a verdict from a picture alone.
  The camera stays open for the next product or page, and a slow walk along fridge and cupboards fills the
  "At home" list.
- **Import from anywhere.** Any recipe page with schema.org markup, a photo or PDF of a
  printed or handwritten recipe, pasted text, a recipe told aloud and written down by the device itself,
  TikTok captions, screenshots of Instagram captions, the share
  sheet on the phone (on the iPhone also for screenshots, through a Shortcut), and a browser extension for Chefkoch and Swiss portals.
- **New finds.** At night the app can look for recipes on portals that do not forbid automated
  reading, and shows up to three that suit everyone (off by default, `Daolicious:Ingest:DiscoverRecipes`).
  A portal whose terms leave only private use open or that has none (Migusto, Swissmilk) is read only when the installation names it
  (`Daolicious:Ingest:PrivatePortals`), meant for an app that only people you know use.
- **From the web.** With the same option on, searching a dish by its name also shows up to five recipes
  from Fooby; a tap imports and rates one. The names are stored at night, so typing asks nobody.
- **Bring back a missed dish.** Name a dish nobody can have as it is, and the app drafts a version that suits
  (with a Claude key); say what was still missing after cooking, and the next version gets closer.
- **Where a recipe comes from.** Keep the name, photo and, if you like, the recorded voice of the person behind it.
- **Your collection.** Search while typing, filters, categories, favourites, notes,
  your own photos and videos, your own recipes, editing with re-rating. Photo shelves on
  top (fits today, quick, in season, cooked lately) and categories as photo tiles. "I still have"
  finds the recipes that use up what is left, those using most of it first.

**Plan, shop, cook**
- **Week plan** with a traffic light per dish, "Fill the week" with green dinners after everyone's taste, a swipe for another dish,
  dishes you can move to another day, cooking ahead for later days and the freezer
  (bought once), frozen portions kept under "At home" and offered first when you plan a
  day, histamine hints for leftovers and fresh fish, roughly what the week's shopping
  costs from the prices you paid (with a weekly budget, "Fill the week" takes the cheaper
  dishes and stays within it), and occasions (Christmas at 18:30) with a prep
  timeline counted back from the serving time. Print the days as a menu, in a
  design for the occasion or one you describe: an overview,
  a sheet per recipe with the substitutes in place, and the shopping list. Opt in to one push a day at a time you pick
  ("thaw the salmon in the fridge tonight", "buy the fish for Thursday on the day") on
  the installed app. Can't decide? Vote on tonight's dish from
  three suggestions that suit everyone; invited guests vote through their link.
- **Your cookbook.** Print the favourites as a book with cover and contents, for yourselves or, without
  anything about your health, as a gift.
- **World journey.** The week plan suggests a dish from another country each week, and a
  world map fills in with what you have cooked.
- **Shopping list** that lists the substitute instead of the original, sorted by store
  department and in the order you walk each store (learnt from how you tick things off,
  offline too) and there at once when you open the app in the shop, once the phone may use its
  location (it stays on the phone), shared live with the household, sent to Bring! if you like, with your
  favourite markets (also your own shops that no chain search finds; several on one trip, each with its own section in its walking order, a suggested market per item from your own prices and products, the stops ordered by opening hours with one maps link through all of them, and what each market will cost), opening hours, the prices you paid (also read from a receipt's text, PDF or photo) and your usual product per item.
- **At home**: after shopping, the ticked-off items move there by themselves, with undo; the Shopping
  tab then knows what is in the cupboard, how much is left and since when a pack is open.
  What you cook leaves the cupboard by itself at the end of the cooking mode, with one tap to undo; portions left
  over are planned for the next day or go into the freezer. A product scanned in the shop goes in straight from its answer, with its package size, and
  "Cook with what's at home" lists the recipes the pantry covers, with what is still missing.
  Basics you always keep (oil, rice, lactose-free milk) go back on the list when they run out.
- **Check a product in the shop.** Scan the barcode (or type the number) and see whether
  it suits everyone you cook for and why, from the label's ingredients at Open Food Facts;
  an ingredient the app does not know makes it "not sure", never green. No list there?
  Photograph the label, check the text it read, and only then is it rated. A scanned product
  on your list ticks its line off and can be kept as your product for that item; when
  another one does not suit, the answer then names yours if it suits everyone. The
  products you checked last stay one tap away.
- **Nutrition per person**, one tap on the energy under the recipe's title, counted with the substitutes
  of the people you cook for, as an estimate from public tables.
- **In season**: a quiet leaf on recipes whose main ingredients come fresh from Switzerland
  this month, from public seasonal calendars; filter for it, and "Fill the week" prefers it.
  It never changes the traffic light.
- **Cooking mode** step by step: the screen stays on, one tap moves the cooking to another
  device with step and timers, a tablet shows the step large with its ingredients beside it,
  two people can share the steps on two phones, timers from the step text, the ingredients each step needs, the source's picture of a
  step where the recipe page has one, or your own photo of a step, and "How was it?" at the end
  (tolerated it, and one to five stars per person; sort by "Most stars"). Hands busy? Say "next"
  or "start timer", or let it read the step aloud; recognition runs only on the device.
- **Eating out.** An allergy card for the restaurant staff in six languages: what to
  leave out and what to ask, for everyone at the table, full screen and offline, and
  shared as an image, as text or on paper; below it, the words packs in that language
  print for what to avoid, for the shop abroad. A photographed menu, checked once, marks
  each dish "probably not" or "ask about X", including what kitchens often add; never
  "fine", because a menu names too little. Restaurants remember what each person had
  where and whether they tolerated it, shown before the next visit. Invited to someone's home,
  send a link with what to leave out, dishes that suit you and words for the shop; it names
  nobody and ends with the day of the meal.

**Look back**
- **Food and symptom diary** per person with hints about what often came before
  complaints, a report for the doctor and elimination phases, nutrition per meal and day
  with a CSV export for spreadsheets. Days marked with alcohol, painkillers, stress, the
  period or an infection are left out of the hints. In the low FODMAP test phase it walks
  one food over three days in rising amounts and writes the result you choose ("up to
  125 g milk") into your settings. Hints only, never a diagnosis.
- **Log by plate photo** (with a Claude key): today's planned and cooked dishes come first; a
  photo of the plate suggests up to three of your own recipes. Any other dish, also one in a
  restaurant, is estimated: you check its ingredients, answer what a photo cannot show ("is there
  cream in it?") and get its nutrition as a range. Never "fine", and the photo is deleted afterwards.
- **Your month**: a monthly review per person in the diary with plain counts (cooked,
  newly tried, new favourites, tolerated), shareable as an image without health data.
- **Meals into Apple Health** on iPhone and iPad: one tap hands a logged meal's nutrition
  to a Shortcut you set up once; nothing passes through the server.

**Everywhere**
- **Made for the phone.** Installable PWA that works offline in the shop, passkey
  sign-in with invitations for the household, a separate household of their own for
  friends and family (vetted recipes can be sent across), light and dark mode with accent colours, larger text, plain language for the rating texts,
  multilingual (English, German, Spanish, Swiss Standard German, Zurich and Bernese
  German) with metric or US units, recipes in any language imported and rated, print
  view, data export and restore.
- **Only what you use.** Switch off the areas your household does not need (week plan,
  shopping, costs, eating out, diary, nutrition): they leave the tabs, the recipe page and
  the news, their data stays. Rating and substitutes are always on. A new household starts
  with the essentials and the rest joins by and by, or all at once with one tap.

> **No medical advice.** "Suits" means tolerable according to the underlying food
> lists. Individual thresholds differ: test what works for you.

## A closer look

Demo recipes and a made-up household of two: Alex avoids histamine and lactose, Sam
lactose and tree nuts and doesn't like courgette.

<table>
<tr>
<td width="33%" valign="top">
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/screens/today-dark.png">
  <img src="docs/assets/screens/today-light.png" alt="Start page Today: tonight's dish with a Cook button, how you are, diary and eating out">
</picture>
<br><b>Today</b>: tonight's dish, one tap from cooking, how you are, and an idea that suits everyone.
</td>
<td width="33%" valign="top">
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/screens/why-dark.png">
  <img src="docs/assets/screens/why-light.png" alt="Verdict panel: cream to lactose-free cream, with the reason and the verdict per person">
</picture>
<br><b>Why yellow?</b> The reason, the substitute and the verdict per person.
</td>
<td width="33%" valign="top">
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/screens/check-dark.png">
  <img src="docs/assets/screens/check-light.png" alt="Searching for tomato shows what it means for each person">
</picture>
<br><b>Check an ingredient</b> right in the search.
</td>
</tr>
<tr>
<td valign="top">
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/screens/person-dark.png">
  <img src="docs/assets/screens/person-light.png" alt="Person settings with allergies, diet and dislikes">
</picture>
<br><b>Per person</b>: allergies, diet, dislikes.
</td>
<td valign="top">
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/screens/week-dark.png">
  <img src="docs/assets/screens/week-light.png" alt="Week plan with a traffic light per dish">
</picture>
<br><b>Week plan</b>, filled in one tap and onto the shopping list.
</td>
<td valign="top">
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/screens/shopping-dark.png">
  <img src="docs/assets/screens/shopping-light.png" alt="Shopping list by store department, with the list and at-home tabs and a picture beside each food">
</picture>
<br><b>Shopping list</b> by department, substitutes included.
</td>
</tr>
<tr>
<td valign="top">
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/screens/cooking-dark.png">
  <img src="docs/assets/screens/cooking-light.png" alt="Cooking mode: ingredients to tick off before the first step">
</picture>
<br><b>Cooking mode</b> with timers, the screen stays on.
</td>
<td valign="top">
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/screens/diary-dark.png">
  <img src="docs/assets/screens/diary-light.png" alt="Food and symptom diary: how are you today, add a meal, the rest in short rows">
</picture>
<br><b>Diary</b>: meals, complaints, hints for the doctor.
</td>
<td valign="top">
<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/screens/import-dark.png">
  <img src="docs/assets/screens/import-light.png" alt="Add a recipe: paste a link or write your own">
</picture>
<br><b>Import</b> from a link, photo, PDF, text or social media.
</td>
</tr>
</table>

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/desktop-dark.png">
  <img src="docs/assets/desktop-light.png" alt="Recipe page on the desktop: the photo on the left, verdict and ingredients on the right" width="100%">
</picture>

## How it works

**Ingest is expensive and offline. Runtime is cheap and read-only.**

```
 recipe URL / photo / text
          │
          ▼
 INGEST (Python + C#, once per recipe)            RUNTIME (C#, every request)
 scrape → parse ingredients → structural role  →  SQLite  →  compare flags with the
 → score against the knowledge base → flags                  people at the table → verdict
```

The ingest pipeline does the heavy lifting once per recipe: it reads schema.org/Recipe
data, parses ingredient lines, decides which ingredients carry the dish (heuristics,
and an LLM only for borderline cases) and stores every potentially problematic
ingredient as a flag with its load, role and substitute. At runtime the web app only
compares these flags with each person's settings: no network, no LLM, deterministic.

| Part | Location | Technology |
|---|---|---|
| Domain, knowledge base, rating rules | `src/DAOlicious.Domain`, `src/DAOlicious.Knowledge` | C# / .NET 11, pure and unit-tested |
| Runtime shared by server and native app | `src/DAOlicious.Runtime`, `src/DAOlicious.UI` | C#, Razor components |
| Web app and verdict API | `src/DAOlicious.Web`, `src/DAOlicious.Data` | Blazor SSR, SQLite |
| Native app (in progress) | `src/DAOlicious.App` | .NET MAUI with Blazor Hybrid |
| Ingest pipeline | `ingest/` | Python 3.12+, `recipe-scrapers` |
| Browser extension for chefkoch.de | `extension/` | TypeScript (Chromium, Firefox, Safari) |

More: [documentation index](docs/README.md),
[how a verdict is made](docs/verdict.md),
[architecture overview](docs/architecture.md),
[architecture decision records](docs/adr/README.md),
[design system](docs/design/README.md),
[feature map](docs/product/feature-map.md),
[what's new](CHANGELOG.md).

## Quick start

Requirements: [.NET 11 SDK](https://dotnet.microsoft.com/download), Python 3.12+,
Node.js 22+ (only for the extension).

```bash
git clone https://github.com/Marvin-Mueller/DAOlicious.git
cd DAOlicious

# Ingest: set up and create a demo database with a few sample recipes
cd ingest && python3 -m venv .venv && .venv/bin/pip install -e ".[dev]"
.venv/bin/python seed_demo.py           # writes data/recipes.db
cd ..

# Web app on http://localhost:5241
ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/DAOlicious.Web --urls http://localhost:5241
```

Without a password configured, the local app runs without a login.

Run all checks the way CI does:

```bash
scripts/check.sh                 # everything
scripts/check.sh dotnet python   # or only some parts: dotnet, python, extension, guardrails
```

### About the histamine data

Histamine ratings are based on the food list of the Swiss Interest Group Histamine
Intolerance (SIGHI). That list is not openly licensed, so this repository only contains
a small excerpt for the demo recipes and tests (`data/sighi-demo.json`). The full list
lives in a private data repository ([ADR 0016](docs/adr/0016-public-code-private-data.md)).
Ingredients that are not in your data are treated as unknown.

### About the nutrition data

Nutrition values come from the German food composition database Bundeslebensmittelschlüssel
(BLS) 4.0 by the Max Rubner-Institut, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/),
DOI [10.25826/Data20251217-134202-0](https://doi.org/10.25826/Data20251217-134202-0).
The converted table is provided at deploy time; this repository only contains a demo table
with rounded values (`data/nutrition-demo.json`) that are not BLS figures.

## Hosting

There is **no public demo**. The instance at https://daolicious.fly.dev is a private,
password-protected installation that is deployed on every merge to `master`. How it is
hosted on a single Fly.io machine, and how to run your own:
[docs/hosting.md](docs/hosting.md).

## How this project is developed

Most changes are planned, built, reviewed and merged by AI agents under fixed
guardrails (cost caps, protected files, mandatory CI and review), with the maintainer setting
direction. Details: [docs/automation](docs/automation/README.md).

## Contributing

Bug reports and ideas are welcome as [issues](https://github.com/Marvin-Mueller/DAOlicious/issues/new/choose).
Pull requests are limited to maintainers, because AI agents build and review most
changes; see [CONTRIBUTING.md](CONTRIBUTING.md). Report security issues privately as
described in [SECURITY.md](SECURITY.md). This
project follows a [code of conduct](CODE_OF_CONDUCT.md).

## License

Code under the [GNU AGPL-3.0](LICENSE). Fonts, the SIGHI demo excerpt and the BLS nutrition data have their own
terms, see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
