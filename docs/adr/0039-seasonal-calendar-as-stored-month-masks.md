# 0039. Seasonal and regional: calendar in the knowledge base, month masks stored at ingest

- Status: accepted
- Date: 2026-12-08

## Context
Wish 19 ([big-directions.md](../plans/big-directions.md#19-seasonal-and-regional)): the app
should prefer what is in season where the household lives, quietly, and never above the
traffic light. Three things have to be settled before any code:

- **Where the knowledge lives.** "Is asparagus in season in May in Switzerland?" is
  knowledge about an ingredient, like its lactose load. ADR 0001 forbids knowledge base
  lookups at runtime, and the month changes while recipes stay the same.
- **What "in season" means for a recipe.** A recipe with pasta, cheese and one zucchini
  is not "seasonal" because of salt and pasta, and a soup whose defining ingredient is
  out of season is not seasonal because of its parsley.
- **Region.** The household lives in Switzerland. Public calendars differ by country
  (Switzerland, Germany, Austria), and the household has no "region" setting today.

## Decision
1. **Calendar as knowledge base data.** A new file `src/DAOlicious.Knowledge/data/seasons.json`
   lists, per region and canonical ingredient name (the keys `names.json` and the flags use),
   the months of **fresh harvest** (open field and protected cultivation of that country) as
   a list of month numbers. Months where the calendars only show **storage** goods (apples
   in March, carrots in February) are a second list `stored` and never count as "in
   season". Each region carries its `sources` (title, publisher, URL, date checked). The
   data is an own compilation of month ranges: an entry goes in only when at least two
   public calendars of that country agree (for Switzerland: the Ebenrain calendar of the
   canton of Basel-Landschaft, the WWF Switzerland fruit and vegetable guide, the Swiss
   Farmers' Union calendar); where they disagree, the narrower range wins. Produce only
   (vegetables, fruit, salad, fresh herbs, mushrooms); no fish, meat or dairy (their
   seasons are not a household-level choice and no calendar agrees).
2. **Stored at ingest as month masks.** The ingest writes per recipe a new column
   `season_json`: per region, a 12-bit month mask for each **seasonal line** (a line whose
   canonical name is in the calendar) and one **recipe mask**. Contract change with the
   `change-schema` skill. The file is an embedded resource of `DAOlicious.Knowledge` like
   the other knowledge base files, so it is part of the `rules_stamp` and a changed calendar
   re-rates recipes through the existing automatic re-rating (`rerate.py`). The runtime only tests a bit:
   `mask & (1 << (month - 1))`. No calendar lookup, no date logic beyond the month, same
   input same result (ADR 0001).
3. **A recipe is in season** in a month when it has at least one seasonal line among its
   **defining** lines (ingest role `Defining`, the same lines as `MainIngredients` for the
   varied week) and **all** seasonal defining lines are fresh in that month. Seasonal lines
   that are not defining (parsley, a lemon for the dressing) neither make nor break it.
   Recipes without seasonal defining lines are **neutral**: no mark, no penalty. Out of
   season is never shown as a warning; the app only marks what is in season.
4. **Region: Switzerland only, no setting yet.** Stage 19b ships the Swiss calendar and no
   region choice. A second region (Germany next) adds its block to `seasons.json` and a
   single household choice "Region" next to the language on `/profile/language`
   (default from the UI culture: `de-CH`, `gsw-*` and others Switzerland, `de-DE`
   Germany). No per-person region: the household shops in one place.
5. **The month is the household's today**, the same date the "Today for" cookie and the
   week plan use; in the week plan it is the month of the planned day.
6. **Seasonal never outranks the traffic light.** The mark is a quiet meta item; the list
   gets a filter "In Saison" in the existing filter sheet (no new sort, which would compete
   with "Passende"); "Fill the week" (`WeekFill`) prefers in-season recipes **within** a
   category rank, after the green-only and variety rules.
7. **No new health claim.** The mark says "in season in Switzerland", nothing more. Any
   histamine wording about fresh produce stays in the knowledge articles (wish 23), not on
   the mark.

## Consequences
- One new knowledge base file with sources and a test that every key is a canonical
  name and every month is 1 to 12.
- One new column `season_json` (nullable: older rows are neutral until re-rated), read into
  `RecipeListItem.Season` and `RecipeDetail` per line.
- The pantry (wish 20) and meal prep (wish 24) can later reuse `stored` for "keeps well".
- A wrong month in the calendar shows a wrong mark, not a wrong verdict: the risk stays
  outside the traffic light.
- Stage 19b (2026-12-08) ships the Swiss calendar as **provisional**: the calendars are
  colour grids that could not be read entry by entry from the build environment, so the
  months are conservative core months compiled by hand and the "two calendars agree" rule
  is not yet verified per entry. Sources carry no `checked` date until that spot check is
  done; the help text does not claim more. Lines measured in preserve or spice units or
  named as frozen, dried, ground or canned never count as fresh (the parser drops those
  words from the canonical name).

## Rejected alternatives
- **Calendar lookup at runtime** with the current month: simpler, but a knowledge base
  lookup in the runtime path (ADR 0001) and a second place that knows ingredient names.
- **Per-recipe "best months" only** (no per-line masks): enough for the list, but the
  recipe page could not say which line is in season.
- **Seasonal as a sort order:** competes with "Passende" and would put yellow recipes
  above green ones in summer.
- **Out-of-season warning:** nags without helping a person with an intolerance, and
  storage and imported goods are a fine choice for many of them.
- **Region per person** or from the market locations: the household shops in one country;
  coordinates would need a geo lookup for a one-time choice.
