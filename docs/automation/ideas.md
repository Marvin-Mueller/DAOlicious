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

As of 2026-12-07. All wishes 0a to 6b are done (see "Done"); new wishes go on top here.

| # | Slug | Wish | Depends on |
|---|---|---|---|

## In progress (manual threads, do not duplicate)

Nothing open.

## Ready (sorted by score)

Rows with an open auto PR are reserved (`more-portals`: #151).

| Slug | Idea | N | U | A | R | Score | Depends on |
|---|---|---|---|---|---|---|---|
| `leftovers-histamine` | **Leftovers hint for histamine**: histamine builds up in cooked food kept in the fridge; when the week plan has the same dish on two days in a row and the party includes someone histamine-sensitive, show a calm hint on both days ("Freeze the second portion right after cooking"); plain rule over stored flags and the plan, no lookup (feature map gap: planning with guidance) | 3 | 2 | 1 | 1 | 2.5 | |
| `fresh-fish-timing` | **Buy fish fresh**: fish and minced meat gain histamine fast; the ingest marks such ingredients with a `perishable` trait (knowledge base, skill `maintain-knowledge-base`, contract change), and the shopping list and week plan say "buy on the cooking day or frozen" for histamine-sensitive parties when the dish is later in the week (feature map gap: shopping with guidance) | 3 | 2 | 2 | 1 | 1.7 | |
| `more-portals` | **Traffic light on more recipe portals**: the browser extension shows the traffic light only on chefkoch.de; extend it to further portals (check ToS/robots.txt per portal). Import by link already covers any schema.org/Recipe site. Reserved by #151 | 3 | 1 | 3 | 1 | 1.0 | |
| `own-item-department-memory` | **Remember the aisle of own items**: when an own line is moved to another department, use that department the next time the same name is added with "automatic" (small store on the household folder) (idea from #149) | 2 | 0 | 2 | 0 | 1.0 | |
| `market-default-chain` | **Default market from the chain choice**: with no favourite market set, preselect a market of the chosen chains for a shopping trip (idea from #134) | 1 | 0 | 1 | 0 | 1.0 | |
| `price-per-market` | **Price per market**: keep the last noted price per item and market, show the one of the current trip's market (idea from #139, #141) | 1 | 0 | 1 | 0 | 1.0 | |
| `preference-lifetime` | **One lifetime for preferences**: theme and language cookies still use 365 days; use `PreferenceCookie.MaxAge` (400 days) like the others (idea from #147) | 1 | 0 | 1 | 0 | 1.0 | |
| `e2e-prices-isolation` | **Independent price E2E**: make `shopping-prices.spec.ts` independent of lines other specs tick off, and add `TestResults/` to `.gitignore` (a hang dump nearly got committed) (idea from #146) | 1 | 0 | 1 | 0 | 1.0 | |
| `dedupe-profile-tests` | **Shared profile store fixture in tests**: one temp-dir profile/group store host for `AudienceTests` and `ProfileTests` (17 + 13 cloned lines) (idea from #131) | 1 | 0 | 1 | 0 | 1.0 | |
| `cli-path-follows-sdk` | **CLI folder follows the SDK**: derive the target framework of the default CLI path (`score_bridge.py`) and the Dockerfile publish folders from `Directory.Build.props`, so a .NET major bump needs no hand edits (idea from #140) | 1 | 0 | 1 | 0 | 1.0 | |
| `household-gate-rest` | **Remaining stores on the household folder**: move shopping list, trip, share, prices, markets, market notes, walking orders, recipe extras, groups onto `HouseholdFolder` (ADR 0027 stage 3, one store per PR), then drop the per-store locks (idea from #138, #146) | 1 | 0 | 2 | 1 | 0.3 | |
| `restore-own-recipes` | **Restore own recipes from the ZIP**: create drafts from the export's text recipes so they can be checked and saved (idea from #136) | 1 | 0 | 2 | 1 | 0.3 | |
| `restore-diary` | **Restore the diary from the ZIP**: per person, only for the account that may see it (idea from #136) | 1 | 0 | 2 | 1 | 0.3 | |

## Recent idea runs

| Date | Source | New entries |
|---|---|---|
| 2026-12-08 | Feature map gaps (map almost complete; two histamine gaps in planning and shopping: leftovers and fresh fish); ideas for later from #121–#150 (skipped: print a week range and the sheet check on desktop, too little benefit for the CI time; partial substitute amounts need per-person portions first; diary hints already count meals without complaints); 25 merged entries to Done, `more-portals` reworded (extension traffic light, reserved by #151), feature map status fixed | 12 |
| 2026-12-07 | Duplication sweep (149 clones incl. tests, 2.3 %; 3 groups entered; dark tokens in `tokens.css` left alone on purpose, the two blocks must stay identical for auto and explicit dark; `app.css` repeats too small and scattered for one row); ideas for later from #93–#120 (`csp-enforce` held back: nothing reports CSP violations yet, so "ran clean" cannot be checked); 27 merged entries and wish 6b to Done | 8 |
| 2026-12-07 | Feature map gaps (own walking order per market still open); ideas for later from #34–#88; 33 merged entries and all wishes but 6b to Done, feature map status fixed | 15 |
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
- `drop-import-legacy-cap`: drop the `import_recipes.py` entry from `legacy_cap` in
  `scripts/guardrails.sh` now that the module is split (#137; guardrails are protected).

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
- Shopping list live for everyone (#1), week plan (#26), fructose and sorbitol (#28)
- Vegan stays vegan with rennet (#31), share a recipe (#34), tastes on the list (#35)
- "Tolerated it?" on the list (#37), check off ingredients (#38), complete backup (#39)
- Disclaimer once (#40), print and PDF (#44), "Tolerated it?" after cooking (#45)
- Tolerable alternatives (#47), fill the week (#48), fish fillets (#51), less duplication (#52)
- Privacy notice (#54), diet texts (#55), version in the app (#56), app icon shortcuts (#58)
- Tour fixes (#59, #72), first-visit setup (#60), substitutes name the right people (#61)
- Cooking timers on the lock screen (#64), cooking mode (#24, #76), markets on a map (#22)
- Markets open now (#65), market notes (#67), market trip (#74), list by department (#78)
- Golden set (#69), own tolerance (#70), own recipes (#71), learn from "not tolerated" (#79)
- Servings scaled to "Today for", stored servings, quantities to Bring! (#33)
- Add items offline (#87), accessibility pass (#88), sign-out clears offline data (#10)
- Slim Bootstrap: obsolete, Bootstrap is no longer shipped
- Settings in sections (#91), SQLite WAL (#92), security headers (#93), duplication gate (#94)
- News card without vague link (#95), recipe list parsed once (#96), better logging (#97)
- Product hints for substitutes (#98), docs cleanup (#100), UI check covers groups (#101)
- Own walking order per market (#102, wish 6b), dislikes in every language (#103)
- Check an ingredient (#53), export everything as ZIP (#86)
- Common ingredient in "not tolerated" (#104), own tolerance as chips (#106), varied week (#107)
- Food diary with hints, doctor report and elimination phases (#105, #113)
- Oat cream in gratins (#109), tick off in the cooking mode (#110), people and access in one place (#114)
- Same market again (#115), times for own recipes (#116), empty states (#117)
- Substitute for most people (#118), delete your own account (#119), accessibility in CI (#120)
- Print shopping list and week (#121), diary without the DB (#123), partial substitute on the list (#124)
- Department for own entries (#125), weigh "Yes" answers (#128), less duplication (#129, #131, #132, #147)
- a11y gate on more pages and every sheet (#130, #150), choose market chains (#134), data contract (#135)
- Restore from the ZIP (#136), split the import module (#137), household folder stages 1–2 (#138, #146)
- Last paid prices and trip total (#139, #141), configurable CLI path (#140), untick all (#144)
- Week plan fail-safe query (#143), schema mismatch alert (#148), move a line to another aisle (#149)
- `share-recipe-link` rejected (#133, see rejected.md)
