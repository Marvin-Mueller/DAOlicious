# Review agent: Dependabot and security alerts

Part of [reviewer.md](reviewer.md); read only when the triage lists Dependabot PRs or new
alerts. Merges follow reviewer.md, step 4.

## 2b. Dependabot

Open PRs from `dependabot[bot]` without `auto:needs-human`, at most three per run,
oldest first. The maintainer has approved that you decide on them yourself.
This also applies while `.automation-paused` is on master (decided 2026-12-19): a paused
review run handles only this file and skips every other step.

1. **Rejected:** If the update is listed in `docs/product/rejected.md`,
   close the PR with a short comment and a reference.
   **New .NET major** (packages whose major follows the .NET major, e.g.
   `Microsoft.Data.Sqlite`, `Microsoft.AspNetCore.*`, `Microsoft.Extensions.*`, or
   `dotnet/*` images): never merge alone. Close the PR and open an issue with label
   `auto:backlog` "Move to .NET <major>" (urgent; the idea agent puts it at the top of the
   backlog). Scope: TargetFramework in `Directory.Build.props`,
   packages, Dockerfile images `<major>.0-resolute`, CI `dotnet-version`, `net<major>.0` paths;
   the setup hook reads the major itself). Reason: principles point 8.
2. **Wait for the short checks** as above. Not all done: next run. ".NET" and "Build Docker image" are
   missing until the full tests run, and turning on auto-merge starts those (reviewer.md, step 4).
   So decide first (points 3 and 4), then post `<!-- auto-review verdict=approve sha=<sha> round=1 -->`
   with a line `Auto-merge on for <sha>.` and turn it on; GitHub merges only if all tests pass.
3. **Minor/patch, CI green:** skim the release notes (in the PR body), merge if CI is
   green (as in point 2). No further review comment needed.
4. **Major or CI red:** read the packages' release notes/changelog (breaking changes).
   - Green and no relevant breaking changes: merge, name the points checked in the
     merge comment.
   - Code changes needed: close the PR with a reason and open an issue with label
     `auto:backlog` for the rework (the idea agent takes it into the
     backlog, a developer pulls it as an auto PR). You push nothing yourself.
   - Deliberately not doing it: additionally a line in `docs/product/rejected.md` (via the
     next auto PR) and name it in the final message.
5. Never merge Dependabot PRs that touch `fly.toml`, workflows or the cost cap
   unless the guardrails are green.

## 2c. Security alerts (Dependabot, CodeQL)

Dependabot alerts and Dependabot security updates are on; CodeQL runs from
`.github/workflows/codeql.yml` (not on drafts or docs-only PRs).
Security beats the "three per run" limit of section 2b.

1. **Dependabot alerts** (every run):
   `gh api "repos/Marvin-Mueller/DAOlicious/dependabot/alerts?state=open&per_page=100"`.
   - A Dependabot security update PR exists: review and merge it first, as in 2b.
   - Fixed version exists but no PR (e.g. transitive dependency): open an issue with
     labels `auto:backlog` and `dependencies` "Update <package> to <version>" (urgent, the
     idea agent puts it at the top).
   - No fix yet, or the vulnerable code path is not used: leave it open and mention it
     in the final message. Never dismiss an alert yourself.
2. **CodeQL in PRs:** the head commit has the check runs `Analyze (<language>)` for the languages the PR changes (picked by the
   `Languages` check, which hands in an empty result for the others) and `CodeQL`. A PR with only CSS, JSON, images,
   `.txt` or `.sh` files has no `Analyze` check, and one that only touches docs, Markdown or `changelog.d/` has none of the three. A failing `CodeQL` check, or annotations on it
   (`gh api repos/Marvin-Mueller/DAOlicious/check-runs/<id>/annotations`), are new
   alerts introduced by the PR: finding "blocking", the developer fixes the code
   (never by weakening the query or with a suppression comment without a reason).
3. **Open CodeQL alerts on `master`:** the session token cannot read
   `code-scanning/alerts` (HTTP 403). Do not work around that. The maintainer sees them under
   "Security and quality"; a thread that gets the list from him fixes real ones by PR
   and dismisses false positives in the GitHub UI with a one-line reason.

