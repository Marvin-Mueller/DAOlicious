# Kids: an age group on a person, a "mild" taste and a step tag from ingest

> Feature design, formerly ADR 0045 (2026-12-08). Open stages are in [`ideas.md`](../automation/ideas.md); once the feature is live, this plan is deleted and what lasts moves to `docs/features/`.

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
- The cooking mode ([features/cooking-mode.md](../features/cooking-mode.md)) shows stored steps with timers matched at runtime from the text.

What is missing: a person cannot say "this is a child", the head count treats a toddler like
an adult, nothing knows which ingredients make a dish hot, and steps carry no tags.

## Design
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
   `src/DAOlicious.Runtime/data/portion-factors.json` holds per band the factor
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
  `basic` ([features/budget.md](../features/budget.md)) and `department` (ADR 0024): stamped in `departments.annotate` on every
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
- **In the recipe list too** (`mild-list-marker`): a list row carries the same quiet taste
  line as for dislikes, "Scharf für Mia" (all mild people of the party in one note, no line
  names), read from `RecipeListItem.Hot` (any line stamped `hot`). It never hides a recipe:
  "Schmeckt allen" filters dislikes only, since a mild portion can be set aside.

## Amendment 2026-12-10 (appetite for every person)
The maintainer asked to set per person whether they eat rather less or more. This extends the
portion factor instead of adding a second mechanism:
- **`Appetite` on `PersonProfile`** (`Normal` default, `Small`, `Big`; JSON `appetite`, missing =
  `Normal`), for adults and children alike. A person's portion = age band factor × appetite factor
  (`PortionFactors.For(PersonProfile)`), so `AudienceResolver.Portions` and everything that reads it
  (recipe page, cooking mode, week plan, shopping list, budget) follow without changes of their own.
- **Factors as data, not a reference value:** `portion-factors.json` carries `"appetite":
  { "Small": 0.75, "Big": 1.25 }` with a note that this is a household setting, one quarter of a
  portion either way (quarters, like the age bands). No calorie or health claim.
- **Where:** the same group on the person page, renamed from "Kind oder erwachsen" to "Portion":
  the age select plus a segmented control "Eher wenig · Normal · Eher viel". The share line
  ("Robin isst etwa …") shows whenever the combined factor is not 1. The portion sheet on the
  recipe page names the portions ("Ihr esst zusammen etwa 2¼ Portionen") also when only an
  appetite differs; the "Für 2 Personen" line still counts people.
- Guests without a profile count 1 as before; the verdict never changes.
- Rejected: free percentage per person (fiddly, false precision); a household-wide
  "we eat a lot" switch (the recipe's own portion count already covers that).

## Design stage plan

From the design stage (Kids profiles: design (wish 26a)).

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 26a
(`kids-design`), direction 26 of [big-directions.md](big-directions.md#26-kids-profiles).
Decision: [plans/kids.md](#design).
Mock-up: [`docs/design/mockups/kids-profiles.js`](../design/mockups/kids-profiles.js).

### Problem and benefit
Families cook one dish for adults and children. Today the app counts a three-year-old as a
full portion, so the shopping list and the scaled amounts are too large, nothing warns that
the curry has chili in it before the kids are served, and the cooking mode has no idea which
steps a child could do. Kids with intolerances are already covered (same settings for every
person); this adds the everyday parts of cooking for them.

### Alternatives considered
- **Separate child profiles** or a "family mode": a second person model next to
  `PersonProfile`; rejected in the ADR.
- **Fixed "half a portion" for every child**: simple but not sourced and wrong for a
  twelve-year-old; the D-A-CH bands give a checkable number per band.
- **Hot as an intolerance trait**: would change the traffic light for a preference.
- **LLM for "kids can help"**: cost per recipe and reads like a safety promise.

### Fit (developer.md 4b)
1. **Flow and navigation:** everything lives where it already happens. The age group and
   "Mag es mild" sit on the person page directly under the name and the household switch,
   as one small group "Kind oder erwachsen" (a person is described there first, before
   intolerances). Portions show in the existing "Für … Personen" line of the recipe page and
   the portion sheet; the hot note is a line in the existing "Geschmack" section; the step tag
   is one hint line in the existing cooking-mode step. No new page, tab, sheet, header button
   or setting section.
2. **Concepts:** no new list or store. The age group and `mild` are two fields on
   `PersonProfile` in `profiles.json`. "Mild" is a taste and goes through `TasteRule` and
   `TasteNote`, like dislikes. Head count stays the one source of amounts; it just becomes
   portions. Step tags are stored next to the steps, like the steps themselves.
3. **Design system:** existing pieces only: `group__set` with `group__legend`, a native
   `select.input` in a `field` (five bands do not fit a segmented control at 390 px; checked
   in the mock-up), `toggle--master` for "Mag es mild", `taste` section, and `hint` for the
   step line. Nothing styled by hand.
4. **Code architecture:** the portion factor is knowledge base data
   (`portion-factors.json`, read at startup), hot lines and step tags are computed at ingest
   (ADR 0001), the runtime only multiplies and compares. Recorded in [plans/kids.md](#design).

### Design

#### Data
- `PersonProfile`: `AgeGroup AgeGroup` (default `Adult`), `bool Mild` (default false).
  JSON `ageGroup`, `mild`; missing = defaults.
- Knowledge: `portion-factors.json`:
  `{ "source": "D-A-CH Referenzwerte …, energy guide values PAL 1.4", "edition": "…",
  "adult": { "kcal": … }, "bands": { "Toddler": { "years": "1-<4", "kcal": …, "factor": … }, … } }`.
  The numbers are copied from the table in 26b and recomputed by a unit test
  (factor = kcal / adult kcal, rounded to 0.25).
- `traits.json`: `"taste": ["hot"]` on the hot keys (chili, cayenne, chiliflocken, sambal,
  harissa, sriracha, tabasco, wasabi, meerrettich, jalapeño, scharfe currypaste …).
- `flags_json`: `tastes` per flag (`["hot"]`), `flags_version` + 1, re-rating (ADR 0019).
- Recipes table: `step_tags_json` (list of lists parallel to `instructions_json`), migration
  adds the column, NULL = no tags.

#### Runtime
- `AudienceResolver.Portions` = Σ factor(person) + guests; replaces `Headcount`.
  `Portions.Factor(int? servings, double portions)`. `MealPlan.Headcount` becomes
  `Portions` with the same rule; an explicit entry count still wins.
- Text "Für 2 Erwachsene und 1 Kind" (plural rules per locale); adults only keep
  "Für 2 Personen". Portion sheet: "Rezept: 4 Portionen · ihr braucht 2½" (fraction formatting
  per culture; factors are rounded to quarters, so sums are always quarters).
- `TasteRule.Notes(...)` adds `TasteNote(person, "hot", line)` for each person with `Mild`
  and each flagged line with `tastes` containing `hot`; rendered "Scharf für Mia" in the
  "Geschmack" section and in the list row's taste line; hint
  "Kinderportion vor dem Würzen abnehmen oder am Tisch nachwürzen."
- Cooking mode: tagged step shows the hint "Kinder können mithelfen" when the party includes
  someone below `Adult`; the first step adds "Schritte zum Mithelfen sind markiert. Was dein
  Kind schon kann, entscheidest du."
- Nutrition (ADR 0031): for a person below `Adult` no "share of reference intake"; the line
  "Richtwerte gelten für Erwachsene".

#### UI (draft wording, German; keys in `Locales/*.json` for all five languages when built)
- Person page, group "Kind oder erwachsen": hint "Für Kinderportionen. Die Mengen folgen
  den D-A-CH-Richtwerten, Unverträglichkeiten gelten wie bei Erwachsenen.", select "Alter"
  with "Erwachsen (ab 13 Jahren)", "Kind, 10 bis 12 Jahre", "Kind, 7 bis 9 Jahre",
  "Kind, 4 bis 6 Jahre", "Kind, 1 bis 3 Jahre"; under it "Mia isst etwa die Hälfte
  einer Erwachsenenportion." (the fraction in the mock-up is illustrative until 26b copies the
  table); switch "Mag es mild" with "Rezepte mit Chili und anderem Scharfem bekommen einen
  Hinweis. Die Ampel bleibt gleich." Choosing 1 to 3 or 4 to 6 switches "Mag es mild" on in
  the form (visible, can be switched off before saving).
- Help (`HelpPage`): one question "Wie rechnet die App Kinderportionen?" naming the source.

### Architecture
- `DAOlicious.Domain`: `AgeGroup` enum, `PersonProfile` fields, `TasteRule` hot notes,
  `PortionFactors` (pure, gets the table).
- `DAOlicious.Knowledge`: `portion-factors.json` and its loader; `traits.json` taste entries.
- `DAOlicious.Data`: `Portions` with double, `MealPlan`, flag reading of `tastes`,
  `step_tags_json` reading.
- Ingest (Python and the C# scorer): `tastes` per flag, step tagging (`ingest/step_tags.py`,
  keyword lists per language).
- `DAOlicious.Web`: person page group (own component `PersonAgeGroup.razor`, like
  `PersonListScore`), `AudienceResolver`, recipe page texts, cooking mode hint, help.
- No new project, no new dependency, no new store file.

### Stages
- **26b `kids-profiles`**: age group, portion factors, head count as portions, "Mag es
  mild" with hot notes (contract change), step tags and the cooking-mode hint, help text.
  May be split by the builder into portions first, then mild and step tags (both contract
  changes) if the PR grows past one review.

### Test strategy
- Unit: factor table recomputed from its kcal numbers; portions sum with guests; amounts for
  2 adults + 1 toddler; old `profiles.json` without the fields.
- Ingest: hot tagging on curated lines (chili yes, Paprika edelsüss no, Pfeffer no); step
  tags on a fixed set of German, English and Spanish steps, including "when unsure, no tag"
  cases (heat, knife, raw meat).
- `TasteRule`: hot note only for mild people, never changes the verdict.
- E2E (phone): choose an age group on the person page, see "Für … und 1 Kind" and the
  scaled amount on the recipe page.

### Risks
- Energy guide values are averages; the text says "etwa" and the portion sheet stays
  editable. No health claim.
- Keyword step tagging misses steps (by design, conservative) and could tag a step whose
  danger is not named in the text; the first-step hint keeps the adult in charge.
- Re-rating for the `tastes` contract change runs once over all recipes (ADR 0019 job).

### Acceptance criteria
- [plans/kids.md](#design) accepted, plan and mock-up in the repo, mock-up rendered at 390 px light and dark.

### Out of scope
- Any product code (stage 26b).
- Babies under one year, baby food, school lunch boxes.
- Nutrition targets for children, growth or weight.
- Per-child portion overrides beyond the band (the portion sheet covers one-offs).
