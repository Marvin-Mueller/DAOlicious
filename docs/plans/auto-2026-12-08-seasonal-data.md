# Seasonal calendar and marks (wish 19b)

Status: done · 2026-12-08 · origin: automatic (developer agent), wish 19b
(`seasonal-data`), stage 1 of the design in
[auto-2026-12-08-seasonal-design.md](auto-2026-12-08-seasonal-design.md) and
[ADR 0039](../adr/0039-seasonal-calendar-as-stored-month-masks.md).

## Problem and benefit
Nothing in the app knows the season. Households with an intolerance already choose from
fewer recipes; a quiet "in season" mark helps pick the fresher, local one in the shop
and when planning, without ever competing with the traffic light.

## Alternatives considered
- Everything in the design stage's ADR 0039 (runtime lookup, sort order, warning when out
  of season) stays rejected there.
- **Items keyed by one name** (`"items": { "spargel": {…} }`, as the design sketched):
  replaced by a list with `keys` per entry, like `trait-doses.json`, because canonical names
  come straight from the parser (`tomate`, `tomaten`, `cherrytomaten`, `rüebli`, `möhren`)
  and one entry needs several of them. Keys are folded (`TraitMatcher.Fold`) and matched
  against the whole canonical name, so `tomatenmark` or `dosentomaten` never count.

## Fit
1. **Flow:** the mark sits where recipes are chosen and cooked: the meta line of a list row
   (after the time), after an ingredient line and as one hint under the ingredients. No new
   page, tab, button or setting (the region choice waits for a second region).
2. **Concepts:** no new store; the calendar is knowledge base data like `lactose.json`,
   the masks are stored at import like the nutrition values. "In season" reuses the defining
   lines that drive the varied week.
3. **Design system:** one new icon `leaf` and the meta item `row__season`, both in the
   `/design` catalogue (list and ingredient list); muted like the time, no colour of its own.
4. **Architecture:** calendar and loader in `DAOlicious.Knowledge`, the pure mask rule in
   `DAOlicious.Domain` (`SeasonMask`), computed by `DAOlicious.Ingest.Cli`, stored by the
   Python writer (`season_json`, schema 5), read by `DAOlicious.Data` (`RecipeSeason`),
   shown by `DAOlicious.Web`. The runtime only tests one bit of the month (ADR 0001).

## Design
- `src/DAOlicious.Knowledge/data/seasons.json`: region `CH`, three sources, 58 entries
  (vegetables, salads, fruit, a few herbs). Conservative core months only; produce sold
  fresh all year (cultivated mushrooms) is left out so it neither makes nor breaks a recipe.
- `SeasonCalendar` (Knowledge): fail-fast loading (months 1 to 12, fresh and stored
  disjoint, no duplicate key, sources per region).
- `SeasonMask` (Domain): `Of`, `Has`, `Months`, `ForRecipe` (AND over seasonal defining lines,
  null when there is none).
- `IngestProcessor` writes `season`: `{ "CH": { "recipe": 992, "lines": { "0": 992 } } }`;
  `recipe` left out when no defining line is seasonal.
- `recipes.season_json` (schema version 5, nullable; older rows neutral until the automatic
  re-rating, which the changed knowledge base triggers through the rules stamp).
- `RecipeSeason` (Data) on `RecipeListItem.Season` and `RecipeDetail.Season`.
- `SeasonMonth` (Web): the household's today (`AudienceResolver.Today()`);
  `Daolicious:SeasonMonth` fixes it for demos and E2E.
- `SeasonMark` component (row and line), hint under the ingredients, help question
  "Was heisst „Saison“?", texts in all five languages.

## Test strategy
- Domain: masks, months, recipe rule (none, one, two overlapping, never together,
  non-defining ignored).
- Knowledge: embedded calendar (region, sources, size, folded keys, sample months, stored
  never fresh, whole-name matching), fail-fast cases.
- Ingest CLI: `season` output with and without defining lines, without calendar.
- Python: column stored, NULL, migration of an old table; contract fingerprint for version 5.
- Data: list and detail read the masks; a file without the column stays neutral; broken JSON.
- E2E (phone and desktop): month fixed to July, the potato gratin row, its potato line and
  the hint show the leaf, chicken and rice stays neutral; help lists the question.

## Review round 1
- Canned, frozen, dried, ground and spooned lines never count (`SeasonCalendar.CanBeFresh`:
  unit and processing words in the raw line), tests for each case.
- Calendar marked provisional (header, ADR 0039 consequence, no `checked` date, softer help text).
- Python test that every key is a name the parser writes and common spellings find a key;
  dead plural keys pruned, common forms added.
- `SeasonMonth` takes the time provider and the zone instead of a household service.
- The hint hides when the adapted view replaces a seasonal line; stored variants carry no season.
- The hidden line label starts with a space for screen readers.

## Risks
- Months at the edges differ between calendars: the narrow core keeps marks conservative.
- The calendars are colour grids; the month ranges were compiled by hand from them and the
  WWF guide's text ranges. A wrong month shows a wrong leaf, never a wrong verdict.
- Schema version: #260 took version 4 while this was built, so `season_json` is version 5.

## Acceptance criteria
- Recipes with seasonal defining lines show the leaf in the months all are fresh, nowhere else.
- Older DBs and recipes without seasonal lines show nothing and nothing breaks.
- No calendar lookup at runtime.

## Out of scope
- Filter "In Saison" and "Fill the week" preference (19c).
- Regions other than Switzerland, a region setting.
- Seasonal masks for substitutes and adapted versions.
