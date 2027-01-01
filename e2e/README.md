# End-to-end tests

Playwright tests that tap through the app like a person: on a phone (Pixel 7) and on a
desktop viewport, against the demo app with seeded demo recipes and no site password.
CI runs the phone projects once per pull request, for the head a review has approved
(`full-tests.yml`, [ADR 0101](../docs/adr/0101-full-tests-after-the-approval.md)), and adds the
desktop project on every push to `master`, so a green pull request can still break desktop E2E
there. CI runs them in parallel parts (two shards of the demo household, one for the fresh
household), each with its own app and data (`.github/workflows/tests.yml`): a spec must not rely
on what another spec left behind.

## Run them

From the repo root, after `dotnet build` and with the ingest set up (`ingest/.venv`, see
[ingest/README.md](../ingest/README.md)):

```bash
scripts/e2e.sh                         # seeds the demo databases, starts the app, runs everything
scripts/e2e.sh tests/diary.spec.ts     # arguments go to Playwright
```

`scripts/e2e.sh` installs `node_modules` on the first run and starts the demo household on port 5241 and a second, untouched one on
5242. A brand-new household that is still settling in runs on 5245, for `settling-in.spec.ts` only.
In Claude cloud sessions the preinstalled Chromium is used; in CI the runner's Chrome.

## How the specs are split

The projects in [`playwright.config.ts`](playwright.config.ts) keep specs from racing
each other:

| Spec name | Runs against | Why |
|---|---|---|
| `*.spec.ts` | demo household, phone and desktop | the normal case |
| `plan-cook-once`, `plan-leftovers`, `plan-move`, `print-lists` (`sharedPlan` in `playwright.config.ts`) | demo household, one worker | they change the shared week plan |
| `*.first-run.spec.ts` | fresh household, first | states before anything is planned |
| `*.areas.spec.ts` | fresh household, alone | they switch app areas on and off |
| `live-pages`, `instant-pages`, `instant-prefetch`, `instant-budget` (`alone` in `playwright.config.ts`) | fresh household, alone | they count refreshes or measure times |
| `*.fresh.spec.ts` | fresh household, last | states the demo household never reaches |
| `*.alone.fresh.spec.ts` | fresh household, before the other fresh specs, one after the other | what other specs on this household would disturb; the name is enough, no entry in `playwright.config.ts` |
| `trip-goes-home.fresh.spec.ts` | none: a third household on port 5244 whose last tick is 20 minutes old | takes back what went home by itself after the shopping |
| `unused-area.spec.ts` | the same third household, phone only | the spec writes its `area-use.json`: no diary for three months |
| `app-pages.spec.ts` | none: `tests/DAOlicious.AppPages.Host` on port 5243 | taps the content of the native app, with sample data in memory |

Shared helpers are in `tests/fixtures.ts` (console-error guard and more) and
`tests/axe.ts` (accessibility checks); made-up data for the run is in `fixtures/`.
`perf-budget.json` is the ratchet the performance specs check (`perf-budget`: files, LCP, CLS;
`instant-budget`: taps and stored pages on a slow network). `tests/core-jobs.spec.ts` times
the five core jobs in taps from their tab (target 2); a job above it has its current count as
a ceiling in the spec that may only go down.

## Changes to the knowledge base

Such a change reaches these tests in two ways, so in a pull request CI leaves out the rest
(`scripts/ci-scope.sh`; `master` always runs everything):

- **Through the demo data.** `fixtures/demo-data.json` is the seeded data as the ingest rates it.
  When a change rates it differently, CI and `scripts/check.sh dotnet` fail: run
  `scripts/demo-data.py`, read the difference, commit the file. A changed file starts all tests.
  Two pull requests that are green on their own can together rate a demo recipe differently;
  the unit job on `master` then fails until the file is written again.
- **Through what a test rates itself** by importing, editing or scanning. Those tests carry
  `{ tag: '@ingest' }` and always run: `scripts/e2e.sh --project=handy --project=handy-fresh --no-deps --grep @ingest`.

## Rules

- A test that imports, edits or scans something gets `{ tag: '@ingest' }` (see above).

- Every new or changed interactive control gets a test here that runs on the phone
  ([developer build playbook](../docs/automation/developer-build.md), definition of done).
- The UI is in German (`de-CH`): find elements by role and visible text, as a person would.
- Only demo data and made-up names, never real recipes or people.
