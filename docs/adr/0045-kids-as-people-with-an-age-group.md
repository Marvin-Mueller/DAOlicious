# 0045. Kids: an age group on a person, a "mild" taste and a step tag from ingest

- Status: accepted
- Date: 2026-12-08

## Context
Wish 26 ([big-directions.md](../plans/big-directions.md#26-kids-profiles)): households with
children want child-sized portions, a warning before a dish turns out too hot for the kids,
and steps the kids can do. Several pieces exist:

- People (`PersonProfile`, `profiles.json`) carry intolerance settings, dislikes (tastes,
  ADR 0006, `TasteRule`) and the list score (ADR 0031). Intolerances work the same for every
  age.
- Portions (PR 33, `Portions`, `AudienceResolver.Headcount`): amounts scale by
  head count = chosen people + guests, on the recipe page, the shopping list and the week plan
  (`MealPlan.Headcount`, which an explicit portion count overrides).
- Taste notes ("Mia mag Koriander nicht") show on the recipe page and in the list and never
  change the traffic light.
- The cooking mode (ADR 0021) shows stored steps with timers matched at runtime from the text.

What is missing: a person cannot say "this is a child", the head count treats a toddler like
an adult, nothing knows which ingredients make a dish hot, and steps carry no tags.

## Decision
1. **A kid is a person with an age group, not a new kind of profile.** `PersonProfile` gets
   `AgeGroup` (enum, default `Adult`): `Toddler` (1 to 3 years), `Small` (4 to 6), `School`
   (7 to 9), `Older` (10 to 12), `Adult` (13 and up). The bands are the D-A-CH reference value
   age bands (DGE, ÖGE, SGE: "Referenzwerte für die Nährstoffzufuhr", energy guide values at
   PAL 1.4), so each band has one published number. No birthday is stored (privacy, and no
   yearly re-sorting): the person picks the band and changes it when the child grows. Under
   1 year is not offered (baby food is out of scope). `Adult` deliberately folds the two
   teen bands (13 to under 15, 15 to under 19) into factor 1: a conservative simplification
   (teenagers eat about as much as adults, boys 15 to 19 more), so later stages do not add
   teen bands without a new decision. Intolerance settings, groups,
   "Today for", diary and kitchen card stay exactly as for adults.
2. **Portion factor from the published reference, as knowledge base data.**
   `src/DAOlicious.Data/data/portion-factors.json` holds per band the factor
   = band energy guide value / adult guide value (mean of women and men, 25 to 51 years,
   PAL 1.4), rounded to quarters, with source, edition and the raw numbers next to it, so the
   reviewer can recompute it. It is a lookup the profile page and the head count read at
   startup, like the other knowledge files, never a guessed constant in code. `Adult` is 1.
   *Amended 2026-12-08 (stage 26b):* the file lives in `DAOlicious.Data`, not
   `DAOlicious.Knowledge`, because the web runtime does not reference the knowledge project
   (architecture rules); it stays data with its source and raw numbers, recomputed by a test.
3. **Head count becomes portions.** `AudienceResolver.Headcount` (int) is replaced by
   `Portions` (double): the sum of the chosen people's factors plus one per guest (guests have
   no age group). `Portions.Factor(servings, portions)` takes the double; the rounding of
   amounts stays as it is (`Portions.Round`). Week plan entries keep their people and compute
   portions the same way; an explicit portion count on an entry still overrides. Shopping
   lines follow, as today, from the plan's portions. Where the app says how many it cooks for,
   it names people, not fractions: "Für 2 Erwachsene und 1 Kind" (the portion number only in
   the recipe's portion sheet, "ihr braucht 2½ Portionen"). A party of adults only reads as today.
4. **"Mild" is a taste, not an intolerance.** A person switch "Mag es mild" (default off,
   offered for every age, pre-set on for `Toddler` and `Small` when the band is chosen, which
   the person can switch off). It never touches the `Verdict`. The ingest marks lines that
   make a dish hot with a taste tag `hot` (chili, cayenne, chili flakes, sambal, harissa,
   sriracha and other hot sauces, wasabi, horseradish, hot curry paste, jalapeño), from a
   curated list in the knowledge base (`traits.json`, a `"taste": ["hot"]` entry per key, the
   same matching as traits). Black pepper, paprika (sweet), ginger and mustard are **not** hot
   for this purpose. Stored as `tastes` per flag in `flags_json` (contract change,
   `flags_version` + 1, automatic re-rating, ADR 0019). At runtime `TasteRule` adds a
   `TasteNote` for each mild person in the party and each `hot` line, shown where taste notes
   show today: "Scharf für Mia: Chili" with the hint "Kinderportion vor dem Würzen abnehmen
   oder am Tisch nachwürzen". No substitute is offered (leaving chili out is the obvious
   one, and the traffic light stays the same).
5. **"Kids can help" is a step tag set at ingest.** The ingest tags each stored step with
   `kids` when it is only washing, rinsing, stirring cold ingredients, mixing, kneading,
   weighing, measuring, spreading, topping, tearing herbs or salad, cracking eggs or setting
   out, **and** it names no knife, grater, peeler, blender, heat, pan, pot, oven, boiling,
   frying, hot liquid or a raw meat or fish step. Keyword rules per language (de, en, es),
   deterministic, no LLM: when unsure, no tag. Stored next to the steps as
   `step_tags_json` (one list per step, parallel to `instructions_json`; old rows: no tags).
   The cooking mode shows a small `chip` "Kinder können mithelfen" on tagged steps, only when
   the party of "Today for" includes a person below `Adult`. A one-line hint on the first step
   says that an adult decides what their child can do.
   *Amended 2026-12-08 (stage 4 of 26b, `kids-help-steps`):* the word lists live in
   `ingest/daolicious_ingest/kids_steps.json` (`safe` and `never`, German words matched inside
   compounds so "Backofen" or "Gemüsemesser" rule a step out); the hint sits on the first
   *tagged* step, where it is read; only `recipes` carries the column: a written variant (15c)
   shows no tags, because its steps are its own (schema version 10).
   *Amended 2026-12-08 (review round 4 of `kids-help-steps`):* the rule decides **per recipe**:
   if any step names a knife, grater, blender, heat word (including preheating and putting
   water on), hot appliance, raw meat or fish, or a duration, no step of that recipe is
   tagged. A word list cannot tell that "stir the soup" is hot when the pot went on two
   steps earlier, so only recipes that need none of it at all (salads, dressings, muesli,
   cold desserts) carry the tag. Rather too few tags than one wrong one.
   *Amended 2026-12-08 (round 5, coordinator decision):* an **allow list**, not a block
   list: a step is tagged only when every sentence of it names a safe action, and never in a
   recipe whose steps or ingredient lines name raw meat or fish (including dishes such as
   Mett, Tatar, Carpaccio), eggs (raw in a cold recipe), knife work ("gehackt", "gewürfelt")
   or heat. Cracking eggs is no longer a safe action. Anything not clearly safe stays
   untagged.
6. **No health claims about children.** The age group only scales amounts. The nutrition
   reference intake (ADR 0031) stays an adult reference: for a person below `Adult` the
   "share of reference intake" is not shown (only absolute values), with the line "Richtwerte
   gelten für Erwachsene". No calorie targets for kids, no "healthy for kids" score.

## Consequences
- The head count is the one place where amounts come from, so recipe page, shopping list,
  week plan, adapted recipes and print follow without changes of their own.
- `profiles.json` gains `ageGroup` and `mild`; missing fields read as `Adult` and off, so old
  files keep working.
- Two contract additions on the recipe side (`tastes` per flag, `step_tags_json`), done with
  the `change-schema` skill in stage 26b; rows from before carry no tags until re-rated.
- Portion numbers can be fractional (2¼); the recipe line rounding already handles that.
- Kitchen card, eating out and the scanner ignore the age group.

## Rejected alternatives
- **A separate "child profile" type**: a second kind of person next to `PersonProfile` would
  duplicate every setting, group and "Today for" rule; an age group on the person keeps one
  model.
- **Birth date with automatic band**: one more personal detail stored per child, and amounts
  would change silently on a birthday.
- **Own factors ("half a portion")**: easy, but not sourced; the published energy guide
  values give each band a number someone can check.
- **Hot spices as an intolerance trait**: would put a taste into the traffic light; "too
  hot" is a preference, like dislikes (ADR 0006).
- **Matching "hot" at runtime from ingredient names**: a knowledge base lookup on the runtime
  path (ADR 0001); the ingest already matches every line against `traits.json`.
- **LLM to judge which steps are safe for kids**: a cost per recipe for a hint, and an LLM
  "safe for kids" would read like a promise; strict keyword rules with "when unsure, no tag"
  stay deterministic and conservative.

## Amendment 2026-12-08 (wish 26b, stage 3 "Mag es mild")
- **Where the hot tag lives:** per ingredient line in `ingredients_json` (`"tastes": ["hot"]`),
  not per flag in `flags_json`. Flags only exist for lines with a load; chili, wasabi or
  horseradish often carry none, so a flag-only tag would miss them or need flags without a
  load, which every verdict path would have to skip. A line field is the same pattern as
  `basic` (ADR 0044) and `department` (ADR 0024): stamped in `departments.annotate` on every
  write (import, re-rating, demo seed), read as `RecipeIngredientDto.Tastes`; older rows read
  as untagged. No schema or `flags_version` change: the line JSON is open for additive fields.
- **Where the hot list lives:** `ingest/daolicious_ingest/tastes.json` next to `basics.json`,
  not in `traits.json`: it is not a food trait, never reaches `VerdictRule` and is matched by
  the same Python helpers as the basics. A new or changed list changes the rules stamp, so old
  rows are re-stamped automatically (ADR 0019). The canonical name and the raw text both count,
  because the parser can drop "scharf" from "Paprikapulver, scharf".
- **Preset:** `mild` is stored only once the switch was saved; while it is missing the band
  decides (`PersonProfile.LikesMild()`: on for "1 bis 3 Jahre" and "4 bis 6 Jahre"), so
  children saved before the switch existed are covered too. Choosing a band of 1 to 6 years
  when the person was in another band clears the stored switch (the band's default applies);
  afterwards the switch alone decides. This replaces "default off" in point 4 for children.
