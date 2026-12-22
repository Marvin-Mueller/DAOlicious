#!/usr/bin/env bash
# Which CI jobs a run needs (.github/workflows/ci.yml), written to $GITHUB_OUTPUT (or stdout):
#   unit       build of the whole solution with all analyzers, tests of everything but the web app
#   web        true: all tests of the web app; light: only those that read files all over the
#              repo (docs links, backlog, changelog, knowledge base), for every change; false: none
#   e2e        browser tests, as the JSON list of parallel parts to start ([] = none)
#   python, extension, docker
#
#   scripts/ci-scope.sh              the pull request or push of this CI run
#   scripts/ci-scope.sh - < files    try it: one changed path per line
#
# A job is left out only when nothing in the change can reach it, and a path without a rule
# below starts everything. So a new folder is checked in full until someone adds it here.
# The guardrails job (cost cap, stylelint, duplication) always runs and needs no entry.
#
# Pushes to master run everything plus the desktop E2E. A master push that a newer push has
# overtaken runs nothing: the newer run checks the combined state. (Master runs never cancel
# each other, a cancelled run turns the README badge to "failing".)
#
# Needs the PR merge commit with its first parent (actions/checkout with fetch-depth: 2).
set -euo pipefail

unit=false web=light e2e=false python=false extension=false docker=false desktop=false
everything() { unit=true web=true e2e=true python=true extension=true docker=true; }

# The image copies what publish makes of these files, which the .NET jobs compile and test (in
# Debug; an error only a Release build shows would surface on master). New projects, packages
# and data files can break the image alone.
image() {
  case "$1" in
    *.cs | *.razor | *.css | *.js | src/DAOlicious.Web/Locales/*) ;;
    *) docker=true ;;
  esac
}

for_path() {
  case "$1" in
    # The ingest tests and the README screenshots read the demo photos.
    docs/assets/*) python=true; e2e=true ;;
    # The roadmap page parses the backlog, the docs tests check links and ADRs.
    docs/*) ;;
    # Shown as "News" in the app; NewsTests parse every entry.
    CHANGELOG.md | changelog.d/*) ;;
    .automation-paused | .automation-finish-only | .claude/* | .github/ISSUE_TEMPLATE/* | .github/pull_request_template.md | .github/dependabot.yml) ;;
    # Other workflows do not run here; the guardrails job checks their cost limits.
    .github/workflows/ci.yml) everything ;;
    .github/workflows/*) ;;

    # Tools of the automation and the maintainer: no build, no test and no page reads them.
    scripts/auto-triage.py | scripts/run-budget.sh | scripts/scorecard.py | scripts/guardrails.sh | scripts/stylelint.sh \
      | scripts/duplication.sh | scripts/check.sh | scripts/live-check.sh | scripts/setup-cloud.sh | scripts/zap-* \
      | scripts/screenshots.sh | scripts/screenshots/* | scripts/icons.sh | scripts/icons/* | scripts/phosphor.sh | scripts/phosphor/*)
      ;;
    scripts/coverage-floor.py | tests/coverage-floor.json) unit=true ;;
    scripts/e2e.sh) e2e=true ;;

    extension/*) extension=true ;;
    e2e/*) e2e=true ;;

    # The unit job builds every test project with the analyzers, whichever tests changed.
    tests/DAOlicious.Web.Tests/*) unit=true web=true ;;
    # The ingest tests read the golden files of these two.
    tests/DAOlicious.Ingest.Cli.Tests/* | tests/DAOlicious.Knowledge.Tests/*) unit=true python=true ;;
    tests/DAOlicious.App.Core.Tests/* | tests/DAOlicious.Architecture.Tests/* | tests/DAOlicious.Data.Tests/* \
      | tests/DAOlicious.Domain.Tests/*) unit=true ;;

    # The native app has its own workflow (app.yml); only source-reading tests see it here.
    src/DAOlicious.App/*) unit=true web=true ;;
    # The web app never references the knowledge base (docs/architecture.md); the browser tests do
    # see it, because the ingest rates their demo recipes with it.
    src/DAOlicious.Knowledge/* | src/DAOlicious.Ingest.Cli/*) unit=true e2e=true python=true; image "$1" ;;
    # The ingest tests check their icon names against the sprite.
    src/DAOlicious.Web/wwwroot/img/*) unit=true web=true e2e=true python=true; image "$1" ;;
    src/DAOlicious.Web/* | src/DAOlicious.UI/* | src/DAOlicious.App.Core/*) unit=true web=true e2e=true; image "$1" ;;
    src/* | ingest/* | data/*) unit=true web=true e2e=true python=true; image "$1" ;;
    deploy/*) web=true docker=true ;;
    Dockerfile | .dockerignore) docker=true ;;

    # Markdown in the repo root (README, CLAUDE.md …).
    */*) everything ;;
    *.md) ;;
    *) everything ;;
  esac
}

if [ "${1:-}" = "-" ]; then
  while IFS= read -r path; do for_path "$path"; done
elif [ "${GITHUB_EVENT_NAME:-}" = "pull_request" ] \
  && files=$(git -c core.quotePath=false diff --name-only --no-renames HEAD^1 HEAD 2>/dev/null) && [ -n "$files" ]; then
  printf 'Changed files:\n%s\n' "$files" >&2
  while IFS= read -r path; do for_path "$path"; done <<< "$files"
elif [ "${GITHUB_EVENT_NAME:-}" = "push" ] && [ "${GITHUB_REF:-}" = "refs/heads/master" ]; then
  tip=$(git ls-remote origin refs/heads/master | cut -f1)
  if [ -n "$tip" ] && [ "$tip" != "${GITHUB_SHA:-}" ]; then
    web=false
    echo "master is at $tip already; that push runs CI on the combined state." >&2
  else
    everything
    desktop=true
  fi
else
  everything
  desktop=true
fi

# Each part starts its own app and demo households. The fresh household is one part, because
# its projects depend on each other and Playwright would repeat that chain in every shard.
parts=()
if [ "$e2e" = true ]; then
  parts+=('{"name":"phone 1/2","args":"--project=handy --project=handy-plan --shard=1/2"}')
  parts+=('{"name":"phone 2/2","args":"--project=handy --project=handy-plan --shard=2/2"}')
  parts+=('{"name":"fresh household","args":"--project=handy-fresh"}')
  [ "$desktop" = false ] || parts+=('{"name":"desktop","args":"--project=desktop"}')
fi
e2e="[$(IFS=,; echo "${parts[*]:-}")]"

for job in unit web e2e python extension docker; do
  echo "$job=${!job}"
done | tee -a "${GITHUB_OUTPUT:-/dev/null}"
