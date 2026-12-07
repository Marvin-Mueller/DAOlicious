# Plan: show the app version

Status: done · Date: 2026-12-07 · Origin: automatic (backlog `version-in-app`)

## Problem and benefit
Every merge deploys right away, several times a day. Nobody using the app can tell which
version runs on their phone: after a bug report, or when asking "is the new feature
already there?", there is no answer in the app (the offline copy can also lag behind).

## Alternatives considered
- **Bake date and commit in at Docker build** (build args): needs a change in
  `.github/workflows/deploy.yml` (protected for the automation). Not needed: the deploy
  already passes the commit as `DAOLICIOUS_VERSION` (used by `/ops/status` and feedback).
- **A footer on every page**: the phone already has the tab bar at the bottom; a footer
  adds noise to every screen for a detail that matters rarely. Rejected in favour of one
  quiet line at the end of "Help and tours", where "News" already lives.
- Link to the commit on GitHub: technical; "News" is what a user wants to see.

## Design
- `News/AppVersion.ShortCommit`: "5b98a89…" → "5b98a89", "rollback-<sha>" →
  "rollback-<short>", anything else ("dev") unchanged.
- `HelpSettings.razor`: last line "Version 2026.12.07 · 5b98a89", the release date is the
  newest changelog version (`NewsCatalog.Shared.Latest`, the same versions users see under
  "News"); the line links to `/neuigkeiten`. Text key `Help.Version` in all languages.
- `css/news.css`: small, secondary colour, 44 px tap height.

## Architecture
Web project only. Runtime reads configuration and the embedded changelog, no I/O beyond
that, no network.

## Tests
- `AppVersionTests`: shortening rules.
- `NewsTests.Settings_ShowTheRunningVersion_LinkedToNews`: settings page renders the line.

## Acceptance criteria
- Settings → Help shows the release date and short commit, linked to "News".
- Locally "dev" instead of a commit.

## Out of scope
A version check against the server for the offline copy.
