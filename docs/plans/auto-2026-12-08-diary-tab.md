# Diary in the main navigation

Status: built · Date: 2026-12-08 · Origin: automatic (Marvin's wish 12a)

## Problem and benefit

The food diary (`/tagebuch`, ADR 0025) sat under Settings → Health, one row on `/profile`.
Logging a meal or complaints is daily use, and the diary will hold nutrition tracking
(`docs/plans/nutrition.md`, wishes 12f to 12h). Two taps through Settings for a daily
action is a sign the diary was bolted on. As a tab it is one tap away from anywhere.

## Alternatives considered

- **Keep it under Settings, add a shortcut on the recipe list**: a second entry point next
  to the "Tolerated it?" link; the place in the navigation would still be wrong.
- **Replace the Week tab with a "Me" hub (diary, profile)**: mixes daily logging with rare
  settings and hides the plan, which is daily use too.
- **Put the diary behind the "?" in the top bar**: that is the place for rare things (help,
  news), the opposite of daily use.

## Fit

1. **Flow and navigation:** the diary becomes the fourth place of the main navigation:
   Recipes, Week, Shopping, Diary, Settings (bottom tab bar on phones, links in the top
   bar from 768 px). That is the design system's maximum of five tabs; the design doc now
   says the bar is full. The report (`/tagebuch/bericht`) keeps the tab active, like a recipe
   keeps "Recipes" active. Walked the whole navigation: the app-icon shortcut and the
   "Tolerated it?" link already pointed at `/tagebuch`; Settings loses its "Health" section,
   which held only this row; help has no text that named the old place; the start tour
   still ends on Settings (people, groups, language), which stays right.
2. **Concepts:** nothing new; same page, same visibility rule (`DiaryAccess`).
3. **Design system:** existing `NavMenu` items; one new line icon `notebook` in `Icon.razor`.
4. **Code architecture:** unchanged; ADR 0025 gets an addendum for the place in the
   navigation.

## Design

- `Components/Layout/NavMenu.razor`: diary item with `data-tour="nav-diary"`, active on
  `tagebuch*`.
- `Components/UI/Icon.razor`: `notebook`.
- `Components/Pages/Profiles.razor`: "Health" section removed; keys `Diary.Section` and
  `Diary.Row.Meta` removed, `Nav.Diary` added in all locales.
- `News/Tours.cs`: tour `tagebuch` (tab, logging, report), linked from the changelog fragment.

## Test strategy

- E2E `e2e/tests/diary-tab.spec.ts` (phone and desktop): tap the tab from the recipe list,
  land on the diary with the tab current, the report keeps it active, Settings has no diary
  link any more. The old "reachable from the settings" test is gone.
- .NET suites (tours and locale checks) green.

## Risks

- Five labels at 320 px are tight ("Einstellungen" fills its column); no horizontal
  scroll from 320 px up, checked at 320, 360 and 375 px.

## Acceptance criteria

- One tap from any page opens the diary; the tab shows as active there and on the report.
- Settings no longer lists the diary.

## Out of scope

- Nutrition tracking itself (12f).
- Hiding the tab for accounts that see no diary (they see the existing empty state).
