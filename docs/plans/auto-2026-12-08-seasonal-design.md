# Seasonal and regional: design (wish 19a)

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 19a
(`seasonal-design`), direction 19 of [big-directions.md](big-directions.md#19-seasonal-and-regional).
Decision: [ADR 0039](../adr/0039-seasonal-calendar-as-stored-month-masks.md).
Mock-up: [`docs/design/mockups/seasonal.js`](../design/mockups/seasonal.js).

## Problem and benefit
Households cooking around an intolerance already have fewer recipes to choose from. Knowing
which of the suitable ones fit the month helps in the shop (cheaper, fresher, local) and in
planning. Nothing in the app knows the season today, so "Fill the week" suggests asparagus
in November.

## Fit (developer.md 4b)
1. **Flow and navigation:** seasonal shows up where recipes are chosen and cooked: the row
   of the recipe list (meta line), the recipe page's ingredient lines, the filter sheet of
   the list and "Fill the week" on `/woche`. No new page, tab, header button or section.
   The only setting (region) comes later, with a second region, next to the language on
   `/profile/sprache`.
2. **Concepts:** no new list or store. The calendar is knowledge base data like
   `lactose.json`; the recipe's seasonal mask is stored at ingest like `MainIngredients`
   and the Nutri-Score; "in season" reuses the defining lines that already drive the
   varied week. The filter is one more toggle of the existing filter sheet
   (`RecipeListView`, next to "Favoriten" and "Schmeckt allen").
3. **Design system:** the list mark is a meta item like `row__time` (icon + short text,
   `--text-muted`); the ingredient mark is a small leaf icon after the line text with a
   visually hidden label. One new icon `leaf` in `Icon.razor`, added to the `/design`
   catalogue with the meta item, so pantry and meal prep can reuse it. No colour of its own:
   green stays reserved for the traffic light.
4. **Code architecture:** calendar in `DAOlicious.Knowledge`, the mask computation in the
   ingest scorer (`DAOlicious.Ingest.Cli`, same place as flags), a pure domain helper
   `SeasonMask` (bits and months, no data), reading in `DAOlicious.Data`, display in
   `DAOlicious.Web`. Fits ADR 0001 and the existing layers; recorded in ADR 0039.

## Design

### Data
- `src/DAOlicious.Knowledge/data/seasons.json`:
  ```json
  { "regions": { "CH": {
      "sources": [ { "title": "Saisonkalender", "publisher": "Ebenrain, Kanton Basel-Landschaft", "url": "…", "checked": "2026-12" } ],
      "items": { "spargel": { "fresh": [4, 5, 6] },
                 "karotte": { "fresh": [6, 7, 8, 9, 10], "stored": [1, 2, 3, 4, 11, 12] } } } } }
  ```
  Keys are canonical names. Only entries at least two Swiss calendars agree on; the
  narrower range wins. About 60 to 80 vegetables, fruits, salads, fresh herbs and
  mushrooms in 19b.
- `recipes.season_json` (new, nullable):
  `{ "CH": { "recipe": 1008, "lines": { "3": 56, "5": 4095 } } }` (masks, bit 0 = January;
  `lines` keyed by line index, only seasonal lines). `recipe` is 0 when the recipe has
  seasonal defining lines that are never all fresh in the same month, absent when it has
  none (neutral).
- `RecipeListItem.Season` (mask or null) and per line `RecipeIngredientDto.SeasonMask`.

### Rule (ingest, deterministic)
- Seasonal line: canonical name in the region's `items`; its mask is `fresh`.
- Recipe mask: AND of the masks of all seasonal lines with role `Defining`; none = neutral.
- A substitute line (yellow recipe, adapted version) does not change the mask in 19b; the
  original's defining line decides (keeps one mask per recipe; out of scope below).

### Runtime
- `SeasonMask.Has(mask, month)`; month from the household's today (week plan: the planned
  day). Region `CH` constant until a second region exists.
- List: mark on in-season rows; filter "In Saison" (query `saison=1`), counted in the
  active filters, kept by "Filter zurücksetzen" like the other toggles.
- Recipe page: leaf mark on in-season lines; one hint line under the ingredients only when
  the recipe is in season: "Gerade Saison in der Schweiz".
- `WeekFill`: within a category rank, in-season recipes before the weekly shuffle.
- Help (`HelpPage`): question "Was heisst „Saison“?" with the rule in plain words and the
  sources.

### UI (draft wording, German; keys in `Locales/*.json` for all five languages when built)
- List meta: leaf icon + "Saison".
- Filter sheet toggle: "In Saison" with hint "Hauptzutaten gerade frisch aus der Schweiz".
- Ingredient line: leaf icon after the text, label "Gerade Saison".
- Recipe hint: "Gerade Saison in der Schweiz".
- Empty filter result: the existing empty state of the filter ("Nichts gefunden" with
  "Filter zurücksetzen").

## Architecture
- `DAOlicious.Knowledge`: `seasons.json` (embedded), `SeasonCalendar` (load, look up, used
  only by the ingest CLI).
- `DAOlicious.Domain`: `SeasonMask` (pure bit helpers, recipe-mask rule over line roles).
- `DAOlicious.Ingest.Cli` / `ingest/`: write `season_json`; contract change
  (`data/recipes-db-contract.json`, `change-schema` skill); re-rating picks it up through
  the rules stamp.
- `DAOlicious.Data`: read `season_json` into the read models.
- `DAOlicious.Web`: `RecipeRow` meta item, `RecipeIngredients` mark, filter toggle in
  `RecipeListView`/`Home.razor`, `WeekFill` ordering, help text, icon, `/design` entry.
- No new project, no new dependency, no network at runtime.

## Stages
- **19b `seasonal-data`**: calendar with sources and tests, `season_json` (contract change),
  marks on list rows and ingredient lines, recipe hint, help text, `/design` entry. E2E
  (phone): an in-season demo recipe shows the mark.
- **19c `seasonal-planning`**: filter "In Saison", `WeekFill` preference, tour step on the
  filter. E2E (phone): toggle the filter, the list narrows, "Filter zurücksetzen" clears it.
- Later, with a second region: `de-DE` calendar and the region choice on `/profile/sprache`.

## Test strategy
- Knowledge: every key is a canonical name, months 1 to 12, `fresh` and `stored` disjoint,
  every region has sources.
- Domain: recipe mask (no defining seasonal line, one, two that overlap, two that never
  overlap, non-defining line ignored), `Has` for every month.
- Ingest: contract test, re-rating writes `season_json`, old rows read as neutral.
- Web: `WeekFill` puts the in-season recipe first within a rank and never above another
  rank or a green-only rule; list filter count and reset.

## Risks
- Calendars disagree at the edges (first and last month): the narrower range keeps marks
  conservative.
- Canonical names miss some produce: the mark is missing, never wrong; coverage grows
  with the knowledge base.
- Licence of the calendars: month ranges are facts; we cite the sources and copy no
  layout or text. A calendar whose terms forbid reuse is not used.

## Acceptance criteria
- ADR 0039 accepted, plan and mock-up in the repo, ideas rows 19b and 19c match the stages.
- Mock-up rendered at 390 px in light and dark.

## Out of scope
- Any product code (stages 19b, 19c).
- Fish, meat and dairy seasons; imported goods; prices by season (budget, wish 27).
- Histamine wording on the mark (knowledge articles, wish 23).
- Seasonal masks for substitute lines and adapted versions.
