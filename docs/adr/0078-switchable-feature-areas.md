# 0078. Switchable feature areas, one household setting read by every page

- Status: accepted
- Date: 2026-12-10

## Context
The app grew from rating recipes into planning, shopping, costs, eating out, a diary and
nutrition. A household that only wants to know what it can cook still sees five tabs, cost
lines, nutrition rows and news about all of it. The maintainer asked (2026-12-10) whether people
should choose which features they use at all, and approved big areas that can be switched
off, asked once at the first start and changeable in the settings
([features/feature-areas.md](../features/feature-areas.md)).

## Decision
1. **Areas, not single features.** `FeatureArea` names the big parts a household can do
   without: week plan, shopping, costs (needs shopping), eating out, diary, nutrition.
   Rating, substitutes and the recipe collection are the core and never an area. A new
   feature joins an existing area or the core; a new area is a decision of its own.
2. **One household setting.** The choice lives in `feature-areas.json` in the household's
   folder (`FeatureAreaStore`, one record, in `DataFiles`), like the week plan's settings.
   Not per account or device: the week plan, the shopping list and the costs are shared by
   the household, a household works without accounts, and one choice means the first-setup
   question is asked once. A missing file means every area is on, so nothing changes for
   households from before this decision.
3. **Off hides, it never deletes or blocks.** Switched off, an area loses its tab, its parts
   on other pages, its news and its tours. Its data stays and its pages still open from a
   link (a shopping list shared by someone else, an old bookmark); switching it on brings
   everything back as it was.
4. **Where the check sits.** A component that is itself an area's part checks
   `FeatureAreaStore` (cost line, prices, nutrition, score badges); a page wraps a part
   that belongs to an area in `<AreaGate>`. News and tours find their area from where they
   point (`News/NewsAreas`: page prefix, and spot targets for costs and nutrition), so a
   changelog fragment needs no new field. The check reads configuration only and is cheap;
   rating and verdicts never look at it.

## Consequences
- Every new part of a page that belongs to an area is gated where it is added; the
  reviewer checks it like the changelog fragment.
- A spot target for costs or nutrition on another area's page is listed in `NewsAreas`.
- Per-person areas (e.g. only one person keeps a diary) would need a second layer on top;
  not built until someone asks.
