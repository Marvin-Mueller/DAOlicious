# CLAUDE.md

Standing instructions for this project. Claude Code reads this file automatically at startup.

## What the project is

A recipe app for households with **food intolerances, allergies and diets**. It rates
and filters recipes from common portals per person (histamine and lactose intolerance,
fructose and sorbitol, the EU allergens, diets, dislikes), either suitable out of the box
or with simple, clearly marked ingredient substitutions, and carries that rating through
week plan, shopping list, cooking mode and food diary. It started with histamine and
lactose, which are still its deepest knowledge base.

Private for now (one household), possibly public later.

## Core architecture principle

**Ingest is expensive and offline. Runtime is cheap and read-only.**

- **Ingest pipeline** (batch, once per recipe): scraping, ingredient parsing, structural
  role detection, scoring. Heuristics and, only where needed, LLM calls live here. The
  result is persisted as an enriched recipe DB.
- **Runtime**: plain DB queries over precomputed fields. Ingest stores every *potentially*
  problematic ingredient as a flag (load, role, substitute); the per-person `Verdict` is
  computed at runtime by `VerdictRule`, which only compares the flags with the profile
  settings. **No** LLM calls, no knowledge base lookups, no scoring at runtime. The
  `verdict` column holds the verdict for `IntoleranceSettings.Default`.

Every proposed change must respect this split. If something expensive slips into the
runtime path, that is a design bug.

## Tech stack

- **Domain & runtime:** C# / .NET. Clean domain with records/value objects, rating logic
  free of infrastructure and unit-testable.
- **Ingest pipeline:** Python allowed and welcome (`recipe-scrapers` for reading,
  schema.org/Recipe JSON-LD preferred over HTML parsing). Hand-over to the C# side through
  a clearly defined data boundary (DB or a serialized format).
- Keep the two strands apart: knowledge base/domain (C#) vs. scraping (Python).

## Central domain rule

The traffic light (`Verdict`: Green/Yellow/Red) does **not** follow the problem score alone:

- **Green**: tolerable as it is.
- **Yellow**: tolerable with marked substitutions.
- **Red**: a **structurally load-bearing** ingredient is problematic and cannot sensibly
  be replaced (example: tomato in shakshuka), or so many supporting ingredients go without
  a substitute that the dish tastes too different (`VerdictRule.LeftOutLimit`, ADR 0086).
  Hidden by default.

So: high score + replaceable = Yellow. High score + load-bearing + not replaceable = Red.
Two independent axes: intrinsic load (belongs to the ingredient) vs. structural role
(belongs to the recipe line). Never mix these up.

## Conventions

- Rating logic stays pure (no I/O, no LLM calls in the domain).
- Transparency over brevity: every verdict carries its reasons (`FlaggedIngredient`), so
  the UI can answer "why yellow?". Never optimize this breakdown away.
- Determinism at runtime: same input, same result, no network.
- Language: everything in this repository is in **English**: code, identifiers, comments,
  docs, ADRs, playbooks, changelog, commit messages and PR texts. The only exceptions are
  UI texts (keys in `src/DAOlicious.Web/Locales/*.json` for all languages, never in code,
  ADR 0008), their translated news files in `src/DAOlicious.Web/Locales/changelog/`, and
  domain data that is German by nature (ingredient names, recipe test fixtures).
- Commits and PRs carry no tool or AI attribution: no `Co-Authored-By` or session
  trailers, no "Generated with ..." lines (`.claude/settings.json` sets `attribution` to empty).
  Commit author is the maintainer's GitHub noreply address.
- Comments explain *why*, never *what*: no comment that restates a name, signature or the
  next line, and no decision history (dates, who asked, wish numbers); that belongs in the
  ADR, the plan or the commit message. No people's names in code, tests or comments.
- Use current C# language features where they make the code clearer; do not set
  `LangVersion`, it follows the SDK (`Directory.Build.props`).
- Structure follows `docs/architecture.md`; structural decisions go into a short ADR in
  `docs/adr/`, feature designs into a plan in `docs/plans/<feature>.md` (deleted once the
  feature is live, lasting parts move to `docs/features/`; rules in each folder's README).
  Architecture tests and the file size limit run in CI.
- Every user-visible change gets a changelog fragment in `changelog.d/` (en, de, es;
  ADR 0023), and README, docs and in-app help are updated in the same PR where the change
  makes them wrong or incomplete (README screenshots: `scripts/screenshots.sh`).

## Commands

- Check everything like CI: `scripts/check.sh` (targeted: `scripts/check.sh dotnet python extension guardrails stylelint duplication`)
- Cloud session setup: runs via the SessionStart hook (`scripts/setup-cloud.sh`)
- Skills for recurring tasks: `.claude/skills/` (verify, maintain-knowledge-base,
  change-schema, check-ui, ui-design)

## Map

| Topic | Where |
|---|---|
| Architecture and decisions | `docs/architecture.md`, `docs/adr/` |
| Product principles (apply to every change) | `docs/product/principles.md` |
| Product picture, feature status | `docs/product/feature-map.md` |
| Deliberately rejected ideas | `docs/product/rejected.md` |
| Automation, releases, guardrails | `docs/automation/` |
| Checking the live app from the cloud | `docs/automation/prod-access.md` |
| Feature plans | `docs/plans/` |
| What's new | `CHANGELOG.md` |

## Important constraints

- The **SIGHI list** (histamine backbone) is **not in the public domain**. The full list
  lives in the private repo `DAOlicious-data`, never in this repo (ADR 0016); here only
  the demo excerpt `data/sighi-demo.json`. Do not hard-wire data into code.
- No real names or third-party health data in code, tests or docs, no third-party recipe
  texts or images in screenshots.
- **No medical promise.** "Green" means "tolerable according to the list, test your
  individual threshold". Disclaimer and score transparency are mandatory once public.
- When scraping, respect ToS and robots.txt, rate-limit, keep a tool character.

## Working in the cloud

The project is developed mainly from the cloud (Claude Code sessions, GitHub Actions,
Fly.io). See `README.md`.

- Work on branches, pull request against `master`. CI must be green.
- A merge to `master` deploys automatically to https://daolicious.fly.dev.
- .NET: always the newest major (principles, item 8), version set centrally in
  `Directory.Build.props`. Cloud container: the setup hook installs the SDK via apt or,
  when there is no package yet, from the MCR image (the dot.net install script is not
  reachable there). Docker images use `*-resolute` (Ubuntu), because from .NET 11 the
  default tag is Azure Linux without apt. Python venv under `ingest/.venv`.
- Cost: Fly.io has no hard limit. Never raise machine size, count (`--ha=false`) or
  volume without asking.
- Never commit real recipe data (`recipes.db`, images) or the SIGHI PDF.

## Automatic development

Agents plan, build, review and merge on their own within fixed guardrails (since 2026-12-06).
Process, labels, guardrails and the pause switch: `docs/automation/`.
Branches with the prefix `auto/` belong to the automation.

**Handing a pull request over** (a thread the maintainer started, branch `claude/…`): once it is
ready, local checks green and `master` merged in, take it out of draft (reviewers skip drafts:
`docs/automation/developer.md`, section 5, step 2), set the labels `auto` and
`auto:review-requested`, then start its review right away instead of leaving it to the hourly run:
`docs/automation/developer.md`, section 6, step 1 (budget check, ledger entry, then the scheduled
task "DAOlicious review agent"). The review stays independent: fire without text, never review
your own PR. On `fire=no` or if firing is refused, leave it at the labels; the next review run
takes it. Every push runs only the short checks; the web tests, browser tests and
Docker image run once, after the approval (ADR 0101), so run the ones your change touches locally.
Do not wait for CI before handing over, and push nothing while `auto:in-progress` is
set. A verdict comment may not wake the thread: schedule a check after about 45 minutes.

## Current state

Domain, knowledge base, SQLite runtime path, Blazor web app, Python ingest and the
browser extension are implemented (see `docs/plans/`), and on top of them: week plan,
shopping list with departments, markets and prices, cooking mode, food diary, passkey
accounts, multilingual UI, offline mode and the roadmap page
(`docs/product/feature-map.md` has the full list).
Rating per person: profiles (`profiles.json` next to the DB, page `/profile`), groups
(`groups.json`, one of them the default). The "Today for" chips pick the party (cookie
until 04:00, ADR 0006), API with optional `?profile=<id|id,id|g-…|alle>`; without a
choice the default group applies, otherwise "everyone together" (strictest verdict).
Shopping list (`/shopping`, `shopping-list.json`): recipes for "Today for", substitutes
instead of originals.
