#!/usr/bin/env bash
# What a CI run has to check, written to $GITHUB_OUTPUT (or stdout) as scope=…:
#   full        everything (the default; every PR with code changes, manual runs)
#   docs        the PR changes nothing but documentation: the .NET job only builds and runs
#               the backlog and docs tests (the roadmap page reads docs/automation/ideas.md), the
#               other code jobs skip their work
#   superseded  a master push whose commit is no longer the tip of master: a newer push
#               runs CI on the combined state, so this run ends green without checking.
#               Master runs never cancel each other (a cancelled run turns the README badge
#               to "failing"), so this keeps the waiting ones cheap.
# Documentation means docs/ (without docs/assets/, which the ingest tests read) and Markdown
# files in the repo root (without CHANGELOG.md, which the app embeds as "News"), plus the
# pause switch .automation-paused, which no build or test reads, so pausing and resuming the
# automation does not wait for the full suite.
# Needs the PR merge commit with its first parent (actions/checkout with fetch-depth: 2).
set -euo pipefail
out=${GITHUB_OUTPUT:-/dev/stdout}
scope=full
if [ "${GITHUB_EVENT_NAME:-}" = "pull_request" ] && files=$(git diff --name-only HEAD^1 HEAD 2>/dev/null) \
   && [ -n "$files" ]; then
  code=$(printf '%s\n' "$files" | grep -Ev '^docs/' | grep -Ev '^[^/]+\.md$' | grep -Fxv '.automation-paused' || true)
  code+=$(printf '%s\n' "$files" | grep -E '^docs/assets/|^CHANGELOG\.md$' || true)
  [ -n "$code" ] || scope=docs
  printf 'Changed files:\n%s\n' "$files" >&2
elif [ "${GITHUB_EVENT_NAME:-}" = "push" ] && [ "${GITHUB_REF:-}" = "refs/heads/master" ]; then
  tip=$(git ls-remote origin refs/heads/master | cut -f1)
  if [ -n "$tip" ] && [ "$tip" != "${GITHUB_SHA:-}" ]; then
    scope=superseded
    echo "master is at $tip already; that push runs CI on the combined state." >&2
  fi
fi
echo "scope=$scope" | tee -a "$out" >&2
