# Roadmap in the UI language

Status: done · Date: 2026-12-08 · Origin: automatic (backlog `roadmap-titles-localized`, UX walkthrough)

## Problem and benefit
`/entwicklung` shows backlog titles and pull request titles in English to everyone. The
app's main users read German, so the page that answers "what is coming?" reads foreign.

## Alternatives considered
- **Keys in `Locales/<code>.json` (`Roadmap.Item.<slug>`)**: every complete language would
  need every key (CI gate), dialects included, and the "every key is used" check would need
  an exception for dynamic keys. Slugs come and go every few hours, so the main UI files
  would churn and conflict. Rejected.
- **German titles in `ideas.md`**: breaks the rule that the repository is English. Rejected.
- **Translate at runtime (LLM or service)**: network call on a page, cost. Rejected (ADR 0022).

## Fit
- Lives where it already is: the titles on the roadmap page; no new page, control or setting.
- Reuses the language model of the UI texts (`UiLanguage`, fallback chain, ß → ss for Swiss
  variants) and the `Locales/` folder that holds every translated text (ADR 0008).
- Nothing restructured; ADR 0022 amended (it said titles stay English).

## Design
- `src/DAOlicious.Web/Locales/roadmap/<code>.json`: flat `"slug": "Title"`, embedded.
  Every entry optional; de and es for all current wishes and ready ideas.
- `Roadmap/RoadmapTitles.cs`: loads once, `For(language, slug, original)`. A language looks
  along its fallback chain only within its base language; otherwise the English original.
- `WorkItem` gets the slug of `auto/<slug>` and `auto/adopt-<n>-<slug>` branches, so the
  "In progress" column (the default on phones) shows the translated title too.

## Architecture
Web project only (meta page, ADR 0022). Pure lookup, no I/O beyond the embedded resource,
no network, nothing on the rating path.

## Tests
`RoadmapTitlesTests`: translation, English fallback, Swiss fallback with ss, Spanish never
German, empty and missing slugs, slugs of auto and adopted branches, embedded files sane.

## Risks
New backlog entries show in English until a translation is added. Keeping the file in
step is a manual step for now (see PR body, "Ideas for later").

## Out of scope
Titles of manual pull requests (`claude/…`), which have no slug.
