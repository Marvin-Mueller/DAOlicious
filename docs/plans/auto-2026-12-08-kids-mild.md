# "Likes it mild": hot lines noted per person (wish 26b, stage 3)

- Status: built, automatic (developer agent)
- Date: 2026-12-08
- Origin: Marvin's wish 26b, row `kids-mild`; design in
  [ADR 0045](../adr/0045-kids-as-people-with-an-age-group.md) point 4 (amended in this PR)

## Problem and benefit

Families cook one pot for adults and small children. A chili or a spoon of harissa makes the
dish too hot for a three-year-old (and for some adults). The traffic light rightly ignores
this, but nothing told the cook to set a portion aside before seasoning.

## Alternatives considered

- **Tag per flag in `flags_json`** (ADR as written): hot lines often have no load and so no
  flag; rejected (see the ADR amendment).
- **Match hot words at runtime against canonical names**: a knowledge lookup on the runtime
  path, against the core principle; rejected.
- **A "hot" food trait people avoid**: would turn a taste into an intolerance and move the
  traffic light; ADR 0045 rejects that.

## Fit

1. **Flow and navigation:** the switch sits in the person's taste group right under "Mag
   nicht" (dislikes), the other taste setting; the note appears in the recipe page's existing
   "Geschmack" box. No new page, section or tab.
2. **Concepts:** reuses `TasteNote`/`TasteRule` (a `Hot` note next to the dislike notes) and
   the ingest's per-line stamps (`basic`, `department`). No new store: `Mild` is a field of
   the person in `profiles.json` like `AgeGroup`.
3. **Design system:** existing `toggle` (the page's own `Toggle` helper), `taste` box and
   `hint`. Nothing styled by hand.
4. **Code architecture:** ingest stamps (`tastes.py`, `tastes.json`), Data reads
   (`RecipeIngredientDto.Tastes`), Domain compares (`TasteRule.FindHot`, pure), Web shows.
   Runtime stays read-only.

## Design

- Ingest: `tastes.is_hot(name, raw)`, `annotate_line` sets `tastes: ["hot"]` or removes it;
  called from `departments.annotate`, so import, re-rating and the demo seed stamp it.
- Data: `RecipeIngredientDto.Tastes` (null on old rows), `Hot`.
- Domain: `PersonProfile.Mild` (`bool?`), `LikesMild()`, `PersonProfile.MildByDefault(AgeGroup)`,
  `TasteRule.FindHot(people, hotLines)`, `TasteNote.Hot`.
- Web: `ProfileStore.Save(mild:)` (preset when a band of 1 to 6 years is chosen),
  `mildShown`/`mild` form fields, switch under the dislikes, notes "Scharf für Mia" with
  "Im Rezept: 1 rote Chilischote" and the hint to set the mild portion aside.
- Texts in de, en, es, gsw-zh, gsw-be; help "Wie rechnet die App Kinderportionen?" names it.

## Existing data

No migration. The new `tastes.json` changes the rules stamp, so the first start after the
deploy re-rates the stored recipes and stamps the hot lines (ADR 0019). Until then no line
is hot and nothing changes. `profiles.json` gains `mild` (missing = the age band decides: on for 1 to 6 years, off
otherwise, so existing child profiles are covered).

## Test strategy

Python `test_tastes.py` (hot and not-hot lines in de/en/es, idempotent annotate). Data
`IngredientTastesTests` (read, old lines). Domain `TasteRuleTests.FindHot_*`,
`MildByDefault_*`. Web `KidsMildTests` (preset for a toddler then the switch decides, an
older form keeps the value, adult can switch it on, recipe page note only for mild people).
Phone E2E `kids-mild.fresh.spec.ts` (toddler starts mild, switch off, saved).

## Risks

False positives or misses in the word list (e.g. "Chilisauce süss" counts as hot, which is
intended; unknown hot pastes are missed). Only a quiet note, never the verdict.

## Out of scope

- Hot notes on the recipe list row and in the cooking mode (follow-up idea).
- "Kids can help" step tags (stage 4 of 26b).
