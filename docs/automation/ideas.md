# Idea backlog

Prioritized backlog of the automatic development. Maintained by the idea agent
([idea-finder.md](idea-finder.md)); the developer agents pull the top free entries
in parallel ([developer.md](developer.md), section 4). Feature PRs do not change
this file (avoids conflicts), they name new ideas in the PR body.
The overall picture is in [`docs/product/feature-map.md`](../product/feature-map.md).
Ideas rejected entirely belong in [`docs/product/rejected.md`](../product/rejected.md).

**Score = (N + U) ÷ (A + R)**: N everyday benefit 1–5, U relation to the
unique selling point 0–2, A effort 1–5, R risk 0–2 (details in idea-finder.md).
An entry is reserved as soon as an open PR on `auto/<slug>` exists.
Before everything else come open issues `prod-error`, then `feedback` (from the app).

## Marvin's wishes (always first, in this order)

As of 2026-12-07. One auto PR each, score for information only.

| # | Slug | Wish | Depends on |
|---|---|---|---|
| 0a | `shopping-live` | **Shopping list live for everyone** (server-sent events, stage 3 in `docs/plans/multiple-logins.md`): changes by the others appear without reloading (in progress, #1) | |
| 2 | `tastes` | **Tastes** per person (doesn't like olives): an axis of its own next to the traffic light, split as in ADR 0006 (from the feature map, M) |  |
| 3 | `tolerated-it` | **"Tolerated it?"** per person after cooking (yes/no, short note), visible on the recipe page; file next to the DB like `recipe-extras.json`, no rating at runtime (from the feature map, M) | |
| 4 | `fructose-sorbitol` | **Fructose and sorbitol** as a load of their own like lactose, stage 3 in `docs/plans/diets-allergens.md` (from the feature map, M; knowledge base and ingest, skill `change-schema`) | |

## In progress (manual threads, do not duplicate)

- `accounts-passkeys`: **Multiple logins**, stages 1–3 of `docs/plans/multiple-logins.md`
  (passkeys, access management and switching off the shared password, account ↔ person).
  Manual thread, #10; ADR 0015 accepted (passkeys only, no EF Core).

## Ready (sorted by score)

| Slug | Idea | N | U | A | R | Score | Depends on |
|---|---|---|---|---|---|---|---|
| `diet-rennet-fix` | Findings from the review of #69 (issue #70): with vegan, "rennet allowed" is saved along and lifts the vegan block for animal rennet; `ParseTraits` accepts only selectable traits; clean up comments/`TraitNames`. Wrong green for vegan, with a test | 3 | 2 | 1 | 0 | 5.0 | |
| `week-plan-shopping` | Button "Whole week onto the shopping list" in the week plan, substitute instead of original as for single recipes | 3 | 1 | 1 | 0 | 4.0 | `week-plan` |
| `cooking-mode-awake` | Button "Keep screen on" on the recipe page (Wake Lock API, hidden without support): the phone does not turn off while cooking | 4 | 0 | 1 | 0 | 4.0 | |
| `share-recipe` | Share a recipe as text (Web Share, otherwise copy), ingredients with substitute instead of original for the chosen party | 3 | 1 | 1 | 0 | 4.0 | |
| `step-timer` | Times in the steps ("10 Minuten köcheln") tappable: starts a countdown with sound/vibration, browser only; common in recipe apps (app comparison) | 3 | 0 | 1 | 0 | 3.0 | |
| `check-off-ingredients` | On the recipe page, tap ingredients and steps to check them off (struck through, browser only, reset on leaving): while cooking you see where you are | 3 | 0 | 1 | 0 | 3.0 | |
| `backup-complete` | Make the daily backup complete: `shopping-share.json` (#77) is missing, new files next to the DB (e.g. markets from #75) otherwise silently drop out. One central list of the data files, the backup reads it, a test checks that every file store class is in it (principles/quality, note from #74) | 3 | 0 | 1 | 0 | 3.0 | |
| `disclaimer-once` | Show the note "no medical promise, test your own threshold" once on the first visit (dismissable, remembered in the browser) and behind an info icon next to the traffic light explanation; today it only sits on the profile page. Marvin's principle "disclaimer once + info icon", needed now that the code is public | 2 | 1 | 1 | 0 | 3.0 | |
| `print-recipe` | Print view of the recipe page (print CSS: no navigation, chips or media buttons; ingredients with the substitute for the chosen party, reasons as footnotes), also gives "Save as PDF" on the phone (feature map: export as PDF) | 2 | 1 | 1 | 0 | 3.0 | |
| `similar-tolerable` | On yellow and red recipes "Tolerable alternatives": up to three green recipes of the same category for the chosen party. Plain DB query, `VerdictRule` as in the list; red is otherwise a dead end | 3 | 2 | 2 | 0 | 2.5 | |
| `tour-fixes` | Two findings from the review of #49 (issue #53): the "New" notice stays off forever after a tour from the settings; the tour ends when you do what it says on the same page. Take the small things from the issue along | 2 | 0 | 1 | 0 | 2.0 | |
| `recipe-duplicates` | Remove duplicates on the list and recipe page: "Rated for: …" sits right above the "Today for" chips, which show the same; total time is in the header and again above the preparation (UX walkthrough) | 2 | 0 | 1 | 0 | 2.0 | |
| `fish-fillet` | "Lachsfilet" is not recognized as fish (head "Filet"): head rule for "-filet" with a fish modifier, important for fish allergy, pescetarian and histamine (from #62) | 2 | 2 | 1 | 1 | 2.0 | |
| `look-up-ingredient` | Search field "Check ingredient" (the core of histamine apps): shows per person of the party the load, substitute and verdict of an ingredient from the flags stored at import (`canonical_name`); an unknown ingredient is "not in any recipe yet", no knowledge base lookup at runtime | 4 | 2 | 2 | 1 | 2.0 | |
| `merge-trait-texts` | Merge `FlagText.Trait` and `TraitText.TraitName`, clearly separate keys for chip (capitalized) and sentence (lowercase) (review note #65) | 1 | 1 | 1 | 0 | 2.0 | |
| `privacy` | Privacy notice under Settings → Help (what is stored, where feedback goes, no sharing with others); mandatory as soon as the repo/app is public (#43) | 2 | 0 | 1 | 0 | 2.0 | |
| `version-in-app` | Bake date/commit in at Docker build, show it in the footer, linked to "What's new" | 2 | 0 | 1 | 0 | 2.0 | |
| `onboarding` | First visit: the only person is called "Standard" and has both intolerances. A card leads to "What's your name, what don't you tolerate?" (name, switches), only then the tour | 3 | 1 | 2 | 0 | 2.0 | |
| `cooking-mode-steps` | Cooking mode step by step (large font, next with the thumb, the step's tricky ingredients with substitute) | 3 | 1 | 2 | 0 | 2.0 | `cooking-mode-awake` |
| `app-shortcuts` | Shortcuts of the installed app (`shortcuts` in the manifest): long press on the icon opens the shopping list, import or the recipes directly; texts via the Locales | 2 | 0 | 1 | 0 | 2.0 | |
| `bring-quantities` | Pass quantities to Bring! (`specification` per entry) once servings are stored (idea from #74) | 2 | 0 | 1 | 0 | 2.0 | `store-servings` |
| `shopping-substitute-per-axis` | A substitute names only the people whose problem it really solves (review #26, note 11) | 3 | 2 | 2 | 1 | 1.7 | |
| `week-plan` | Week plan stage 1: put recipes on days (file next to the DB like the shopping list), week with traffic light for the day's party, as a list on the phone (feature map ⬜, app comparison) | 4 | 1 | 2 | 1 | 1.7 | |
| `substitute-product-hint` | Per substitute ingredient a concrete product hint ("laktosefreier Rahm, z. B. Eigenmarke"), as a field in `substitutions.json`, written into the flags by ingest, shown on the shopping list and recipe page; no lookup at runtime (idea from #76) | 3 | 2 | 2 | 1 | 1.7 | `shopping-stage-4` |
| `structure-settings` | Settings are about seven screens long on the phone (people, groups, language, appearance, help, rating, feedback, soon diet): overview with sections as subpages of their own, "People" on top (breadth with guidance) | 3 | 0 | 2 | 0 | 1.5 | |
| `golden-set` | UI tests of the Razor pages in phone size and a golden set "recipe → expected traffic light" as regression protection | 2 | 1 | 2 | 0 | 1.5 | |
| `own-tolerance` | Per person "I do tolerate it" / "I don't tolerate it" for single ingredients; ingest stores flags per ingredient, `VerdictRule` only compares with the list in the profile (an individual threshold is the norm with HIT) | 4 | 2 | 3 | 1 | 1.5 | |
| `offline-reading` | Service worker: read recently opened recipes and the shopping list offline (installable since #50), ADR 0004 | 4 | 0 | 2 | 1 | 1.3 | |
| `own-recipes` | Create a recipe by hand (without a source), uses the edit page (#63) and the ingest | 3 | 1 | 2 | 1 | 1.3 | |
| `data-export` | Download everything as a ZIP (people, groups, shopping list, notes, recipes as JSON) under settings; Fly snapshots are short-lived | 3 | 0 | 2 | 1 | 1.0 | |
| `a11y-pass` | Accessibility pass of all pages: 200 % font size on the phone, keyboard order and focus ring, names of icon-only buttons, contrast of the traffic light colours in dark mode; fix the findings, note the rest (feature map 🟡) | 2 | 0 | 2 | 0 | 1.0 | |
| `logging` | Python `logging` instead of `print`, more `ILogger` in import and endpoints | 2 | 0 | 2 | 0 | 1.0 | |
| `docs-cleanup` | Archive `BRIEF.md`, screenshots to `docs/images/` | 1 | 0 | 1 | 0 | 1.0 | |
| `shopping-aisles` | Shopping list sorted by aisles; the aisle is set by ingest from the knowledge base (SIGHI category as a start) | 3 | 0 | 2 | 1 | 1.0 | |
| `scale-servings` | Scale servings on the recipe page, quantities in ingredients and shopping list follow | 3 | 0 | 2 | 1 | 1.0 | `store-servings` |
| `more-portals` | Import from more portals via schema.org/Recipe, check ToS/robots.txt per portal and enable it | 3 | 1 | 3 | 1 | 1.0 | |
| `markets-chain-choice` | Favourite markets: pick chains and set the radius (idea from #75) | 2 | 0 | 2 | 0 | 1.0 | `shopping-stage-3` |
| `data-contract` | Schema version via `PRAGMA user_version`, contract in `docs/`, shared contract test | 1 | 1 | 2 | 1 | 0.7 | |
| `store-servings` | Store servings at import (`yields` from schema.org) and show them on the recipe page (schema change, skill `change-schema`) | 2 | 0 | 2 | 1 | 0.7 | |
| `markets-open-now` | Favourite markets: "open now" / "closes at 20:00" from `opening_hours`; parser in ingest, at runtime only a comparison with the time of day (idea from #75) | 2 | 0 | 2 | 1 | 0.7 | `shopping-stage-3` |
| `split-import` | Split `import_recipes.py` into modules | 1 | 0 | 2 | 0 | 0.5 | |
| `slim-bootstrap` | Slim Bootstrap down to the files in use | 1 | 0 | 1 | 1 | 0.5 | |
| `shopping-own-prices` | Shopping list: "last paid" per entry by hand (idea from #76; little relation to intolerances) | 1 | 0 | 2 | 0 | 0.5 | `shopping-stage-4` |
| `cli-path` | `score_bridge.py` path to the CLI via an environment variable instead of `bin/Debug/net11.0` | 1 | 0 | 2 | 1 | 0.3 | |

## Recent idea runs

| Date | Source | New entries |
|---|---|---|
| 2026-12-07 | Feature map gaps (new public repo: wishes stage 3/4 to Done, `shopping-live` in progress #1; disclaimer only on the profile page, PDF export, a11y 🟡) | 3 |
| 2026-12-07 | Principles and quality (backup, PWA, a11y, error pages checked: a11y and error pages fine); ideas for later from #74, #75, #76; #74, #77 to Done | 7 |
| 2026-12-07 | Comparison with recipe, planner and histamine apps (web search); issue #70, review note #65; #52, #65, #69 to Done | 7 |
| 2026-12-07 | UX walkthrough (demo data, phone, all flows calm) plus issue #53, ideas from #62; M rows "Tolerated it?" and fructose/sorbitol added; 12 entries to Done | 9 |
| 2026-12-07 | Feature map gaps (search, cooking mode, sharing, favourites, onboarding, servings, own tolerance, aisles, portals); M rows tastes and translation added | 16 |
| 2026-12-07 | Switch to the score backlog (existing candidates scored, review notes #26/#32) | 3 |

## Manual only (protected paths, the automation must not)

- `sqlite-out-of-home`: remove the SqliteException from `Home.razor`, delete the exception in
  `LayerRulesTests.KnownSqliteLeaks` (architecture tests are protected).

## Needs Marvin

- 2026-12-06 · **Login per person** via Google/Apple: new account/secret. Since 2026-12-07 replaced by `accounts-passkeys` (without a third-party account, see wishes).

## Done

- Upload the recipe DB to Fly via a script (#3)
- LLM decides borderline cases of the structural role at import (#4, review fixes #7)
- Browser extension talks to the online app (#5)
- Cooking context from the preparation steps (#6)
- Asynchronous import with a progress display (#7)
- Pipeline for fully automatic development (#8)
- Rating per person, profiles (#9)
- Extension tooling on TypeScript 7, Vitest 5, jsdom 31 (#29)
- Shopping list stage 1 (#26)
- Multilingual UI de/en/es and Swiss dialects (#36)
- Operations: backup, rollback, monitoring (#40)
- Recipe list: search, filters (time, favourites), sorting, favourites (#55)
- Import from any page, app installable (#50); photo, PDF, text, Instagram/TikTok, share target (#56)
- News after updates, tours, help (#49)
- Recipes and ingredient names translated (#54)
- Feedback button in the app (#57)
- Categories (#58), own note (#59), own photos and videos (#60)
- Delete a recipe with undo (#61), edit a recipe (#63)
- Diets and allergies stage 1, aged cheeses on the histamine side (#62)
- Filter by diet (#66)
- Red recipes: shopping list not as the main button (#52)
- Recipe page at a glance: one line per tricky ingredient (#65)
- Diets and allergies stage 2: setting per person (#69)
- Settings: "Add group" collapsed (#67)
- Shopping list stage 2: hand-over to Bring! (#74)
- Share the shopping list via an icon, plan for multiple logins (#77)
- Shopping list stage 3: favourite markets (#75) and stage 4: hints per chain (#76)
- Public repo with private data repo (#43; numbers up to here are from the archived repo)
