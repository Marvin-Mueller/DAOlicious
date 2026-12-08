# Meal-kit cards in the import help (wish 40c)

Status: done · 2026-12-08 · origin: automatic (developer agent), wish 40c (`meal-kit-help`),
direction 40 of [big-directions.md](big-directions.md#40-cookbook-pages).

## Problem and benefit
Households with meal-kit boxes keep the printed recipe cards. The photo import reads them
already (ADR 0011, up to 6 images per draft), but nothing says so, so people type them.

## Alternatives considered
- **A meal-kit import of its own** (provider accounts or scraping): rejected in
  big-directions (no feature of its own; ToS and accounts).
- **A new help question:** the existing answer "Wie kommt ein Rezept in die App?" is where
  people look; one more question would split it.

## Fit
Only texts: the photo hint on the import page names "Karte aus der Kochbox" next to
cookbook and note, and the help answer on importing says that front and back go into one
draft. No new control, page or concept. Design system untouched.

## Architecture
Locale keys only (`Draft.Photo.Hint`, `Help.Import.A`) in de, en, es, gsw-zh, gsw-be, and a
`data-tour="import-photo"` on the photo hint so the news item can point at it.

## Tests
Existing locale gate (all keys in all languages) and the import page tests; no new logic.

## Out of scope
Book source (40b), provider-specific parsing.
