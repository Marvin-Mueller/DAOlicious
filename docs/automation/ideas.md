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

As of 2026-12-07. One auto PR each, score for information only. Wishes 0a to 6 are done
(see "Done"); only the last part of wish 6 is open.

| # | Slug | Wish | Depends on |
|---|---|---|---|
| 6b | `shopping-aisles-order` | **Your own walking order**: move departments up or down per chosen market ("our walking order"), stored with the market notes, the shopping list follows it for this trip; rest of stage 4 in `docs/plans/markets-in-store.md` (idea from #78) | |

## In progress (manual threads, do not duplicate)

- #95 News card: no vague "View" link to the change log
- #94 Block new copy-pasted code in CI, weekly duplication sweep (covers `dedupe-*` rows)

## Ready (sorted by score)

Rows with an open auto PR are reserved: `sqlite-wal` (#92), `security-headers` (#93),
`look-up-ingredient` (#53), `data-export` (#86), `structure-settings` (#91).

| Slug | Idea | N | U | A | R | Score | Depends on |
|---|---|---|---|---|---|---|---|
| `tolerated-common-ingredient` | **What didn't agree with you?**: Count the "No" answers per flagged ingredient across recipes and point out the common one on the person's settings ("Knoblauch in 3 of 4 recipes Kim did not tolerate"), one tap notes it as "does not tolerate"; plain comparison of `recipe-extras.json` with the stored flags (idea from #79) | 2 | 2 | 1 | 0 | 4.0 | |
| `sqlite-wal` | **Reads never wait for an import**: The app reads `recipes.db` while the Python ingest writes it (import, re-rating at startup), but neither side sets WAL or a busy timeout. Set `PRAGMA journal_mode=WAL` once, `busy_timeout` on every connection, test that a list query succeeds during a running write (architecture review 2026-12-07) | 3 | 0 | 1 | 0 | 3.0 | |
| `own-tolerance-chips` | **Own tolerance as chips**: enter "tolerates anyway" / "does not tolerate" as chips with suggestions from the recipe lines, like the dislikes in #91 (idea from #70) | 2 | 1 | 1 | 0 | 3.0 | #91 |
| `fill-variety` | **Varied week**: "Fill the week" avoids the same main ingredient on consecutive days (not two chicken dishes in a row), from the stored canonical names; plain DB query (idea from #48) | 2 | 1 | 1 | 0 | 3.0 | |
| `oat-cream-gratin` | **Vegan gratins not red**: `Hafer-Kochcreme` replaces cream only in sauces, so a vegan gratin turns red although oat cooking cream bakes fine; check the cooking context of the substitute in `substitutions.json` (skill `maintain-knowledge-base`), golden-set case (idea from #69) | 2 | 2 | 1 | 1 | 2.0 | |
| `look-up-ingredient` | **Check an ingredient**: Search field "Check ingredient" (the core of histamine apps): shows per person of the party the load, substitute and verdict of an ingredient from the flags stored at import (`canonical_name`); no knowledge base lookup at runtime | 4 | 2 | 2 | 1 | 2.0 | |
| `cooking-check-off` | **Tick off in the cooking mode**: tick off ingredients in the cooking mode's ingredient view too, shared with the ticks on the recipe page (idea from #38) | 2 | 0 | 1 | 0 | 2.0 | |
| `remember-market` | **Same market again**: the market chosen for the last trip is suggested first on the next shopping trip (browser only) (idea from #74) | 2 | 0 | 1 | 0 | 2.0 | |
| `own-recipe-times` | **Times and servings for own recipes**: prep/cook time and servings fields on the check page of own recipes, so filters, cooking mode and amounts work for them (idea from #71) | 2 | 0 | 1 | 0 | 2.0 | |
| `empty-states-rest` | **Empty and error states everywhere**: walk all pages with no data and with a failing request (week plan, markets, roadmap, import, settings) and give each a drawn empty state and a calm error text like the recipe list (feature map 🟡) | 2 | 0 | 1 | 0 | 2.0 | |
| `partial-substitutes` | **Substitute for most people**: when no substitute works for everyone at the table, offer the one that helps most ("lactose-free cream for Robin, still a problem for Kim") on the recipe page and the list (idea from #61) | 3 | 2 | 2 | 1 | 1.7 | |
| `substitute-product-hint` | **Product hints for substitutes**: Per substitute ingredient a concrete product hint ("laktosefreier Rahm, z. B. Eigenmarke"), as a field in `substitutions.json`, written into the flags by ingest, shown on the shopping list and recipe page; no lookup at runtime (idea from #76) | 3 | 2 | 2 | 1 | 1.7 | |
| `security-headers` | **Security headers everywhere**: One middleware sets `nosniff`, `Referrer-Policy`, `frame-ancestors 'none'`, `Permissions-Policy` and a Content Security Policy (first `Report-Only`); test per header (architecture review 2026-12-07) | 3 | 0 | 1 | 1 | 1.5 | |
| `structure-settings` | **Settings in sections**: Settings are about seven screens long on the phone: overview with sections as subpages of their own, "People" on top (breadth with guidance) | 3 | 0 | 2 | 0 | 1.5 | |
| `recipe-list-cache` | **Parse the recipe list once**: Every list request reads all rows and deserializes every `flags_json`. Keep the parsed rows in memory, invalidated by `PRAGMA data_version` or the DB file stamp, rate per party from there; measure with `RequestTimings` (architecture review 2026-12-07) | 3 | 1 | 2 | 1 | 1.3 | |
| `data-export` | **Export everything as ZIP**: Download everything as a ZIP (people, groups, shopping list, notes, recipes as JSON) under settings; Fly snapshots are short-lived | 3 | 0 | 2 | 1 | 1.0 | |
| `privacy-account-delete` | **Delete your own account**: a person deletes their own account and passkeys under Settings → Access, with a clear confirmation; the household data stays (idea from #54, needed for the public app) | 2 | 0 | 1 | 1 | 1.0 | |
| `a11y-ci` | **Accessibility in CI**: axe-core as an e2e dev dependency, one spec that fails on serious/critical violations for the main pages in light and dark, so the a11y pass (#88) stays true (idea from #88) | 1 | 0 | 1 | 0 | 1.0 | |
| `share-recipe-link` | **Share a recipe as a link**: read-only public link to the adapted recipe (token like the Bring! link) for receivers without an account (idea from #34) | 2 | 1 | 2 | 1 | 1.0 | |
| `print-shopping-week` | **Print shopping list and week**: print view for the shopping list and the week plan, same print CSS as the recipe (idea from #44) | 1 | 0 | 1 | 0 | 1.0 | |
| `logging` | **Better logging**: Python `logging` instead of `print` (29 calls in the ingest), more `ILogger` in import and endpoints | 2 | 0 | 2 | 0 | 1.0 | |
| `docs-cleanup` | **Docs cleanup**: Archive `BRIEF.md`, screenshots to `docs/images/` | 1 | 0 | 1 | 0 | 1.0 | |
| `more-portals` | **More recipe portals**: Import from more portals via schema.org/Recipe, check ToS/robots.txt per portal and enable it | 3 | 1 | 3 | 1 | 1.0 | |
| `markets-chain-choice` | **Choose market chains**: Favourite markets: pick chains and set the radius (idea from #75) | 2 | 0 | 2 | 0 | 1.0 | |
| `ui-check-group-flow` | **UI check covers groups**: `check-ui/interaction.cjs`: the flow "Save group" is skipped since "Add group" is collapsed (#67); open the section first so the flicker check covers groups again | 1 | 0 | 1 | 0 | 1.0 | |
| `tastes-languages` | **Dislikes in every language**: Match dislikes typed in English or Spanish against the stored display names (idea from #18) | 1 | 0 | 1 | 0 | 1.0 | |
| `data-import` | **Restore from the ZIP**: restore a household from the export ZIP on a fresh instance (idea from #86) | 2 | 0 | 2 | 1 | 0.7 | `data-export` |
| `data-contract` | **Data contract with version**: Schema version via `PRAGMA user_version`, contract in `docs/`, shared contract test | 1 | 1 | 2 | 1 | 0.7 | |
| `household-store` | **One store for household data**: Household data lives in nine JSON files next to the DB, each with its own lock and cache, no transaction across files, single household. First an ADR (own `household.db` vs. one shared `JsonStore<T>` with a schema version), then move one store per PR. Needed before more than one household (architecture review 2026-12-07) | 2 | 0 | 3 | 1 | 0.5 | |
| `split-import` | **Split the import module**: Split `import_recipes.py` (884 lines) into modules | 1 | 0 | 2 | 0 | 0.5 | |
| `shopping-own-prices` | **Last paid prices**: Shopping list: "last paid" per entry by hand (idea from #76; little relation to intolerances) | 1 | 0 | 2 | 0 | 0.5 | |
| `cli-path` | **Configurable CLI path**: `score_bridge.py` path to the CLI via an environment variable instead of `bin/Debug/net11.0` | 1 | 0 | 2 | 1 | 0.3 | |

## Recent idea runs

| Date | Source | New entries |
|---|---|---|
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
