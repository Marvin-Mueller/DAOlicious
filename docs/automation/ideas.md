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
Every idea and wish starts with a short bold title of 2 to 6 words (`**Share a recipe**: …`);
the roadmap page in the app (`/entwicklung`, ADR 0022) shows only that title. Entries
under "Needs Marvin" read `- YYYY-MM-DD · **Title**: …` and go once they are settled.

## Marvin's wishes (always first, in this order)

As of 2026-12-07. One auto PR each, score for information only.

| # | Slug | Wish | Depends on |
|---|---|---|---|
| 0a | `shopping-live` | **Shopping list live for everyone** (server-sent events, stage 3 in `docs/plans/multiple-logins.md`): changes by the others appear without reloading (in progress, #1) | |
| 1 | `week-plan` | **Week plan** with days, meals, party per dish and "whole week onto the shopping list", plan `docs/plans/week-plan.md` (stage 1 in #26; later ideas listed there) | |
| 2 | `fructose-sorbitol` | **Fructose and sorbitol** as a load of their own like lactose, stage 3 in `docs/plans/diets-allergens.md` (from the feature map, M; knowledge base and ingest, skill `change-schema`) | |
| 3 | `markets-open-now` | **Markets open now**: "Offen bis 20:00" / "Öffnet morgen 08:00" instead of the raw OSM text; ingest parses `opening_hours` into weekly intervals, runtime only compares times; stage 1 in `docs/plans/markets-in-store.md` | |
| 4 | `market-notes` | **Household notes per market**: shared free-text notes per favourite market ("laktosefreier Rahm: Kühlregal hinten links"), `market-notes.json` in `DataFiles`; stage 2 in `docs/plans/markets-in-store.md` | |
| 5 | `market-trip` | **Where are you shopping?**: on the shopping list favourites open and near first, tap one for this trip, its notes and own-brand lines on top; stage 3 in `docs/plans/markets-in-store.md` | `markets-open-now`, `market-notes` |
| 6 | `shopping-aisles` | **List in your walking order**: department per ingredient set by ingest (schema change, backfill, ADR), list grouped by department, order adjustable per chosen market; stage 4 in `docs/plans/markets-in-store.md` | `market-trip` |

## In progress (manual threads, do not duplicate)

- #26 Week plan with party per dish and week onto the shopping list (covers `week-plan`, `week-plan-shopping`)
- #24 Cooking mode step by step with timers and screen kept on (covers `cooking-mode-awake`, `cooking-mode-steps`, `step-timer`)
- #22 Markets on a map, search anywhere, more chains
- #19 Illustrated setup guide for sharing from other apps
- #10 Passkeys, manage access, link accounts to people (multiple logins, stages 1–3)

## Ready (sorted by score)

| Slug | Idea | N | U | A | R | Score | Depends on |
|---|---|---|---|---|---|---|---|
| `diet-rennet-fix` | **Vegan stays vegan with rennet**: Findings from the review of #69 (issue #70): with vegan, "rennet allowed" is saved along and lifts the vegan block for animal rennet; `ParseTraits` accepts only selectable traits; clean up comments/`TraitNames`. Wrong green for vegan, with a test | 3 | 2 | 1 | 0 | 5.0 | |
| `sqlite-wal` | **Reads never wait for an import**: The app reads `recipes.db` while the Python ingest writes it (import, re-rating at startup), but neither side sets WAL or a busy timeout. Set `PRAGMA journal_mode=WAL` once, `busy_timeout` on every connection (Python `sqlite3.connect(..., timeout=)`, C# connection string `Default Timeout`), test that a list query succeeds during a running write (architecture review 2026-12-07) | 3 | 0 | 1 | 0 | 3.0 | |
| `share-recipe` | **Share a recipe**: Share a recipe as text (Web Share, otherwise copy), ingredients with substitute instead of original for the chosen party | 3 | 1 | 1 | 0 | 4.0 | |
| `tastes-list` | **Tastes on the recipe list**: small note "without olives for Robin" per row for the chosen party and a filter "only what everyone likes"; plain comparison with the profile like `VerdictRule` (idea from #18, feature map 🟡) | 3 | 1 | 1 | 0 | 4.0 |  |
| `tolerated-in-list` | **"Tolerated it?" on the list**: "Tolerated it?" on the recipe list: marker per person ("Kim ✗") and a filter "only what everyone tolerated", read from `recipe-extras.json` (idea from #25) | 3 | 1 | 1 | 0 | 4.0 |  |
| `tolerated-suggest-own` | **Learn from "not tolerated"**: When someone answers "No" on a yellow or green recipe, offer to note the flagged ingredients as "I don't tolerate it" in the profile (idea from #25) | 2 | 2 | 1 | 0 | 4.0 | `own-tolerance` |
| `check-off-ingredients` | **Check off ingredients and steps**: On the recipe page, tap ingredients and steps to check them off (struck through, browser only, reset on leaving): while cooking you see where you are | 3 | 0 | 1 | 0 | 3.0 | |
| `backup-complete` | **Complete daily backup**: Make the daily backup complete: `shopping-share.json` (#77) is missing, new files next to the DB (e.g. markets from #75) otherwise silently drop out. One central list of the data files, the backup reads it, a test checks that every file store class is in it (principles/quality, note from #74) | 3 | 0 | 1 | 0 | 3.0 | |
| `disclaimer-once` | **Disclaimer once, then info icon**: Show the note "no medical promise, test your own threshold" once on the first visit (dismissable, remembered in the browser) and behind an info icon next to the traffic light explanation; today it only sits on the profile page. Marvin's principle "disclaimer once + info icon", needed now that the code is public | 2 | 1 | 1 | 0 | 3.0 | |
| `print-recipe` | **Print and PDF view**: Print view of the recipe page (print CSS: no navigation, chips or media buttons; ingredients with the substitute for the chosen party, reasons as footnotes), also gives "Save as PDF" on the phone (feature map: export as PDF) | 2 | 1 | 1 | 0 | 3.0 | |
| `cooking-tolerated` | **"Tolerated it?" after cooking**: Ask "Tolerated it?" on the last screen of the cooking mode (idea from #24) | 2 | 1 | 1 | 0 | 3.0 | #24 |
| `similar-tolerable` | **Tolerable alternatives**: On yellow and red recipes "Tolerable alternatives": up to three green recipes of the same category for the chosen party. Plain DB query, `VerdictRule` as in the list; red is otherwise a dead end | 3 | 2 | 2 | 0 | 2.5 | |
| `week-plan-fill` | **Fill the week**: Week plan: "Fill the week" suggests green recipes for the empty days and the day's party, plain DB query (idea from #26) | 3 | 2 | 2 | 0 | 2.5 | #26 |
| `tour-fixes` | **Tour fixes**: Two findings from the review of #49 (issue #53): the "New" notice stays off forever after a tour from the settings; the tour ends when you do what it says on the same page. Take the small things from the issue along | 2 | 0 | 1 | 0 | 2.0 | |
| `recipe-duplicates` | **Less duplication on recipe pages**: Remove duplicates on the list and recipe page: "Rated for: …" sits right above the "Today for" chips, which show the same; total time is in the header and again above the preparation (UX walkthrough) | 2 | 0 | 1 | 0 | 2.0 | |
| `fish-fillet` | **Recognize fish fillets**: "Lachsfilet" is not recognized as fish (head "Filet"): head rule for "-filet" with a fish modifier, important for fish allergy, pescetarian and histamine (from #62) | 2 | 2 | 1 | 1 | 2.0 | |
| `look-up-ingredient` | **Check an ingredient**: Search field "Check ingredient" (the core of histamine apps): shows per person of the party the load, substitute and verdict of an ingredient from the flags stored at import (`canonical_name`); an unknown ingredient is "not in any recipe yet", no knowledge base lookup at runtime | 4 | 2 | 2 | 1 | 2.0 | |
| `merge-trait-texts` | **Tidy diet texts**: Merge `FlagText.Trait` and `TraitText.TraitName`, clearly separate keys for chip (capitalized) and sentence (lowercase) (review note #65) | 1 | 1 | 1 | 0 | 2.0 | |
| `privacy` | **Privacy notice**: Privacy notice under Settings → Help (what is stored, where feedback goes, no sharing with others); mandatory as soon as the repo/app is public (#43) | 2 | 0 | 1 | 0 | 2.0 | |
| `version-in-app` | **Version in the app**: Bake date/commit in at Docker build, show it in the footer, linked to "What's new" | 2 | 0 | 1 | 0 | 2.0 | |
| `onboarding` | **First-visit setup**: First visit: the only person is called "Standard" and has both intolerances. A card leads to "What's your name, what don't you tolerate?" (name, switches), only then the tour | 3 | 1 | 2 | 0 | 2.0 | |
| `app-shortcuts` | **App icon shortcuts**: Shortcuts of the installed app (`shortcuts` in the manifest): long press on the icon opens the shopping list, import or the recipes directly; texts via the Locales | 2 | 0 | 1 | 0 | 2.0 | |
| `bring-quantities` | **Quantities to Bring!**: Pass quantities to Bring! (`specification` per entry) once servings are stored (idea from #74) | 2 | 0 | 1 | 0 | 2.0 | `store-servings` |
| `offline-sign-out-clear` | **Sign-out clears offline data**: Sign-out clears the offline copy on the device (`Clear-Site-Data: "cache", "storage"`): shared phones must not keep another person's data (idea from #13) | 2 | 0 | 1 | 0 | 2.0 | `accounts-passkeys` |
| `shopping-substitute-per-axis` | **Substitutes name the right people**: A substitute names only the people whose problem it really solves (review #26, note 11) | 3 | 2 | 2 | 1 | 1.7 | |
| `substitute-product-hint` | **Product hints for substitutes**: Per substitute ingredient a concrete product hint ("laktosefreier Rahm, z. B. Eigenmarke"), as a field in `substitutions.json`, written into the flags by ingest, shown on the shopping list and recipe page; no lookup at runtime (idea from #76) | 3 | 2 | 2 | 1 | 1.7 | `shopping-stage-4` |
| `security-headers` | **Security headers everywhere**: One middleware sets `X-Content-Type-Options: nosniff`, `Referrer-Policy`, `frame-ancestors 'none'`, `Permissions-Policy` and a Content Security Policy (first `Report-Only`, then enforced once Blazor and the service worker run clean); today only single endpoints set some of them. Test per header; the app is public and signs in with passkeys (architecture review 2026-12-07) | 3 | 0 | 1 | 1 | 1.5 | |
| `structure-settings` | **Settings in sections**: Settings are about seven screens long on the phone (people, groups, language, appearance, help, rating, feedback, soon diet): overview with sections as subpages of their own, "People" on top (breadth with guidance) | 3 | 0 | 2 | 0 | 1.5 | |
| `golden-set` | **Golden set of verdicts**: UI tests of the Razor pages in phone size and a golden set "recipe → expected traffic light" as regression protection | 2 | 1 | 2 | 0 | 1.5 | |
| `own-tolerance` | **Own tolerance per ingredient**: Per person "I do tolerate it" / "I don't tolerate it" for single ingredients; ingest stores flags per ingredient, `VerdictRule` only compares with the list in the profile (an individual threshold is the norm with HIT) | 4 | 2 | 3 | 1 | 1.5 | |
| `recipe-list-cache` | **Parse the recipe list once**: Every list request (`SqliteRecipeQuery.Query`, `QueryForAudience`) reads all rows and deserializes every `flags_json`; fine at hundreds of recipes, slow at thousands on the one small Fly machine. Keep the parsed rows in memory, invalidated by `PRAGMA data_version` or the DB file stamp, and filter/rate per party from there; measure before/after with `RequestTimings`. Check the open performance work first (architecture review 2026-12-07) | 3 | 1 | 2 | 1 | 1.3 | |
| `own-recipes` | **Write your own recipes**: Create a recipe by hand (without a source), uses the edit page (#63) and the ingest | 3 | 1 | 2 | 1 | 1.3 | |
| `data-export` | **Export everything as ZIP**: Download everything as a ZIP (people, groups, shopping list, notes, recipes as JSON) under settings; Fly snapshots are short-lived | 3 | 0 | 2 | 1 | 1.0 | |
| `a11y-pass` | **Accessibility pass**: Accessibility pass of all pages: 200 % font size on the phone, keyboard order and focus ring, names of icon-only buttons, contrast of the traffic light colours in dark mode; fix the findings, note the rest (feature map 🟡) | 2 | 0 | 2 | 0 | 1.0 | |
| `logging` | **Better logging**: Python `logging` instead of `print`, more `ILogger` in import and endpoints | 2 | 0 | 2 | 0 | 1.0 | |
| `docs-cleanup` | **Docs cleanup**: Archive `BRIEF.md`, screenshots to `docs/images/` | 1 | 0 | 1 | 0 | 1.0 | |
| `scale-servings` | **Scale servings**: Scale servings on the recipe page, quantities in ingredients and shopping list follow | 3 | 0 | 2 | 1 | 1.0 | `store-servings` |
| `more-portals` | **More recipe portals**: Import from more portals via schema.org/Recipe, check ToS/robots.txt per portal and enable it | 3 | 1 | 3 | 1 | 1.0 | |
| `markets-chain-choice` | **Choose market chains**: Favourite markets: pick chains and set the radius (idea from #75) | 2 | 0 | 2 | 0 | 1.0 | `shopping-stage-3` |
| `ui-check-group-flow` | **UI check covers groups**: `check-ui/interaction.cjs`: the flow "Save group" is skipped since "Add group" is collapsed (#67); open the section first so the flicker check covers groups again (UX walkthrough) | 1 | 0 | 1 | 0 | 1.0 |  |
| `offline-own-lines` | **Add items offline**: Add own lines to the shopping list offline (queue them like ticks, ADR 0017; idea from #13) | 2 | 0 | 1 | 1 | 1.0 |  |
| `tastes-languages` | **Dislikes in every language**: Match dislikes typed in English or Spanish against the stored display names (idea from #18) | 1 | 0 | 1 | 0 | 1.0 |  |
| `data-contract` | **Data contract with version**: Schema version via `PRAGMA user_version`, contract in `docs/`, shared contract test | 1 | 1 | 2 | 1 | 0.7 | |
| `store-servings` | **Store servings**: Store servings at import (`yields` from schema.org) and show them on the recipe page (schema change, skill `change-schema`) | 2 | 0 | 2 | 1 | 0.7 | |
| `household-store` | **One store for household data**: Household data lives in nine JSON files next to the DB (profiles, groups, extras, shopping, share, meal plan, markets, favourites, accounts), each with its own lock and cache, an implicit schema and no transaction across files (a purged recipe stays in the meal plan); all assume exactly one household. First an ADR (own `household.db` with migrations vs. one shared `JsonStore<T>` with a schema version), then move one store per PR. Needed before more than one household uses the app (architecture review 2026-12-07) | 2 | 0 | 3 | 1 | 0.5 | |
| `split-import` | **Split the import module**: Split `import_recipes.py` into modules | 1 | 0 | 2 | 0 | 0.5 | |
| `slim-bootstrap` | **Slim Bootstrap**: Slim Bootstrap down to the files in use | 1 | 0 | 1 | 1 | 0.5 | |
| `shopping-own-prices` | **Last paid prices**: Shopping list: "last paid" per entry by hand (idea from #76; little relation to intolerances) | 1 | 0 | 2 | 0 | 0.5 | `shopping-stage-4` |
| `cli-path` | **Configurable CLI path**: `score_bridge.py` path to the CLI via an environment variable instead of `bin/Debug/net11.0` | 1 | 0 | 2 | 1 | 0.3 | |

## Recent idea runs

| Date | Source | New entries |
|---|---|---|
| 2026-12-07 | Architecture check (manual review: SQLite concurrency, list performance, JSON stores, security headers) | 4 |
| 2026-12-07 | UX walkthrough (demo data, phone and desktop, all flows calm; group flow of the check skipped); ideas for later from #13, #18, #24, #25, #26; tastes, tolerated-it, offline mode to Done, manual threads #10, #19, #22, #24, #26 listed as in progress | 9 |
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

Nothing open. (Login via Google/Apple was replaced by `accounts-passkeys` on 2026-12-07.)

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
- Re-rate recipes automatically after updates (#2)
- Open in Bring! with a single tap (#9), markets from fallback Overpass instances (#11)
- Offline mode for recipes and shopping list, criteria for native apps (#13)
- Tastes per person, stage 1 (#18)
- News entries with a tour first (#20)
- Recipes in Zurich and Bernese German (#23)
- "Tolerated it?" per person (#25)
