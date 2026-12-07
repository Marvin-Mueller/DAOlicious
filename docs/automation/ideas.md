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

Rows with an open auto PR are reserved (none at the moment).

| Slug | Idea | N | U | A | R | Score | Depends on |
|---|---|---|---|---|---|---|---|
| `diary-without-db` | **Diary without the recipe DB**: the diary page and its doctor report read recipe titles through `IRecipeQuery` unguarded, so an unreadable DB (during an import, broken file) takes the whole diary down; keep it with the stored titles and a calm notice, like the week plan in #117 (idea from #117) | 3 | 1 | 1 | 0 | 4.0 | |
| `partial-substitute-shopping` | **Partial substitute on the shopping list**: when no substitute fits everyone, the shopping list offers the one that helps most as an extra line ("Laktosefreier Rahm, for Robin") next to the original, from the flags already stored (idea from #118) | 3 | 2 | 1 | 1 | 2.5 | |
| `own-entry-department` | **Department for own entries**: pick a department when adding an own line to the shopping list (preselected by a plain guess from the stored department names), so it sits in the walking order too; feature map row 🟡 (idea from #102) | 2 | 0 | 1 | 0 | 2.0 | |
| `tolerated-weigh-yes` | **Weigh "Yes" answers too**: the common-ingredient hint counts only "No" answers; an ingredient that also sits in many tolerated recipes is a weaker suspect, so rank by No minus Yes share and say so in the hint (idea from #104) | 2 | 2 | 1 | 1 | 2.0 | |
| `share-recipe-link` | **Share a recipe as a link**: read-only public link to the adapted recipe (token like the Bring! link) for receivers without an account (idea from #34) | 2 | 1 | 2 | 1 | 1.0 | |
| `print-shopping-week` | **Print shopping list and week**: print view for the shopping list and the week plan, same print CSS as the recipe (idea from #44) | 1 | 0 | 1 | 0 | 1.0 | |
| `more-portals` | **More recipe portals**: Import from more portals via schema.org/Recipe, check ToS/robots.txt per portal and enable it | 3 | 1 | 3 | 1 | 1.0 | |
| `markets-chain-choice` | **Choose market chains**: Favourite markets: pick chains and set the radius (idea from #75) | 2 | 0 | 2 | 0 | 1.0 | |
| `a11y-ci-more-pages` | **a11y gate on more pages**: extend the axe spec from #120 to the cooking mode, diary, person settings and the markets list (without map tiles) (idea from #120) | 1 | 0 | 1 | 0 | 1.0 | |
| `dedupe-verdict-tests` | **Shared test setup for verdict endpoints**: `VerdictEndpointsTests.cs` holds 11 clones of the same arrange block (profile file + recipe row + client call), `AudienceTests`/`ProfileTests` more; extract one builder in the test project (duplication sweep 2026-12-07) | 1 | 0 | 1 | 0 | 1.0 | |
| `dedupe-ingest-llm` | **One LLM client in the ingest**: `llm_role.py` and `llm_translate.py` repeat the request, retry and JSON-parsing code (3 clones, ~26 lines); move it into one shared helper module, plus the three repeated blocks inside `import_recipes.py` (duplication sweep 2026-12-07) | 1 | 0 | 1 | 0 | 1.0 | |
| `dedupe-razor-alternatives` | **Reuse the alternatives component**: `Home.razor` repeats the markup of `TolerableAlternatives.razor` twice (24 lines); use the component there, and share the header of `EditRecipe`/`RecipeDetail` and of `ShareSetupPage`/`TimerSetupPage` (duplication sweep 2026-12-07) | 1 | 0 | 1 | 0 | 1.0 | |
| `data-import` | **Restore from the ZIP**: restore a household from the export ZIP on a fresh instance (idea from #86) | 2 | 0 | 2 | 1 | 0.7 | `data-export` |
| `data-contract` | **Data contract with version**: Schema version via `PRAGMA user_version`, contract in `docs/`, shared contract test | 1 | 1 | 2 | 1 | 0.7 | |
| `household-store` | **One store for household data**: Household data lives in nine JSON files next to the DB, each with its own lock and cache, no transaction across files, single household. First an ADR (own `household.db` vs. one shared `JsonStore<T>` with a schema version), then move one store per PR. Needed before more than one household (architecture review 2026-12-07) | 2 | 0 | 3 | 1 | 0.5 | |
| `split-import` | **Split the import module**: Split `import_recipes.py` (884 lines) into modules | 1 | 0 | 2 | 0 | 0.5 | |
| `shopping-own-prices` | **Last paid prices**: Shopping list: "last paid" per entry by hand (idea from #76; little relation to intolerances) | 1 | 0 | 2 | 0 | 0.5 | |
| `cli-path` | **Configurable CLI path**: `score_bridge.py` path to the CLI via an environment variable instead of `bin/Debug/net11.0` | 1 | 0 | 2 | 1 | 0.3 | |

## Recent idea runs

| Date | Source | New entries |
|---|---|---|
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
