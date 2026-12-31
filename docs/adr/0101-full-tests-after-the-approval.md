# 0101. All tests run once, after the approval

- Status: accepted
- Date: 2026-12-31

## Context
GitHub Free runs 20 jobs at a time for the whole account. Every push to a pull request started all
tests, about 78 job-minutes, and a pull request had three such runs on average (2026-12-25 to 12-31).
At times 240 jobs waited, while half of the runners tested heads that already had changes requested.
Of 179 runs about 23 found something in the web or browser tests, apart from one test that was red for
everybody. Half of the web test failures came from tests that only read source files and take
half a minute; the rest of that work rarely told the reviewer anything.

## Decision
- **Every push** runs the short checks (`ci.yml`): guardrails, build with analyzers, unit and
  architecture tests, the web tests that only read source files, ingest, extension.
  CodeQL and the app build stay on every push as well: the cloud sessions cannot compile the app,
  so its authors need that answer early.
- **Once per approved head**, `full-tests.yml` runs all .NET tests, the browser tests and the Docker
  image on the merge with the current `master`. The label `auto:full-ci` starts it, set by
  `scripts/full-tests.sh`.
- The required checks ".NET" and "Build Docker image" come only from that run. Before it they are
  missing, and GitHub refuses a merge with a missing check. A push makes a new head without them,
  so nothing untested gets in, also with auto-merge on. The ruleset stays as it is.
- The label starts tests and approves nothing: the merge still needs a verdict for exactly that head.

## Consequences
- **A skipped check counts as passed in a ruleset.** Every other label starts a run of
  `full-tests.yml` in which all jobs are skipped, so none of them may carry a required name. The
  reporting job takes its name from a matrix, which GitHub fills in only when the job runs. For the
  same reason `ci.yml` must have no job with one of these two names.
- The unit tests run a second time after the approval. They are not a required check of their own, and
  the second run also finds what only breaks together with a newer `master`.
- A failure can show up after the approval. The pull request then stays open, and goes back like any
  other with red CI.
- A merge comes about one full run later than an approval.

## Rejected alternatives
- **`workflow_dispatch` instead of a label:** its checks did not satisfy the ruleset (tried 2026-12-07).
- **Starting on the review comment:** `issue_comment` runs on `master`, its checks never reach the head.
- **A failing placeholder check before the approval:** every open pull request would look red, and the
  triage would hand it back.
- **A merge queue:** not available for repositories of a personal account.
