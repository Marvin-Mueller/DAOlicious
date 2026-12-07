# Privacy notice

- Status: done (PR #54)
- Date: 2026-12-07
- Origin: automatic (backlog entry `privacy`)

## Problem and benefit
The repository is public and more people sign in with their own passkey. The app holds
health data (intolerances, allergies, diets) and sends recipe content to outside services
during import, but nowhere says so. A short, plain privacy notice builds trust and is
required now that the code is public (feature map, principles).

## Alternatives
- A paragraph in the FAQ under "Help and tours": too long for an accordion, and hard to link.
- A legal-style document: unreadable on a phone and not what a household app needs.
- Chosen: a short page `/datenschutz` with four sections, linked as a row in Help and tours.

## Design
- `Components/Pages/PrivacyPage.razor`: what the app stores (recipes, people, lists and
  plans, sign-in; where it lives), what stays in the browser (cookies only for the app to
  work, offline copies), where data goes (import to the recipe site and Claude, markets to
  OpenStreetMap, videos only on play, Bring! only on send, feedback to a private GitHub
  issue without a name), and how to delete.
- Row in `HelpSettings.razor`, texts in all five locale files, style reuses the news item
  rhythm (`news.css`), one new class for the lead line.
- Facts checked against the code: data files (`docs/architecture.md`), cookies (`dao-*`),
  outside hosts (Overpass, tiles, youtube-nocookie, Vimeo, Bring deeplink), feedback
  entries carry no name (`FeedbackStore`), backups as private artifacts (operations.md),
  Fly region `fra`, Claude calls only in the ingest (`llm_role`, `llm_translate`,
  `extract_draft`) with recipe content only.

## Architecture
Web only, static texts, no data access, no new dependency. Runtime stays read-only.

## Tests
`PrivacyPageTests`: page renders all sections and names Claude and OpenStreetMap; the
help section links to it. Locale tests cover the keys.

## Risks
The text can go stale when a new outside service or data file is added. The page's
Razor comment asks to keep it in step with `docs/architecture.md`.

## Acceptance criteria
Reachable from Settings → Help and tours, readable at 390 px in light and dark, all
languages complete, no hard-coded text.

## Out of scope
Legal imprint, cookie banner (no tracking cookies, so none is needed), self-service
account deletion.
