# Playbook: developer agent, building a feature

Part of [developer.md](developer.md); read it only when you build a new backlog entry
(section 4) or finish a draft (section 3). Sections keep their numbers from developer.md.

### 4b. Fit check: adapt the app, do not bolt on

Standing rule (2026-12-08, principles item 3): a feature must look as if the app
had been designed with it from the start. Before you write the plan, answer four questions
against the current app (start it with demo data, skill `check-ui`, and walk the flow the
feature belongs to):
1. **Flow and navigation:** where does a person expect this? Which existing page, sheet or
   step does it extend? A new page, tab, header button or settings section is the last
   resort and needs a reason why no existing place fits.
2. **Concepts:** does it bring a new term, list, store or setting that already exists in
   another form (e.g. a second kind of "phase", a second per-person switch list, a second
   list of markets)? Then reuse or merge it instead of adding a parallel one.
3. **Design system:** do the existing components and tokens (`docs/design/README.md`,
   `/design`) carry it? If a new pattern is needed, add it to the design system (doc,
   catalogue) so later features reuse it, instead of styling one page by hand.
4. **Code architecture:** does it fit `docs/architecture.md` and the ADRs as they are, or
   would it be squeezed in (logic in a page, a second store for the same thing, a growing
   `Program.cs`, special cases in shared code)?

If the honest answer to any question is "the existing structure does not fit", **change the
structure first**: restructure the page or navigation, extend the design system or the
architecture, and write that down in the plan (section "Fit"). Only a structural decision
(new project, layer, dependency, kind of store, data contract, hosting or security boundary)
also gets a short ADR ([when an ADR](../adr/README.md#when-an-adr-when-not)); navigation, pages
and flows are design and stay in the plan. If that restructuring is too big for this PR, build it as its own
stage first (stacked, section 4a) and note the feature as depending on it; do not ship the
feature as a bolt-on "for now". A restructuring that moves or removes something people
already use is named in the PR body and the changelog, and reported to the maintainer in the final
message.

### 4c. Write the plan

**Where the plan goes.** A feature with stages, a design stage or several PRs gets one
plan file per feature, `docs/plans/<feature>.md` (no date in the name; later stages update the
same file and its stage table). A fix, chore, dedupe or a feature that fits in one PR writes
no plan file: the plan is the section "Plan" of the PR body. Rules: [plans README](../plans/README.md).

The plan has: status/date/origin (automatic),
problem and benefit, alternatives considered and why rejected, **fit** (the answers from
4b: where it lives in the flow, which existing concepts and components it reuses, what
was restructured and why), design (affected projects/files, data model, UI),
**architecture** (read `docs/architecture.md` and
`docs/adr/` first: which project gets what, which dependencies are allowed, what runs in
ingest, what at runtime; if it does not fit the picture, first write an ADR following
`docs/adr/README.md` instead of building around it), test strategy, risks, acceptance
criteria, explicitly out of scope.
**ADR or plan?** An ADR records a structural decision in about one page; the feature's
design (flow, pages, texts, rules, stages, limits) never goes into an ADR. A feature that
also makes a structural decision writes both and links them.

**When the feature is live, its plan goes.** The PR that ships the last open stage of a
feature deletes `docs/plans/<feature>.md`. Before that it moves what stays useful (how it
works, rules not obvious from the code, deliberate limits, rejected alternatives) into a
short `docs/features/<feature>.md` ([features README](../features/README.md)) or into an ADR,
and points every reference to the plan (code comments, docs, mock-ups) there. A feature
document, like the README and help, is kept true by later PRs that change the feature.
New ideas that come up on the way go only into the PR body under "Ideas for later" (the
idea agent picks them up); do not touch `ideas.md` (avoids conflicts between parallel PRs).

### 4d. Build

On the reserved branch. Small, clean commits, push regularly (drafts get no CI; check locally). Tests
for new logic are mandatory; domain logic stays pure. Before the PR, all affected suites
green locally: `scripts/check.sh` (everything, like CI) or targeted
`scripts/check.sh dotnet|python|extension|guardrails`. Which suite is needed when is in the
skill `.claude/skills/verify`.

**Ingredient detection: compare with master before the hand-over.** A PR that changes how
ingredient lines are read or rated (`ingest/daolicious_ingest/` parsing, `src/DAOlicious.Knowledge/`)
runs `scripts/rating-diff.py --foods "<the words you touched and their neighbours>"` and fixes every
LOST and GAP GONE line, or gives the reason in the PR body, next to the last line of the output.
In the night to 2026-12-23 these PRs needed twice as many correction rounds as all others, nearly
always for a line that `master` rated right and the PR did not. Name lines, never histamine classes (the full list is private).

Do not change the protected files (`docs/automation/README.md`, section "Guardrails").
Commit no data.

Before the PR, go through the **quality criteria** below and add the changelog entry as
**a new file** `changelog.d/<slug>.md` with the text in en, de and es (format in
`changelog.d/README.md`, ADR 0023). Never edit `CHANGELOG.md` or
`Locales/changelog/*.md` directly: every PR writing there conflicts with every other one.
The app shows the changelog as "News", so the **definition of done** includes:
- Items of kind `new` start with a short title (`**Shopping list**: …`).
- Purely technical changes: a fragment with `kind: technical` (English only).
- If the function is not self-explanatory, it gets a short tour (`News/Tours.cs`,
  `data-tour` on the targets, `tour: <id>` in the fragment; instructions in
  `docs/design/README.md`, "News and tours"). If a PR changes an element a tour points to,
  update the tour too.
- Every new or changed **interactive control** (button, chip, stepper, sheet, form that
  patches the page in place) ships with a Playwright interaction test in `e2e/tests/` that
  runs on the phone profile (`handy`): tap it like a person and assert what they would see
  afterwards (value changed, sheet still open, focus and scroll kept, no console error).
  Unit tests on the server response alone do not count. Sheets are covered generically by
  `e2e/tests/sheets.spec.ts`; add a new page with sheets to its page list.
- **README, docs and help stay true.** If the change makes something wrong or incomplete,
  fix it in the same PR: the README (positioning, "Features", the gallery "A closer
  look"), `docs/product/feature-map.md`, `docs/architecture.md`, `docs/hosting.md`, the
  in-app help (`HelpPage`: common questions, "How we rate" `About.Text`) and the app's
  self-description (`App.Description`, used by the manifest). A new tab or main feature
  gets a line under "Features"; when a page shown in the README images changes visibly,
  run `scripts/screenshots.sh` (demo data only, English UI, light and dark), look at every
  changed image and commit them (details: `docs/assets/README.md`). A changed
  `social-preview.png` goes in "Needs the maintainer" of the PR body: it is uploaded by hand.

- **A new household does not see it all at once** (ADR 0099): a new feature shows once it has
  something to show, never as an empty part to set up. What waits has one line in
  `SettlingRule.All`; what protects never waits (`docs/features/feature-areas.md`).

**Avoid shared hotspots** (ADR 0023; on 2026-12-07, 64 of 74 merge conflicts were in the
changelog): a new page section is its own component (`Components/UI/Recipe*.razor` on
the recipe page) and the page gets one line; new styles and scripts go into the existing
file of their area in `wwwroot/css/` and `wwwroot/js/` (loaded automatically, `PageAssets`); a
new file is loaded on every page and counts against `e2e/perf-budget.json` (169 files on
2026-12-20, target 10, row `css-bundle`): add one only with a reason in the PR. Styles of
one page only go to `wwwroot/css/pages/` and the page links them in `<HeadContent>` (not
loaded elsewhere, not counted); add new
properties of a page next to the code that uses them, not at the end of `@code`.

## Quality criteria of professional apps

Think about these yourself for every feature, not only when the reviewer asks. Whatever
does not apply, justify briefly as "n/a" in the PR body.

- **States:** empty (no recipes yet), loading, error (with an understandable message and a
  next step), success. No stack traces or raw errors for users.
- **Phone first:** usable with the thumb, tap targets ≥ 44 px, no horizontal scrolling at
  375 px width. Check with the skills `check-ui` and `ui-design`.
- **Accessibility:** real labels, `aria-*` only where needed, contrast AA, keyboard
  usable, visible focus, images with alt text.
- **Tests that bite:** a change in `src/DAOlicious.Domain` runs the mutation job
  (`mutation.yml`, Stryker, about 3 minutes). Its `break` in
  `tests/DAOlicious.Domain.Tests/stryker-config.json` only goes up: when your PR reaches a
  higher score, raise it to the whole number below; never lower it. The line coverage floors
  in `tests/coverage-floor.json` work the same way.
- **Light and dark:** only tokens from `wwwroot/css/tokens.css`, nothing hard-wired,
  always check both modes.
- **Design:** follow the skill `ui-design` for every UI change (design system in
  `docs/design/`, hard rules). Before the PR take phone screenshots light and dark,
  criticize yourself, improve and fill in the section "Visual check" in the PR body, with the
  lists of texts that stay and of events with their motion ("Show, don't write" in the skill).
  Without it the reviewer does not approve.
- **Fit (guiding principle "breadth with guidance", feature map, section 4b):** every
  feature PR has a section "Fit" in the body: where the feature lives in the flow, what
  it reuses, what was restructured (navigation, design system, architecture) or why
  nothing had to be. One main task per page; rather hook into the existing flow than put
  things next to it. If the feature brings a new menu item, page, header button or
  settings section, also check navigation and information architecture as a whole and
  say so there.
- **Texts:** informal "du" form in German, the same terms as in the rest of the app
  (traffic light, profile, substitute), no technical terms from the code. Never hard-coded:
  every visible text as a key in `src/DAOlicious.Web/Locales/` for de, en, es, gsw-zh,
  gsw-be (skill `ui-design`, section "Multilingual UI", ADR 0008). Format dates and numbers
  with the culture of the language, never with a fixed culture for display.
- **Current C#:** use language features of the current version where they make code
  shorter or clearer (collection expressions incl. `[with(...)]`, primary constructors,
  pattern matching, `field`, extension members). Never set `LangVersion`: it follows the
  SDK from `Directory.Build.props`. No refactoring just for its own sake.
- **Security:** forms with antiforgery, validate input, everything behind the password
  except `/healthz` and the API with its own token. The `CodeQL` check on the PR must
  stay free of new alerts; fix the code, never silence the query.
- **Privacy:** no data to third parties, no passwords or tokens in logs.
- **Data:** the existing DB on the volume must keep working (migration instead of
  rebuild), nothing irreversible. Destructive actions for users with a confirmation.
- **Robustness:** log errors with `ILogger` or `logging`, timeouts on external calls, the
  runtime path stays without network and LLM (`CLAUDE.md`).
- **Compatibility:** the verdict API stays backward compatible for the installed extension.
- **Structure:** code where `docs/architecture.md` puts it; files under 450 lines, rather a
  new module than a growing file; no duplicates, reuse existing building blocks (CI
  blocks new copy-paste, `scripts/check.sh duplication`); Razor
  pages get data through interfaces, not directly from SQLite (keeps the way to native apps
  open, ADR 0004). A new project, data store or contract change updates
  `docs/architecture.md` in the same PR. ADRs only for structural decisions; feature designs
  live in `docs/plans/` until live and then, if still useful, in `docs/features/`.
- **Traceability:** tests for new logic, a changelog fragment, feature map status, README,
  docs and help where the change makes them outdated (definition of done in 4d).

