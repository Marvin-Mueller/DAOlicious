#!/usr/bin/env bash
# Guardrails for DAOlicious (runs in every CI, see docs/automation/README.md).
# 1. The Fly cost cap stays untouched.
# 2. No private data (recipe DB, images, PDFs, full SIGHI list) in the repo.
# 3. Auto PRs (branch auto/*) must not change infrastructure and playbooks.
# 4. File size limited (against sprawl).
# 5. No tool or AI identity in commits (author, committer, trailers).
set -euo pipefail
cd "$(dirname "$0")/.."
fail=0
err() { echo "::error::$*"; fail=1; }

need() { grep -Eq "$2" "$1" || err "$1: expected '$2' (cost cap)"; }
need fly.toml '^\s*min_machines_running\s*=\s*0\s*$'
need fly.toml '^\s*auto_stop_machines\s*=\s*"(stop|suspend)"\s*$'
need fly.toml '^\s*size\s*=\s*"shared-cpu-1x"\s*$'
need fly.toml '^\s*memory\s*=\s*"512mb"\s*$'
need fly.toml '^\s*initial_size\s*=\s*"1gb"\s*$'
[ "$(grep -c '^\[\[vm\]\]' fly.toml)" = "1" ] || err "fly.toml: exactly one [[vm]] block allowed"
grep -Eq '^\s*count\s*=' fly.toml && err "fly.toml: 'count' not allowed"
grep -q -- '--ha=false' .github/workflows/deploy.yml || err "deploy.yml: --ha=false missing"
grep -Eq 'fly(ctl)? +scale' .github/workflows/*.yml && err "Workflows: 'fly scale' not allowed"

bad=$(git ls-files -z | tr '\0' '\n' | grep -Ei '\.(db|sqlite|sqlite3|pdf)$|^data/recipe-images/|^data/market-logos/.*\.(svg|png)$' || true)
[ -z "$bad" ] || err "Private data in the repo: $bad"

# 2b. The SIGHI list is not openly licensed (ADR 0016): the full list lives in the
#     private repo DAOlicious-data. Only the small demo excerpt here, capped.
if [ "${REPO_PRIVATE:-true}" = "false" ] && git ls-files --error-unmatch data/sighi-cache.json >/dev/null 2>&1; then
  err "Public repo: data/sighi-cache.json belongs in the private repo DAOlicious-data"
fi
demo_n=$(grep -c '"canonical_name"' data/sighi-demo.json || true)
[ "$demo_n" -le 30 ] || err "data/sighi-demo.json has $demo_n entries (limit 30): only a demo excerpt, no copy of the SIGHI list"

# 4. No sprawl: production files at most 450 lines. Split larger files.
max_lines=450
while IFS= read -r f; do
  n=$(wc -l < "$f")
  [ "$n" -le "$max_lines" ] || err "$f has $n lines (limit $max_lines): split into smaller modules"
done < <(git ls-files 'src/*.cs' 'src/*.razor' 'ingest/daolicious_ingest/*.py' 'extension/src/*.ts')

# 5. Every CSS token used is defined. A missing var(--x) silently drops out
#    (e.g. switch without a knob, 2026-12-07).
web=src/DAOlicious.Web
used=$(grep -rhoE 'var\(--[a-zA-Z0-9-]+' "$web/wwwroot" "$web/Components" 2>/dev/null | sed 's/var(//' | sort -u)
defined=$(grep -rhoE '(^|[;{ ])--[a-zA-Z0-9-]+ *:' "$web/wwwroot" "$web/Components" 2>/dev/null | grep -oE -- '--[a-zA-Z0-9-]+' | sort -u)
undef=$(comm -23 <(echo "$used") <(echo "$defined") | tr '\n' ' ')
[ -z "${undef// /}" ] || err "CSS tokens used but not defined: $undef"

# 6. No flicker: every form goes through Blazor's enhanced navigation
#    (data-enhance), no meta refresh, no disabling of enhanced navigation.
# Whole tags (may span lines), Razor comments stripped; EditForm needs Enhance.
plain=$(find "$web/Components" -name '*.razor' -print0 | xargs -0 perl -0777 -ne '
  s/\@\*.*?\*\@//gs;
  while (/(<form\b[^>]*>|<EditForm\b[^>]*>)/g) {
    my $t = $1;
    next if $t =~ /^<form/ && $t =~ /\bdata-enhance\b(?!="false")/;
    next if $t =~ /^<EditForm/ && $t =~ /\bEnhance\b/;
    print "$ARGV: $t\n";
  }')
[ -z "$plain" ] || err "Form without data-enhance (reloads the page visibly): $plain"
noenh=$(grep -rnE --include='*.razor' 'http-equiv="refresh"|data-enhance-nav="false"' "$web/Components" || true)
[ -z "$noenh" ] || err "Full reload forced (meta refresh or data-enhance-nav=false): $noenh"

branch="${GITHUB_HEAD_REF:-$(git rev-parse --abbrev-ref HEAD)}"
if [[ "$branch" == auto/* ]]; then
  git fetch -q origin master
  protected='^(fly\.toml|\.github/|scripts/guardrails\.sh|scripts/ci-scope\.sh|scripts/setup-cloud\.sh|scripts/run-budget\.sh|scripts/full-tests\.sh|scripts/newer-deploy\.sh|scripts/memory-check\.py|scripts/backup\.sh|deploy/restore-data\.sh|scripts/watch-live\.py|\.claude/settings\.json|tests/DAOlicious\.Architecture\.Tests/|docs/automation/(README|developer|developer-build|reviewer|reviewer-checklist|reviewer-deps|limits|background|idea-finder|operations)\.md|scripts/auto-triage\.py|\.automation-paused|\.automation-finish-only)'
  # --no-renames also lists the old path of a moved file, -z leaves unusual names unquoted.
  touched=$(git diff -z --no-renames --name-only origin/master...HEAD | tr '\0' '\n' | grep -E "$protected" || true)
  [ -z "$touched" ] || err "Auto PR changes protected files: $touched"
  changed=$(git diff --name-only origin/master...HEAD)
  if grep -Eq '^(src/|extension/src/)' <<<"$changed"; then
    # One file per change in changelog.d/ (ADR 0023); editing the shared changelogs
    # directly (CHANGELOG.md and Locales/changelog/de.md) still counts.
    added=$(git diff --name-only --diff-filter=A origin/master...HEAD)
    if ! grep -Eq '^changelog\.d/.+\.md$' <<<"$added"; then
      grep -qx 'CHANGELOG.md' <<<"$changed" && grep -qx 'src/DAOlicious.Web/Locales/changelog/de.md' <<<"$changed" \
        || err "Auto PR changes the app, but adds no changelog entry (a new file in changelog.d/, see changelog.d/README.md)"
    fi
  fi
fi

# 7. Glossary: a verdict is "Passt / Mit Anpassung / Passt nicht" in every language,
#    never a colour ("grünes Rezept", "green ones first"; docs/design/README.md, glossary).
#    Keys where the colour word means something else are allowed by name.
colour_ok='^"(Theme\.Accent\.[A-Za-z]+|Why\.Measured\.Group\.RedWine|Access\.Agent\.New|Diary\.Complaint\.Skin|Diary\.Test\.CheckHint)"$'
colours=$(grep -HnoiE '"[^"]+": "[^"]*\b(gr(ü|ue)e?n(e|en|es|er|s|i)?|gelb(e|en|es|er)?|gäub(e|i)?|gääl|gäl(b|i)?e?|rot(e|en|es|er)?|green|yellow|red|verdes?|amarill[oa]s?|roj[oa]s?)\b' \
  "$web"/Locales/*.json | grep -oE '^[^:]+:[0-9]+:"[^"]+"' \
  | while IFS=: read -r file line key; do grep -Eq "$colour_ok" <<<"$key" || echo "$file:$line $key"; done)
[ -z "$colours" ] || err "UI text names a verdict by its colour (use Passt / Mit Anpassung / Passt nicht): $colours"

# 5. Every commit is the maintainer's (CLAUDE.md, "Conventions"). A single commit with a tool
#    identity in a PR makes GitHub add a Co-authored-by trailer to the squash commit and
#    list the tool as a repo contributor, which cannot be undone without rewriting
#    master. CI passes the range (PR: base..head, push: before..after); locally the
#    commits not yet on origin/master are checked.
range="${COMMIT_RANGE:-origin/master..HEAD}"
if [ "${range%%..*}" = "0000000000000000000000000000000000000000" ] || ! git rev-parse -q --verify "${range%%..*}^{commit}" >/dev/null; then
  range="${range##*..}~1..${range##*..}"
fi
tool_id='claude|anthropic'
tool_trailer='^(co-authored-by:.*(claude|anthropic)|claude-session:|.*generated with \[?claude)'
while IFS= read -r c; do
  who=$(git log -1 --format='%an <%ae> / %cn <%ce>' "$c")
  grep -Eiq "$tool_id" <<<"$who" && err "Commit ${c:0:7} has a tool identity ($who): set git user.name/email to the maintainer's (scripts/setup-cloud.sh) and rewrite the branch commit"
  git log -1 --format=%B "$c" | grep -Eiq "$tool_trailer" && err "Commit ${c:0:7} carries a tool attribution trailer: remove it from the message"
done < <(git rev-list "$range" 2>/dev/null || true)

[ "$fail" = 0 ] && echo "Guardrails ok"
exit "$fail"
