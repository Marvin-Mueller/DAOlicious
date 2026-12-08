# Kids profiles: design (wish 26a)

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 26a
(`kids-design`), direction 26 of [big-directions.md](big-directions.md#26-kids-profiles).
Decision: [ADR 0045](../adr/0045-kids-as-people-with-an-age-group.md).
Mock-up: [`docs/design/mockups/kids-profiles.js`](../design/mockups/kids-profiles.js).

## Problem and benefit
Families cook one dish for adults and children. Today the app counts a three-year-old as a
full portion, so the shopping list and the scaled amounts are too large, nothing warns that
the curry has chili in it before the kids are served, and the cooking mode has no idea which
steps a child could do. Kids with intolerances are already covered (same settings for every
person); this adds the everyday parts of cooking for them.

## Alternatives considered
- **Separate child profiles** or a "family mode": a second person model next to
  `PersonProfile`; rejected in the ADR.
- **Fixed "half a portion" for every child**: simple but not sourced and wrong for a
  twelve-year-old; the D-A-CH bands give a checkable number per band.
- **Hot as an intolerance trait**: would change the traffic light for a preference.
- **LLM for "kids can help"**: cost per recipe and reads like a safety promise.

## Fit (developer.md 4b)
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
   (ADR 0001), the runtime only multiplies and compares. Recorded in ADR 0045.

## Design

### Data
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

### Runtime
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

### UI (draft wording, German; keys in `Locales/*.json` for all five languages when built)
- Person page, group "Kind oder erwachsen": hint "Für Kinderportionen. Die Mengen folgen
  den D-A-CH-Richtwerten, Unverträglichkeiten gelten wie bei Erwachsenen.", select "Alter"
  with "Erwachsen (ab 13 Jahren)", "Kind, 10 bis 12 Jahre", "Kind, 7 bis 9 Jahre",
  "Kind, 4 bis 6 Jahre", "Kind, 1 bis 3 Jahre"; under it "Mia isst etwa die Hälfte
  einer Erwachsenenportion." (the fraction in the mock-up is illustrative until 26b copies the
  table); switch "Mag es mild" with "Rezepte mit Chili und anderem Scharfem bekommen einen
  Hinweis. Die Ampel bleibt gleich." Choosing 1 to 3 or 4 to 6 switches "Mag es mild" on in
  the form (visible, can be switched off before saving).
- Help (`HelpPage`): one question "Wie rechnet die App Kinderportionen?" naming the source.

## Architecture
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

## Stages
- **26b `kids-profiles`**: age group, portion factors, head count as portions, "Mag es
  mild" with hot notes (contract change), step tags and the cooking-mode hint, help text.
  May be split by the builder into portions first, then mild and step tags (both contract
  changes) if the PR grows past one review.

## Test strategy
- Unit: factor table recomputed from its kcal numbers; portions sum with guests; amounts for
  2 adults + 1 toddler; old `profiles.json` without the fields.
- Ingest: hot tagging on curated lines (chili yes, Paprika edelsüss no, Pfeffer no); step
  tags on a fixed set of German, English and Spanish steps, including "when unsure, no tag"
  cases (heat, knife, raw meat).
- `TasteRule`: hot note only for mild people, never changes the verdict.
- E2E (phone): choose an age group on the person page, see "Für … und 1 Kind" and the
  scaled amount on the recipe page.

## Risks
- Energy guide values are averages; the text says "etwa" and the portion sheet stays
  editable. No health claim.
- Keyword step tagging misses steps (by design, conservative) and could tag a step whose
  danger is not named in the text; the first-step hint keeps the adult in charge.
- Re-rating for the `tastes` contract change runs once over all recipes (ADR 0019 job).

## Acceptance criteria
- ADR 0045 accepted, plan and mock-up in the repo, mock-up rendered at 390 px light and dark.

## Out of scope
- Any product code (stage 26b).
- Babies under one year, baby food, school lunch boxes.
- Nutrition targets for children, growth or weight.
- Per-child portion overrides beyond the band (the portion sheet covers one-offs).
