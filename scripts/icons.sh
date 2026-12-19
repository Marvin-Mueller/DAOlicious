#!/usr/bin/env bash
# Regenerates every icon and the favicon from the one source of the mark
# (scripts/icons/brand.cjs, ADR 0087): web app, PWA, native app, extension, README logo.
#   scripts/icons.sh
# Needs the preinstalled Playwright.
set -euo pipefail
cd "$(dirname "$0")/.."
NODE_PATH="${NODE_PATH:-$(npm root -g)}" node scripts/icons/brand.cjs
