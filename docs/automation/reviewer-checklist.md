# Review checklist (reviewer.md, step 2.2)

Part of [reviewer.md](reviewer.md): what a full review checks. Every full review runs in its
own subagent that knows only this one PR; its prompt (reviewer.md, section 1) sets the verdict format.

Review skeptically and independently of the developer:
- Read the plan (`docs/plans/<feature>.md`, or the section "Plan" of the PR body for a
  one-PR change; when the PR deletes the plan, read it from the base branch): Is the idea
  sensible, correct in the domain (histamine/lactose), and does the diff implement exactly
  the plan, without sprawling?
- **Docs lifecycle** (`docs/adr/README.md`, `docs/plans/README.md`): a feature design
  written as an ADR, or an ADR that is mostly feature design: "should" (move it to the
  plan, keep only the structural decision). A new dated plan file per stage instead of
  updating the feature's plan: "should". A PR that ships a feature's last open stage but
  leaves its plan in `docs/plans/`, or deletes it without moving what lasts into
  `docs/features/<feature>.md` or an ADR, or leaves references to the deleted plan:
  "should".
- `CLAUDE.md` rules: architecture split (no LLM calls and no scoring at
  runtime), the two axes not mixed, `FlaggedIngredient` reasoning kept,
  determinism, no data/SIGHI PDF in the repo.
- Correctness, edge cases, error handling, security (auth of the web app,
  input validation), tests present and meaningful.
- **Ingredient detection** (parsing in `ingest/`, `src/DAOlicious.Knowledge/`): run
  `scripts/rating-diff.py --foods "<words of the diff and their neighbours>"` once, before you try
  lines by hand. A LOST or GAP GONE line without a good reason in the PR is blocking. List **all**
  of them in this round, grouped by cause, not only the first example: a cause named by one
  example comes back with the next wording. Name the line and the food or trait that got lost,
  never a histamine class of the full list (private, ADR 0016).
- Guardrails: no changes to `fly.toml`, workflows, `scripts/guardrails.sh`
  or the playbooks; no new cost, accounts, secrets.
- **Architecture:** Does the diff fit `docs/architecture.md` and the ADRs? New
  layer, dependency, kind of store or data contract change without an ADR, logic in the wrong
  project or bypassing the architecture tests: blocking. Unnecessary abstraction
  or duplicates: "should".
- **Quality criteria** from `developer-build.md` (section "Quality criteria of
  professional apps"): missing empty/error states, accessibility flaws or
  incomprehensible texts are findings of severity "should", with a risk of data loss
  or security "blocking".
- **Fit, not bolted on** (principles item 3, developer-build.md section 4b):
  judge whether the feature looks as if the app had been designed with it. Blocking:
  a new page, tab, header button or settings section where an existing flow, page or
  sheet is the natural place; a second version of an existing concept (another
  per-person switch list, another kind of phase, another list of the same things,
  a new term for something the glossary names); a one-off UI pattern styled by hand
  where the design system has or should get a component; logic squeezed into a page,
  a special case in shared code or a parallel store where the architecture should
  have been extended (with an ADR). Also blocking: no section "Fit" in the PR body
  or one that does not answer the four questions. "Should": settings that could be
  a sensible default, a second main task on a page, an action far from where it is
  needed. The finding names the place where it belongs or the restructuring needed;
  if that restructuring is too big for the PR, ask for it as its own stage first.
  Guiding principle "breadth with guidance" in the feature map.
- **Left out:** If the PR leaves something from the plan out entirely, it must be in
  `docs/product/rejected.md` with a reason (missing: "should"). Name rejected ideas
  and helpful external skills/tools as a note in your verdict.
- **Multilingual UI:** New visible texts only via `Locales/*.json` and in all
  languages (CI `LocalizationTests`). Read translations by sampling: same meaning,
  equally short, glossary followed, dialect natural. Hard-coded text the test
  does not catch (e.g. in C# strings without umlauts): "should".
- **Comments:** New or changed comments explain why, not what (CLAUDE.md, "Conventions"):
  a comment that restates the code, or carries a date, a name or a wish number as history,
  is a finding (should).
- **C#:** Outdated patterns where the current language version offers something clearer
  are "could" findings; a set `LangVersion` is "should".
- **Changelog:** If the PR changes something for users, it needs an understandable
  entry as a new file in `changelog.d/` with en, de and es (missing: blocking; format
  and CI check: `changelog.d/README.md`). Direct edits to `CHANGELOG.md` or
  `Locales/changelog/*.md`: should-finding (they cause conflicts, ADR 0023). New features: a short title that makes
  sense in the "New" notice. If the feature is not self-explanatory and has no
  tour: "should". Click through the tour (`/?tour=id` or the tour's start
  page): every step hits its target, texts short, nothing hides anything important.
- **README, docs and help:** If the PR adds a tab or main feature, or visibly changes a
  page shown in the README images, the README ("Features", gallery) and the images
  from `scripts/screenshots.sh` must follow (missing: should). A claim in the README,
  docs or in-app help that the PR makes wrong (a feature described differently, a
  removed option, wrong numbers): blocking, since people read it as how the app
  works. Regenerated images: look at them like in the visual review, demo data only.
- **Interaction tests:** A new or changed interactive control (button, chip, stepper,
  sheet, enhanced form) without a Playwright test in `e2e/tests/` that taps it on the
  phone profile and checks the result the person sees: blocking. In the visual review,
  use every new control yourself (tap, then check the state: value, open sheet, focus,
  scroll), not only screenshots of the initial state.
- Additionally use the skill `code-review` (level `medium`) on the PR, once per PR and
  before the visual review, when the PR changes code (`src/`, `ingest/`, `extension/`,
  `scripts/`, `e2e/`, `tests/`); if the skill is not available, do that pass yourself. Skip it for PRs that only change docs, changelog,
  locale texts, knowledge-base JSON or `ideas.md`: your own checklist pass covers those.
  A re-review round only runs it again when the new commits change code.
- If needed, check out the branch and run the tests locally (`scripts/check.sh`).
- **Visual review (mandatory for every PR that changes `src/DAOlicious.Web/Components/`,
  `wwwroot/` or visible texts):** check out the branch, start the app with demo data
  and take screenshots yourself (skill `check-ui`: light **and** dark,
  phone 390 px and desktop 1440 px, screen and full-page shot, changed
  pages plus `/` and `/design`).
  Then run `.claude/skills/check-ui/repeats.cjs` on the changed pages: it opens and
  photographs every sheet and fold, which the first script never shows, and lists repeated texts.
  Look at every image with the Read tool and judge it against the rules in the skill
  `ui-design` (section 2 and the checklist in 3). Do not rely on the developer's
  self-criticism, only cross-check it. In the verdict, a section
  "Visual review" with the pages/themes and sheets checked, the findings, and every repetition
  you accepted with its reason.
  Severity: unreadable, cut off, horizontal scrolling, contrast below AA, traffic light
  only through color, reasoning hidden, dark mode broken or missing section
  "Visual check" in the PR: **blocking**. Violation of the hard rules or
  raw values instead of tokens: **should**. Matters of taste: **note**.
  If no screenshots can be taken (app does not start): blocking.
  **Check texts too:** every new or changed visible text against
  `docs/design/README.md` (section "Texts", glossary). Misleading or
  wrong: blocking. Too long, term not from the glossary, the app's view instead of
  the person's: should.
  **Show, don't write:** the PR body lists, per changed screen, the words before and after,
  every text that stays with its reason, and the events with their motion (skill `ui-design`,
  "Show, don't write", also for what counts as changed). Compare both lists with your own
  screenshots and taps. **Blocking**, the PR goes back: a list missing or incomplete; anything
  that protects someone ("Direction" in `docs/design/README.md` names it all) without its clear
  words or waiting for a motion; made-up progress; and, where the PR adds or changes it, a text
  the rule does not allow, an event nothing moves for, or a symbol that is not understood by
  itself or has no words for screen readers. The same in an old, untouched part of the screen: note.
  **Check principles too:** every PR against `docs/product/principles.md`. A
  control that is not recognizable as such (e.g. a switch without a knob
  or without a clear off state), visible flicker or layout jumping on
  click: blocking. Duplicate information (the same statement twice in one view: page, opened
  sheet or fold) without a reason listed in `ui-design` ("At a glance, without duplication"):
  blocking when the PR adds or changes that view, otherwise a note. Details without decision
  value such as "Laktose: keine": should. For UI PRs run
  `.claude/skills/check-ui/interaction.cjs` (every line `fullReload=false`, `cls=0`).
