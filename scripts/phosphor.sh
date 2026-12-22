#!/usr/bin/env bash
# Regenerates the Phosphor icon paths (src/DAOlicious.UI/Components/UI/IconPaths.cs) from the
# pinned @phosphor-icons/core package and scripts/phosphor/map.json (docs/design/README.md,
# "Icons"), plus the native app's bar icons ("tab" or "bar": true in map.json). Add an icon: one line in map.json, then run this script.
set -euo pipefail
cd "$(dirname "$0")/.."

version=2.1.1
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
(cd "$tmp" && npm pack --silent "@phosphor-icons/core@$version" >/dev/null && tar xzf ./*.tgz)
node scripts/phosphor/build.mjs "$tmp/package" src/DAOlicious.UI/Components/UI/IconPaths.cs src/DAOlicious.App/Resources/Images
