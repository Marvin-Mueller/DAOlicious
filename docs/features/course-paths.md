# Cooking course paths: content files that point at kinds of dishes, progress read from "Vertragen?"

> How the feature works and why. Formerly ADR 0058 (2026-12-08); kept as a feature description since the feature is live.

## Context
Wish 39 ([big-directions.md](../plans/big-directions.md#39-cooking-course-paths)): guided
series such as "Histaminarm kochen: die Grundlagen in 5 Gerichten", a curated order of
recipes and knowledge articles with progress per person.

What exists today:
- **Knowledge articles and kitchen how-tos** ([ADR 0041](../adr/0041-knowledge-articles-as-content-files.md), [techniques.md](techniques.md)): content files in
  `src/DAOlicious.Web/Articles/`, one section per language, sources in `sources.json`,
  listed in help under "Hintergründe" and "Küchentechniken", read on `/knowledge/{id}`.
- **Recipes** belong to the household: imported from portals, photos or text. The project
  publishes no recipe texts of third parties (CLAUDE.md), and there is no shipped recipe
  collection besides the demo seed.
- **Stored fields per recipe** the runtime may read: verdict per party (from the stored
  flags, ADR 0001), categories (`Tags`), canonical ingredient names, main ingredients, the
  technique tags of the steps ([features/techniques.md](techniques.md)).
- **"Vertragen?" per person** (`RecipeExtras.Tried`, date and yes/no), asked after cooking on
  the recipe page and the cooking mode's last screen; stars next to it ([features/rating.md](rating.md)).

Open questions: what a path step is when the app cannot ship the recipes, where paths live,
how progress is stored, and what a path may promise.

## How it works
1. **A path is a content file next to the articles.** `Articles/Paths/<id>.md`, embedded,
   same layout as an article (front matter, one section per language `de`, `en`, `es`;
   Swiss variants from German with ß → ss), parsed by the same front-matter and section code
   (`ArticleFile` helpers, no second parser for the shared parts):
   ```markdown
   ---
   id: histamine-basics
   for: Histamine
   reviewed: 2026-12
   steps:
     - read: dao
     - cook: green fresh category:hauptgericht
     - cook: green technique:poach
     - read: fresh-and-leftovers
     - cook: yellow lactose
   ---

   ## de
   # Histaminarm kochen: die Grundlagen
   short: Grundlagen
   Fünf Schritte, in denen du …
   1. Lies, warum DAO …
   2. Koche ein Fischgericht am Tag des Einkaufs …
   ```
   One numbered line per step and language explains *why* the step is there (at most about
   40 words each, the same no-medical-promise rules as articles, [features/knowledge-articles.md](knowledge-articles.md) point 4). A path
   has 3 to 7 steps.
2. **A step is either an article or a kind of dish, never a fixed recipe.**
   - `read: <article id>` opens an existing knowledge article or how-to.
   - `cook: <criteria>` names a kind of dish by stored fields only, from a fixed vocabulary:
     the verdict for the person (`green`, `yellow`: Yellow means "with a marked
     substitute"), a category (`category:<tag>`), a technique tag (`technique:<id>`,
     [features/techniques.md](techniques.md)), `fresh` (a line whose stored flag is freshness dependent, such as fish or
     minced meat), a main ingredient (`main:<canonical name>`), a loading axis the dish must touch and solve by a substitute (`lactose`,
     `trait:<FoodTraits value>`, only with `yellow`). A pure function
     `CourseStep.Matches(recipe, verdictForPerson)` in `Articles/` decides it; the CI test
     rejects unknown words.
   - The step lists the household's own matching recipes (Green first, "Ungeprüft" last,
     then by "Passt am besten", at most three, each a normal recipe row). With none, it says so and links the
     import ("Noch kein passendes Rezept. Importiere eins, z. B. ein Fischgericht.").
   So paths work for every household with its own recipes and never republish anyone's
   text. A curated recipe set of our own is out of scope (rejected alternatives).
3. **Progress is read, not stored.** A `cook` step counts as done for a person when that
   person has a "Vertragen?" answer (yes or no) on a recipe that matches the step; the row
   shows "gekocht" with the date, and "nicht vertragen" in the warning colour when the answer
   was no. `read` steps carry no tick (reading is not tracked). No new store, no "start" or
   "enrolled" state, no setting: the same answers that feed the diary and thresholds feed
   the path, and deleting an answer undoes the step. Progress shows for the people of
   "Today for" ("Lena: 2 von 3 gekocht").
4. **Lives in help, read on the article page family.**
   - **Help** (`/help`): a third group "Kochkurse" in the "Hintergründe" section after
     "Küchentechniken", one row per path (title, "5 Schritte").
   - **Path page** `/knowledge/course/{id}`: title, intro, the steps in order (step number, the
     why line, then the article link or the matching recipes and the per-person progress),
     the disclaimer line, sources of the linked articles, back link (`returnUrl`), cached
     offline like any page.
   - **One contextual entry:** while a person has an active elimination phase in the diary
     (ADR 0025) and a path names the phase's diet in its front matter (`for: Histamine` or
     `for: LowFodmap`, the `EliminationDiet` values), the phase card shows
     one quiet link "Kochkurs: Histaminarm kochen: die Grundlagen". No other entry points,
     no tab, no header button, no reminder.
5. **Words.** "Kochkurs" for a path, "Schritt" for a step, "gekocht" for progress. Never
   "Lektion", "Challenge", "Level", "Abzeichen" or streaks: the app does not gamify eating,
   which matters for people on restricted diets.

## Consequences
- 39b: one folder `Articles/Paths/` with the first path, a small parser on top of the
  article helpers, `CourseStep` matching (pure, unit tested), one page, one help group, one
  link on the phase card, texts in all locales, E2E on the phone profile. No DB, contract,
  ingest or store change.
- The page reads the household's evaluated recipe list for the person (the same query the
  list uses) and the extras; matching is a filter over list fields plus the technique tags.
- New paths are content PRs: steps from the fixed vocabulary, three languages, sources of
  the linked articles; the reviewer checks the why lines against those sources.

## Rejected alternatives
- **Shipping our own recipe collection for paths:** needs writing, testing and translating
  real recipes and a way to ingest bundled recipes into every household; a separate wish if
  ever. Kinds of dishes work with what the household already has.
- **Fixed recipe ids from the demo seed:** a household never has them.
- **A progress store with "started" dates and ticks:** a second record of what
  "Vertragen?" already holds, out of sync as soon as an answer changes.
- **Tracking article reads:** surveillance for no benefit; reading stays free.
- **Badges, streaks, levels:** pressure around food; against the calm tone of the app.
- **A "Kurse" tab or a home-screen card:** paths are help content; the phase card is the
  one moment a path is clearly useful.

## Amendment (2026-12-08, wish 39b)
Building the first path changed four details:
- Steps are numbered front-matter keys (`step1: read: dao`, `step2: cook: green
  category:hauptgericht`), because the shared front-matter reader knows only `key: value`.
- `fresh` reads the stored traits (fish, seafood, meat), which the list row carries; the
  freshness flag would need a detail read per recipe.
- Green and Yellow are the verdict for the whole "Today for" party (the list's verdict); a
  person's progress counts their answers on recipes that match for that party.
- The vocabulary starts with `green`, `yellow`, `category:`, `main:` and `fresh`;
  `technique:`, `lactose` and `trait:` come with the first path that needs them, together
  with the list-row field they read.
