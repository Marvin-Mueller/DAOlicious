#!/usr/bin/env bash
# What a CI run has to check, written to $GITHUB_OUTPUT (or stdout):
#   docs_only=true   the PR changes nothing but documentation: the .NET job only builds and
#                    runs the backlog test (the roadmap page reads docs/automation/ideas.md),
#                    the other code jobs skip their work.
# Documentation means docs/ (without docs/assets/, which the ingest tests read) and Markdown
# files in the repo root (without CHANGELOG.md, which the app embeds as "News").
# Pushes to master and manual runs always check everything. Needs the PR merge commit
# with its first parent (actions/checkout with fetch-depth: 2).
set -euo pipefail
out=${GITHUB_OUTPUT:-/dev/stdout}
docs_only=false
if [ "${GITHUB_EVENT_NAME:-}" = "pull_request" ] && files=$(git diff --name-only HEAD^1 HEAD 2>/dev/null) \
   && [ -n "$files" ]; then
  code=$(printf '%s\n' "$files" | grep -Ev '^docs/' | grep -Ev '^[^/]+\.md$' || true)
  code+=$(printf '%s\n' "$files" | grep -E '^docs/assets/|^CHANGELOG\.md$' || true)
  [ -n "$code" ] || docs_only=true
  printf 'Changed files:\n%s\n' "$files" >&2
fi
echo "docs_only=$docs_only" | tee -a "$out" >&2
