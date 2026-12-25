<!-- Pull requests are limited to maintainers (see CONTRIBUTING.md). Contributors: please open an issue instead. -->

## What and why

<!-- What does this change, and which problem does it solve? Link the issue: "Closes #123". -->

## How it was checked

<!-- Tests added or run, scripts/check.sh, manual checks. -->

## Visual check

<!-- UI changes only: phone screenshots in light and dark mode, opened sheets, repetitions that stay and why. Per changed screen: words on the first phone screen before and after, and every text of the app that stays with the reason it is not a picture, symbol, bar, ring or motion; every event (added, ticked, saved ...) and its motion (skill `ui-design`, "Show, don't write"). Otherwise delete this section. -->

## Checklist

- [ ] `scripts/check.sh` passes locally
- [ ] Runtime stays read-only: no scraping, scoring or LLM calls outside the ingest
- [ ] User-visible change: a new changelog fragment in `changelog.d/` (en, de, es)
- [ ] New UI texts only in `src/DAOlicious.Web/Locales/*.json`
- [ ] No third-party recipe texts or images, no real names or health data, no SIGHI list
