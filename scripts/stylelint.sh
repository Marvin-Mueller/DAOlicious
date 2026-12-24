#!/usr/bin/env bash
# Design-token lint for all CSS (config: .stylelintrc.json, see docs/design/README.md,
# "Enforcement"). Colours, font sizes and weights, font families, radii, z-index, spacing,
# box shadows and animation times must come from css/tokens.css; tokens.css itself and vendored
# libraries (wwwroot/lib) are exempt. A real exception gets
# `/* stylelint-disable-next-line <rule> -- reason */`.
set -euo pipefail
cd "$(dirname "$0")/.."

# Pinned versions in a cache folder outside the repo (the plugin must sit next to stylelint).
tools="${XDG_CACHE_HOME:-$HOME/.cache}/daolicious-stylelint-18.2.0-1.13.0"
if [ ! -x "$tools/node_modules/.bin/stylelint" ]; then
  npm install --silent --no-audit --no-fund --prefix "$tools" \
    stylelint@18.2.0 stylelint-declaration-strict-value@1.13.0 >/dev/null
fi
exec "$tools/node_modules/.bin/stylelint" --config-basedir "$tools" --max-warnings 0 \
  "src/**/*.css" "$@"
