#!/usr/bin/env bash
# Folds the changelog.d fragments released before a day (default: today, UTC) into
# CHANGELOG.md and src/DAOlicious.Web/Locales/changelog/{de,es}.md and deletes them
# (changelog.d/README.md, ADR 0023). Release times come from git exactly as the deploy
# stamps them, and the merge is the app's own, so the in-app News does not change.
# Needs the full history of origin/master: git fetch --unshallow origin master
set -euo pipefail
cd "$(dirname "$0")/.."

cutoff=${1:-$(date -u +%F)}
if [ "$(git rev-parse --is-shallow-repository)" = true ]; then
  echo "Shallow clone: run 'git fetch --unshallow origin master' first." >&2
  exit 1
fi

tmp=$(mktemp)
trap 'rm -f "$tmp"' EXIT
for f in changelog.d/*.md; do
  name=$(basename "$f" .md)
  if [ "$name" = README ]; then continue; fi
  at=$(git log origin/master --diff-filter=A --format=%cI -- "$f" | tail -n 1)
  if [ -n "$at" ]; then echo "$name $at"; fi
done > "$tmp"

dotnet run scripts/fold-changelog/Fold.cs -- "$PWD" "$tmp" "$cutoff"
for f in CHANGELOG.md src/DAOlicious.Web/Locales/changelog/de.md src/DAOlicious.Web/Locales/changelog/es.md; do
  # Merge leaves a double blank line before older versions; squeeze it.
  cat -s "$f" > "$tmp.md" && mv "$tmp.md" "$f"
done
