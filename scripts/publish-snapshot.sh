#!/usr/bin/env bash
# Builds a cleaned snapshot with exactly one commit from a state of this (private) repo,
# which can be pushed as a new public repo (ADR 0016).
# The old history (with the SIGHI list, third-party screenshots, work email) stays in the
# private repo and is not carried over.
#
#   scripts/publish-snapshot.sh <target-dir> [ref]    (ref: default origin/master)
#
# Then in the target directory: git remote add origin <new repo> && git push -u origin master
set -euo pipefail
cd "$(dirname "$0")/.."

target="${1:?Specify the target directory}"
ref="${2:-origin/master}"
[ ! -e "$target" ] || { echo "Target directory $target already exists" >&2; exit 1; }

sha=$(git rev-parse --short "$ref")
mkdir -p "$target"
git archive "$ref" | tar -x -C "$target"

# Data that is not openly licensed stays in the private repo DAOlicious-data.
rm -f "$target/data/sighi-cache.json"

# Checks before the commit. Private names and addresses are deliberately not in this
# script: they come from PRIVATE_PATTERNS (e.g. PRIVATE_PATTERNS='name|mail@company.ch'),
# on a match the script aborts.
fail=0
[ ! -e "$target/data/sighi-cache.json" ] || { echo "SIGHI list in the snapshot" >&2; fail=1; }
shots=$(cd "$target" && ls docs/screenshot-*.png 2>/dev/null || true)
[ -z "$shots" ] || { echo "Old screenshots in the snapshot: $shots" >&2; fail=1; }
demo_n=$(grep -c '"canonical_name"' "$target/data/sighi-demo.json" || true)
[ "$demo_n" -le 30 ] || { echo "sighi-demo.json too large ($demo_n)" >&2; fail=1; }
if [ -n "${PRIVATE_PATTERNS:-}" ]; then
  hits=$(grep -rIilE "$PRIVATE_PATTERNS" "$target" || true)
  [ -z "$hits" ] || { echo "Private details found in:" >&2; echo "$hits" >&2; fail=1; }
fi
[ "$fail" = 0 ] || { echo "Aborted, snapshot not committed: $target" >&2; exit 1; }

author="Marvin Müller <113536472+Marvin-Mueller@users.noreply.github.com>"
(
  cd "$target"
  git init -q -b master
  git add -A
  GIT_AUTHOR_NAME="${author% <*}" GIT_AUTHOR_EMAIL="113536472+Marvin-Mueller@users.noreply.github.com" \
  GIT_COMMITTER_NAME="${author% <*}" GIT_COMMITTER_EMAIL="113536472+Marvin-Mueller@users.noreply.github.com" \
    git commit -q -m "DAOlicious: public start (state $sha of the private repo)"
  git log --format='%h %an <%ae> %s' -1
)
echo "Snapshot ready: $target"
