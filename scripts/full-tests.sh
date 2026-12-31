#!/usr/bin/env bash
# Starts all tests of an approved pull request (.github/workflows/full-tests.yml), once per head.
#
#   scripts/full-tests.sh <pr> <approved head sha> [--fixes-master]
#
# Prints `full_tests=started|exists|no (<reason>)`; exit code 1 only when GitHub cannot be read.
# It starts nothing for a head that moved on, a draft, a conflict (GitHub runs no workflow then),
# a stacked PR, or while master is red: the tests run on the merge with master and would fail too.
# --fixes-master skips that last rule, for the PR that repairs master.
set -euo pipefail
repo="Marvin-Mueller/DAOlicious" label="auto:full-ci"
pr="${1:?PR number}" sha="${2:?approved head SHA}" fixes="${3:-}"
no() { echo "full_tests=no ($1)"; exit 0; }

read -r state draft base head mergeable < <(gh api "repos/$repo/pulls/$pr" \
  --jq '[.state, .draft, .base.ref, .head.sha, .mergeable] | map(tostring) | join(" ")')
[ -n "${mergeable:-}" ] || { echo "PR $pr not readable" >&2; exit 1; }
[ "$state" = open ] || no "the PR is $state"
[ "$draft" = false ] || no "still a draft"
[ "$head" = "$sha" ] || no "the head moved to $head, it needs a new verdict"
[ "$base" = master ] || no "stacked on $base, start them once the base is master"
[ "$mergeable" != false ] || no "conflict with master"

# GitHub lists a run for every label; only those named "Full tests" ran anything.
runs=$(gh api "repos/$repo/actions/workflows/full-tests.yml/runs?head_sha=$sha&per_page=100" --jq '
  [.workflow_runs[] | select((.display_title | startswith("Full tests")) and .conclusion != "cancelled")]
  | .[0] // empty | "run \(.id), \(.conclusion // .status)"')
[ -z "$runs" ] || { echo "full_tests=exists ($runs)"; exit 0; }

if [ "$fixes" != --fixes-master ]; then
  master=$(gh api "repos/$repo/actions/workflows/ci.yml/runs?branch=master&status=completed&per_page=1" \
    --jq '.workflow_runs[0].conclusion')
  [ "$master" = success ] || no "master CI is $master"
fi

# Only adding a label is an event, so one left from an earlier head comes off first.
gh api -X DELETE "repos/$repo/issues/$pr/labels/$label" >/dev/null 2>&1 || true
gh api -X POST "repos/$repo/issues/$pr/labels" -f "labels[]=$label" >/dev/null
echo "full_tests=started"
