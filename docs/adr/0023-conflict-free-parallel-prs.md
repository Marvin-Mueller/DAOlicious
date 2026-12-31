# 0023. Conflict-free parallel pull requests: changelog fragments and no shared lists

- Status: accepted
- Date: 2026-12-07

## Context
Agents build several features in parallel (docs/automation/). On 2026-12-07, 58 pull
requests were merged. 29 of them had to merge `master` in to resolve a conflict, 74 times
in total. Measured by replaying every merge of `master` into a PR branch
(`git merge-tree`):

| File | Conflicts |
|---|---|
| `CHANGELOG.md` | 64 |
| `Locales/changelog/de.md`, `es.md` | 59 each |
| `Components/Pages/RecipeDetail.razor` | 11 |
| `docs/product/feature-map.md` | 8 |
| `Components/App.razor` | 5 |
| everything else | 1 to 4 each |

40 of the 74 conflicts were in the changelogs only. Every PR wrote its entry at the top
of the same group of the same day in three files, aligned by position, so any two PRs
collided. Each conflict meant another merge, CI run and review round, often an hour of
waiting. More agents would only have produced more conflicts. The UI text files
(`Locales/*.json`) conflicted only twice and are not a hotspot.

## Decision
1. **Changelog fragments.** Every change adds one new file `changelog.d/<slug>.md` with
   kind, optional tour and the text in en, de and es (format in `changelog.d/README.md`).
   The app merges them into the three changelogs when it starts
   (`ChangelogFragment.Merge`, via `NewsCatalog.ReadEmbedded`), so "News", the hint,
   tours, the roadmap and all CI checks (`NewsTests`) see one changelog as before. A
   fragment belongs to the day it reached `master`: the deploy writes
   `changelog.d/released.txt` from git (`git log --diff-filter=A`); unmerged fragments
   (PR CI, local runs) count as today. Several fragments of one day are ordered by merge
   time, newest first, above the entries already in the file. The existing files keep
   the history; fragments may be folded into them in a separate PR now and then.
   Guardrails accept a new fragment as the changelog entry of an auto PR.
2. **No shared lists for page assets.** `App.razor` loads every stylesheet in
   `wwwroot/css/` and every script in `wwwroot/js/` (`PageAssets`: tokens and base
   styles first, print last, `js/app.js` first, the rest by name). A feature adds its
   own file and touches no shared list. Styles and scripts reach the browser as one file
   each: `StyleBundle` and `ScriptBundle` join them in that order at startup and serve them
   compressed under a content-hashed path (`css/bundle.<hash>.css`, `js/bundle.<hash>.js`),
   so the file count no longer costs a request each. The joined files are not static assets of
   their own (`BundledSource` in the project file): they would only add routes that hold memory
   (ADR 0003) and lines to every page's import map. A heavy script only one page needs goes
   to `js/pages/`; an element of that page names it in `data-page-script`, and
   `js/page-scripts.js` loads it on demand.
3. **The recipe page is split by section.** Ingredients and steps are their own
   components (`RecipeIngredients`, `RecipeSteps`); new sections become components too,
   and the page gets one line.
4. **Append-only lists merge by union** (`.gitattributes`: ADR index, rejected ideas), so
   a local `git merge origin/master` keeps both new lines.
5. **Reviewers resolve conflicts on approved PRs themselves** and review only the delta,
   instead of handing the PR back for another round (docs/automation/reviewer.md).

## Consequences
- Parallel PRs no longer touch the changelog files; about 85 % of today's conflicts
  would not have happened.
- `CHANGELOG.md` on GitHub shows only the folded history; the newest entries are in
  `changelog.d/` until they are folded. The app always shows everything.
- The deploy checks out the full history (a few MB) to date the fragments.
- CSS order between feature files is by name. Feature stylesheets must not rely on
  overriding each other (checked 2026-12-07: they share no selectors).
- `docs/product/feature-map.md` remains a shared table (8 conflicts); its status column
  is now also visible on the roadmap page, so a later step may drop or generate it.
