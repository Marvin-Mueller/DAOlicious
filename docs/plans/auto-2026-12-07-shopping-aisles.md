# Shopping list by department (`shopping-aisles`)

Status: done · Date: 2026-12-07 · Origin: automatic (Marvin's wish 6, stage 4 in
`docs/plans/markets-in-store.md`)

## Problem and benefit

The shopping list was sorted alphabetically. In the store that means walking back and forth:
"Butter", then "Kartoffeln", then "Milch". Grouped by department in a usual walking order
(fruit and vegetables first, drinks last) the list can be worked off top to bottom. A
substitute belongs where it is bought: oat cream is in the chilled shelf, not with the cream.

## Alternatives considered

- **Match names at runtime**: knowledge lookup on the runtime path, against ADR 0001.
- **New DB column**: the department belongs to a line; the line JSON already carries
  everything per line and lines up with translations by index.
- **Own walking order per market now**: needs the market choice of stage 3 (#74, still
  open). Built later as its own step on top of the stored departments.
- **LLM classification**: cost and non-determinism; a small vocabulary is enough, unknown
  items go to "Other".

## Design

- **Ingest**: `departments.json` (stems per department, default order) and `departments.py`
  (`department_of`, `annotate`). `write_db.upsert_recipe` annotates every line
  (`ingredients[].department`) and every substitute (`suggested_substitution.department`,
  `alternatives[].department`). Canonical name first, raw text as fallback.
- **Backfill**: none needed. The rules stamp (ADR 0019) hashes the ingest files, so the
  first start after the deploy re-rates every recipe from its stored lines and writes the
  field.
- **Data (C#)**: `RecipeIngredientDto.Department`, `SubstitutionDto.Department`,
  `ShoppingEntry.Department` (stored in `shopping-list.json`, optional),
  `ShoppingLine.Department`. `ShoppingDepartments` holds the order and `Normalize`/`Rank`.
  `ShoppingList.FromRecipe` copies the line's department or the chosen substitute's;
  `Merge` sorts open lines by walking order, then name; `ByDepartment` groups.
- **UI**: `/einkauf` shows the open lines in sections with a small heading per department,
  only when there is more than one department. Done lines stay one list. The share text
  and Bring! follow the same order without headings.
- **Texts**: `Shopping.Dept.*` in de, en, es, gsw-zh, gsw-be.

## Architecture

Ingest computes, runtime reads (ADR 0001, ADR 0024). `DAOlicious.Data` stays pure; the Web
project only renders. No new dependency, no new data file, no network.

## Test strategy

- Python: `tests/test_departments.py` (stems, compounds, plural, frozen markers, unknown,
  idempotent annotate, stored by `upsert_recipe`).
- C#: `ShoppingDepartmentTests` (read with and without the field, substitute department,
  merge order, grouping, order), store round trip and page grouping in `ShoppingTests`.

## Risks

- Wrong department for unusual names: harmless (item still on the list), fixed by a stem.
- The re-rating after deploy takes as long as any rules change (batched scorer).

## Acceptance criteria

- A list with items from several departments shows them grouped in walking order.
- A swapped item sits in the substitute's department.
- Own entries and old entries show under "Other"; a list with one department shows no
  headings.

## Out of scope

- Walking order per market (needs #74), choosing a department for own entries.
