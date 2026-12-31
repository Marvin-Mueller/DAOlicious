# Automation background

For people and for the rare run that needs it: why the limits are what they are, how
releases, the duplication gate and the flow fit together. Runs do not read this file by
default ([README](README.md) says when).

## Flow in detail

Since 2026-12-07 (decision: maximum throughput, in parallel) there are no fixed
review slots any more. Three roles, each as its own cloud session:

```
 Idea agent (every 3 h and     Developer agent (nearly nonstop:     Review agent (right away when
 when the backlog runs dry)    runs fire each other, hourly start)  triggered, hourly as safety net)
 ───────────────────           ───────────────────────────          ──────────────────────────
 gaps, UX walkthrough,
 comparison, principles
 → scored lines in
   ideas.md (score)  ───────►  take the top free line
                               → draft PR on auto/<slug>
                                 (= reservation)
                               → plan, implementation,
                                 local scripts/check.sh
                               → PR "ready" + trigger
                                 review right away ─────────────►  fresh, independent session
                                                                   checks plan, diff, CI, UI
                               ◄──────────────────────────────── changes needed
                               next run works them off
                               → trigger again ─────────────────►  ✔ approval → all tests, green
                                                                   → squash merge → deploy
```

- **Docs per kind** ([ADRs](../adr/README.md), [plans](../plans/README.md),
  [features](../features/README.md)): ADRs only for structural decisions; a feature's design
  is a plan in `docs/plans/<feature>.md` (one-PR changes: in the PR body) until the feature is
  live; then the plan is deleted and what lasts goes into `docs/features/<feature>.md`.
- **Ideas** ([idea-finder.md](idea-finder.md)): a step of its own, separate from building.
  Collects and scores continuously; the result is the prioritized backlog in
  [ideas.md](ideas.md) with a visible score, in two tracks: about 70 % core (detection,
  intolerances, substitutes, accuracy, quality) and 30 % breadth (Maintainer wishes in their
  order, then the rest), swapped while "Wishes first" applies; developer.md 4a picks the due track.
  Once a week it also offers the maintainer three to five big, direction-setting ideas outside the
  score; only what they pick enters the backlog.
- **Developer** ([developer.md](developer.md)): almost without pause. A run starts hourly as a
  safety net; in between runs fire their successors themselves (developer.md section 8:
  one more run in parallel right after reserving a feature, one successor when a run stops
  with work left, the idea agent when the backlog runs dry). Each run works through tasks one
  after the other (red deploy/`prod-error` > findings/conflicts on its own PRs > next
  backlog entry) until nothing is left or a stop rule applies (90 minutes, 3 tasks,
  context running low; developer.md section 7). Because runs overlap and manual threads
  work along, several auto PRs are open at once, each on its own branch.
- **Review** ([reviewer.md](reviewer.md)): as soon as a PR is "ready", the developer
  triggers a fresh review session (fire the scheduled task right away, otherwise a review
  subagent with an empty context), unless all review places are taken: then a working run
  picks the PR up before it ends (see [limits.md](limits.md), "Start budget and run ledger"). The hourly review run is only the safety net for
  anything left behind. The reviewer writes no code and merges only with a verdict for
  exactly the current commit and green CI. For an approved PR the reviewer turns on GitHub
  auto-merge, which starts the full tests and merges when they pass (reviewer.md step 4). Whoever pushes to a PR with
  auto-merge on turns it off first.
- **Parallel without chaos:** shared files are avoided by design (changelog fragments,
  components per page section, auto-loaded CSS/JS; ADR 0023). The developer resolves conflicts by merging `master` in (no
  force push). If a feature depends on an open PR, it is opened as a **stacked PR** on
  that PR's branch and re-targeted to `master` only after that PR is merged.
- **Dependencies:** Dependabot opens update PRs weekly; the reviewer checks and merges
  them itself ([reviewer.md](reviewer.md), section 2b).
- **Security alerts:** Dependabot alerts and security updates plus CodeQL
  (`.github/workflows/codeql.yml`, skips drafts and docs-only PRs, a PR analyses only the languages it changes) run on GitHub; the reviewer works them off and blocks PRs that add CodeQL alerts
  ([reviewer.md](reviewer.md), section 2c).
- **No waiting queue:** developer and reviewer fire each other right away (developer.md
  section 6, reviewer.md step 2.5) instead of waiting for the hourly run; a watchdog in
  every review run flags anything that waited more than 30 minutes, resolves conflicts on
  approved PRs at once, releases orphaned or idle locks (30/60 min), picks up non-draft
  PRs a thread forgot to hand over, and raises a stuck alert after 60 min (reviewer.md 2a). PRs that a manual
  thread handed over on a `claude/…` branch are adopted onto `auto/adopt-…` once
  their thread has left them alone for a while (times: developer.md section 2), because agents may only push to
  `auto/…`. Those on guardrail-protected paths cannot be adopted: they stay with their
  thread, and the watchdog posts the stuck alert for them. Threads that hand over a PR start
  its review themselves, like a developer run (`CLAUDE.md`, "Handing a pull request over"), and stay
  on it until it is merged. A hand-over needs both labels `auto` and `auto:review-requested`; the reviewer adds a missing `auto` itself.
- **Nothing gets stuck:** in every run the reviewer goes through all open PRs (PR hygiene,
  [reviewer.md](reviewer.md), section 2a), but only PRs from the trusted circle (see "Whom
  the automation trusts").
- Ideas that need the maintainer (cost, accounts, secrets) go into `ideas.md` under "Needs
  the maintainer" and are not built.


## Limits (honestly)

- **GitHub Actions minutes:** free on standard runners since the repo is public. The real
  limit is concurrency: GitHub Free runs at most 20 jobs at a time for the whole account,
  and CI, CodeQL, deploy and the footer workflow share them. So CI skips drafts, runs the
  short checks on "ready" and every later push, and everything once per approved head and on
  every master push ([ADR 0101](../adr/0101-full-tests-after-the-approval.md)); `scripts/ci-scope.sh` leaves out
  the jobs a change cannot affect (docs and automation scripts: only the light web tests,
  which check docs links across the repo; knowledge base, `extension/` and `e2e/`: the light web
  tests instead of all; code and texts of the app: no image build; a knowledge base change that
  leaves the demo data as it is: only the `@ingest` browser tests, [e2e/README.md](../../e2e/README.md)). Try a change with
  `git diff --name-only origin/master... | scripts/ci-scope.sh -`. Approved PRs run the phone E2E only,
  the desktop E2E runs on every master push. Master runs are never cancelled (that turns the
  README badge red); one that is overtaken by a newer push skips its checks. E2E specs that change the shared week
  plan run one after the other (project `handy-plan`). Run `scripts/check.sh` locally
  before "ready": it is faster than waiting for a runner. The private repo `DAOlicious-data` still has
  limited minutes (see operations.md).
- **Claude usage:** every run uses quota from the maintainer's Claude plan. Empty runs end after a
  few steps. The weekly usage budget above slows the automation down before the quota
  runs out; if it runs out anyway, runs are skipped until it renews; nothing is lost, the
  next run carries on.
- **Schedules:** scheduled tasks run at most hourly (the scheduler rejects shorter
  intervals). Faster only through firing right away: developer runs chain and fan out
  (developer.md section 8), developers fire the review. The scheduler also limits how often
  a task may be fired per hour; when that limit hits, the chain pauses until the next
  hourly run. Idle runs end the chain, so an empty backlog costs no quota.
- **Session starts:** at most 500 per rolling 24 hours for the maintainer's whole account; when it
  is used up, *every* start is refused, the maintainer's own threads included (2026-12-08: about
  9 hours without any run). Scheduled runs are 56 a day (developer and review hourly,
  idea agent every 3 hours), fired runs at most 300 a day in boost and 100 normally (20 or 5
  per hour), so at least about 140 starts stay free for the maintainer in boost, well over 300
  normally.
- **Branches** are deleted by GitHub after the merge ("Automatically delete head
  branches"); the cloud proxy refuses branch deletion by agents (403).


## Releases

- **Rollout:** every merge to `master` that can change the image is deployed to
  daolicious.fly.dev right away (docs, tests, E2E and extension-only merges are skipped;
  during a running deploy a newer merge replaces the waiting one, and a deploy that waits for
  a quiet moment leaves its changes to a newer deploy run, if there is one, unless they have
  waited for 20 minutes; it waits for the quiet moment either way, at most 15 minutes). Fly checks `/healthz` before the new version gets traffic, then a smoke test checks the
  live app. If something fails, the deploy is red and the developer agent fixes that
  first in its next run.
- **Version:** release date (`YYYY.MM.DD`, several on one day `.2`, `.3`).
- **Changelog:** one new file per change in [`changelog.d/`](../../changelog.d/README.md)
  with the entry in en, de and es (ADR 0023), understandable for users. Every auto PR
  that changes `src/` or `extension/src/` must add one (CI checks it, job Guardrails). The
  reviewer checks that the entry is understandable and complete. The app merges the
  fragments into [`CHANGELOG.md`](../../CHANGELOG.md) and
  `src/DAOlicious.Web/Locales/changelog/{de,es}.md` (the history) and shows them as
  "News" (hint after updates, tours, ADR 0010). Nobody edits those three files in a
  feature PR any more: they were the cause of most merge conflicts.
- **Rollback:** `git revert` of the merge commit on `master` (as a PR), which deploys the
  previous state. Data on the volume stays untouched.


## Duplication

With many agents working in parallel, copy-paste is the main risk to code quality. Two
mechanisms keep it in check, both free (no extra Claude runs):

- **Gate:** the CI job Guardrails runs `scripts/duplication.sh` on every PR
  ([jscpd](https://github.com/kucherenko/jscpd), config `.jscpd.json`: C#, Razor, CSS,
  JS, TS and Python of the production code, at least 50 tokens and 5 lines). It compares
  the PR with its base and fails only on **new** clones; existing duplication and moved
  code never fail. Fix: extract a shared helper, component or CSS class. Intentional
  duplication (rare, e.g. a deliberately frozen copy) is wrapped in
  `jscpd:ignore-start` / `jscpd:ignore-end` comments with the reason; the reviewer
  checks that reason. Locally: `scripts/check.sh duplication`.
- **Weekly cleanup:** the idea agent turns the existing duplication (tests included,
  `scripts/duplication.sh report`) into small backlog rows once a week
  ([idea-finder.md](idea-finder.md), source 7); developers build them like any other row.

