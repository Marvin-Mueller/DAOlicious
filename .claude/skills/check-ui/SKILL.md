---
name: check-ui
description: Start the DAOlicious web app locally with demo recipes and take phone screenshots (light and dark) to look at UI changes yourself. Use after every change to Razor pages, CSS or texts and when reviewing UI PRs.
---

# Checking the UI at phone size

Users use the app mainly on their phones. A UI change only counts as done once you
have looked at it at 390 px width.

## 1. Create the demo DB and start the app

```bash
cd "$CLAUDE_PROJECT_DIR"
rm -rf /tmp/dao-ui-data && mkdir -p /tmp/dao-ui-data
[ -f data/nutrition-cache.json ] || export DAOLICIOUS_NUTRITION_TABLE="$PWD/data/nutrition-demo.json"
ingest/.venv/bin/python ingest/seed_demo.py --db /tmp/dao-ui-data/recipes.db --journey
cp e2e/fixtures/markets.json /tmp/dao-ui-data/
[ -f data/sighi-cache.json ] || export DAOLICIOUS_SIGHI_CACHE="$PWD/data/sighi-demo.json"
ASPNETCORE_ENVIRONMENT=Development Daolicious__DbPath=/tmp/dao-ui-data/recipes.db \
  DAOLICIOUS_LLM_FIXTURE="$PWD/e2e/fixtures/generated-draft.json" Daolicious__Ingest__PythonPath="$PWD/ingest/.venv/bin/python" \
  dotnet run --project src/DAOlicious.Web --no-launch-profile --urls http://localhost:5241 \
  > /tmp/dao-web.log 2>&1 &
until curl -sf localhost:5241/healthz >/dev/null; do sleep 2; done
```

- `ASPNETCORE_ENVIRONMENT=Development` is required, otherwise the `_framework/*` files are missing (500).
- No password set, so no login. The demo DB has one green, one yellow and one
  red recipe; red ones are hidden by default (`/recipes?showRed=true`).
- The nutrition table and the markets are made-up demo data; without them the recipe page has no
  nutrition label and the markets page no shop to tap.
- `DAOLICIOUS_LLM_FIXTURE` gives every drafted recipe the same fixed answer, so the drafting
  buttons show and work without a Claude key. Only for the app: exported, it breaks the ingest tests.
- If `ingest/.venv` is missing: `scripts/setup-cloud.sh --force`.

## 2. Screenshots

```bash
node .claude/skills/check-ui/screenshots.cjs                      # start, all, first recipe, profiles, import, /design
node .claude/skills/check-ui/screenshots.cjs http://localhost:5241 /tmp/dao-ui / /recipe/red-shakshuka
```

The script uses the preinstalled Playwright and, on the phone (390 × 844,
`deviceScaleFactor: 2`) and the desktop (1440 × 900, files prefixed `desktop-`),
each in light and dark (`prefers-color-scheme`), takes two images per page into `/tmp/dao-ui/`: `*-screen.png` (first screen, as on the phone, with
the tab bar) and `*-full.png` (whole page, tab bar hidden). It reports horizontal
scrolling and console errors. Look at the images with the Read tool. `/design` is the
catalog of all building blocks: good for checking tokens and components in both themes.

### Repeated information (sheets and folds)

```bash
NODE_PATH=$(npm root -g) node .claude/skills/check-ui/repeats.cjs                      # main pages, first recipe
NODE_PATH=$(npm root -g) node .claude/skills/check-ui/repeats.cjs http://localhost:5241 /tmp/dao-ui/views /week /recipe/red-shakshuka
```

`screenshots.cjs` shows pages at rest, so nobody sees a sheet on them. This script opens every
sheet and unfolds every section (phone, light), saves a picture of each into `/tmp/dao-ui/views/`
and lists the texts that appear more than once in the same view. Give it the changed pages.
The list only says where to look: judge each hit on the picture by the rule "At a glance, without
duplication" in the skill `ui-design`. It knows words, not meaning, so also ask of every picture
whether two places say the same in different words. Empty pages repeat nothing: plan a dish, fill
the list and add a second person first. `NO PICTURE` means the sheet has to be opened by hand.

### Interaction (flicker)

```bash
NODE_PATH=$(npm root -g) node .claude/skills/check-ui/interaction.cjs
```

Needs the app from step 1 on fresh data (the flows change the household; start again from step 1
for a second run). Takes about two minutes. Clicks through the most important flows (filter, recipe,
tabs, theme, save, "Today for", shopping, cooking) and reports per flow whether the page did a full
reload (`fullReload`), the scroll position afterwards and the layout shift (`cls`, with the elements
that moved). Target: `All paths calm`. `MISSING element` means the page changed: point the flow at
the new control in the same PR. Add new flows there.

## 3. What to look for

- Readability and contrast (also in dark mode), text not cut off.
- No horizontal scrolling, tap targets large enough, nothing overlaps.
- Empty, error and success states of the changed page (e.g. empty DB:
  `--db` pointing to a fresh file without seed).
- The reasoning behind the traffic light ("Why yellow?") stays visible.
- For design questions (colors, typography, components, hard rules) the
  skill `ui-design` with the design system in `docs/design/` applies.

## 4. Cleaning up

```bash
pkill -f DAOlicious.Web
```

Do not commit these screenshots. Only use them in PR descriptions when explicitly requested.
The README images are different: they come from `scripts/screenshots.sh` and are
committed (`docs/assets/README.md`).
