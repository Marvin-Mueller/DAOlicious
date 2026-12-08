# Seasonal in planning (wish 19c)

Status: done · 2026-12-08 · origin: automatic (developer agent), wish 19c
(`seasonal-planning`), stage 2 of [auto-2026-12-08-seasonal-design.md](auto-2026-12-08-seasonal-design.md)
after [19b](auto-2026-12-08-seasonal-data.md); [ADR 0039](../adr/0039-seasonal-calendar-as-stored-month-masks.md).

## Problem and benefit
19b shows which recipes are in season, but a household that wants to cook seasonally still
has to scan the list for leaves, and "Fill the week" ignores the season. This stage lets
people choose "In season" in the filter and makes "Fill the week" prefer seasonal recipes,
without ever putting the season above the traffic light or the category order.

## Alternatives considered
- **A sort "in season first"** (design alternative): one more sort option competes with
  "best fit"; a filter is clearer and keeps the verdict order inside it.
- **Season as its own rank in "Fill the week"** (before the category): would put a seasonal
  soup above a main dish. Rejected; the design says "within a category rank".
- **The month of the household's today for every evening:** a week across a month boundary
  would prefer December produce on 1 January. Each evening uses its own month instead.

## Fit (developer.md 4b)
1. **Flow:** the filter is one more toggle in the existing filter sheet of the recipe list
   (next to favourites and "tolerated by everyone"), with its active chip and the existing
   reset; "Fill the week" on `/woche` keeps its button and only orders differently. No new
   page, tab, button or setting.
2. **Concepts:** reads the masks stored in 19b (`RecipeListItem.Season`) and the same month
   source as the marks (`SeasonMonth`); no new store, no new term ("In Saison" like the mark).
3. **Design system:** existing `toggle` + `switch`, `chip--remove`; nothing new. The filter
   button got `data-tour="filter-sheet"` so "Show me" in the news can point at it.
4. **Architecture:** `RecipeListView` (URL `saison=1`, `FilterCount`, `WithoutFilters`,
   `Apply(…, month)`), `WeekFill.Suggest` (pure, month per evening), `Home.razor` passes the
   month and offers the toggle only when some recipe has a seasonal main ingredient (older
   databases without masks never show an always-empty filter). Runtime stays a bit test on
   stored fields (ADR 0001).

## Design
- Filter toggle "In Saison" with hint "Hauptzutaten gerade frisch aus der Schweiz"; shown
  when any evaluated recipe has a recipe mask, or the filter is on.
- `OnlyInSeason` keeps recipes whose `Season.InSeason(month)`; without a month nothing is in
  season. Counted in the filter badge, removed by its chip and by "Filter zurücksetzen".
- "Fill the week": per open evening, first the best-category candidate that is in season in
  that evening's month and shares no main ingredient with the day before or after; else the
  rule as before. Season never lifts a lower category and never beats variety.
- Help "Was heisst „Saison“?" names the filter and the preference.

## Test strategy
- Unit (`SeasonPlanningTests`): filter by month, URL round trip, count and reset, no month =
  nothing; "Fill the week" prefers the seasonal main dish, never lifts a soup above a main
  dish, does not beat variety, uses the evening's month across a month boundary.
- E2E (phone, fresh household, month fixed to July): toggle the filter, the list narrows,
  the chip and "Filter zurücksetzen" clear it; no horizontal scroll.

## Risks
- Few seasonal recipes in a household: the filter may show a short list; the existing empty
  state with "reset" covers zero hits.

## Acceptance criteria
- Filter works, is counted, removable and reset; "Fill the week" prefers seasonal recipes
  within a category; help and news say so; tests green.

## Out of scope
- A second region and its choice; seasonal substitutes; season in the shopping list.
