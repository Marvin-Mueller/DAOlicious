#!/usr/bin/env bash
# Prints the commit of a newer deploy run that takes this one's changes live, nothing if there
# is none (.github/workflows/deploy.yml, step "Wait for a quiet moment").
#   scripts/newer-deploy.sh      needs GITHUB_REPOSITORY, GITHUB_RUN_NUMBER and a token for gh
#
# It asks for runs, not for the head of master: a merge that cannot change the image (docs,
# tests, E2E, extension) starts no deploy, so handing over to it would leave the change offline.
# Counts: a run that waits or works, and one that succeeded (when an older run is started again
# later, it must not put the old state back). A green run may itself have left its changes to a
# later one, so after a rollback use "Run workflow" on master instead of re-running an old run.
# A cancelled or failed run takes nothing live.
# Without an answer from GitHub it fails, and the caller goes on with its own deploy.
set -euo pipefail

gh api "repos/$GITHUB_REPOSITORY/actions/workflows/deploy.yml/runs?branch=master&per_page=30" \
  | jq -r --argjson own "$GITHUB_RUN_NUMBER" '
      [.workflow_runs[]
        | select(.run_number > $own and (.status != "completed" or .conclusion == "success"))]
      | max_by(.run_number) | .head_sha // empty'
