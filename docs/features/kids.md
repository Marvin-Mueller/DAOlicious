# Kids: children's portions, "Mag es mild", steps to help with

Live since 2026-12-08 (wish 26), appetite since 2026-12-10. Formerly ADR 0045; code comments name
the points below. Nothing here ever changes the traffic light.

1. **A child is a person with an age group**, not another kind of profile. `PersonProfile.AgeGroup`:
   `Toddler` (1 to 3 years), `Small` (4 to 6), `School` (7 to 9), `Older` (10 to 12), `Adult` (13 and
   up, default). The bands are those of the D-A-CH reference values. Teenagers count as adults on
   purpose. No birthday is stored (privacy, and amounts would change silently on a birthday). Under
   1 year is not offered. Intolerances, groups, diary and allergy card work as for adults.
2. **The portion factor is data with a source**: `src/DAOlicious.Runtime/data/portion-factors.json`
   holds per band the energy guide value divided by the adults' (PAL 1.4), rounded to quarters, with
   the raw numbers beside it; `PortionFactorsTests` recomputes it. It sits in the runtime project
   because the web app does not reference the knowledge project.
3. **People become portions**: `AudienceResolver.Portions` is the sum of the chosen people's factors
   plus one per guest. Recipe page, cooking mode, week plan, shopping list and budget all read it; an
   explicit number on a planned meal wins. Texts name people, not fractions ("Für 2 Erwachsene und
   1 Kind"); the fraction shows only in the portion sheet.
4. **"Mag es mild" is a taste, not an intolerance.** The ingest stamps `tastes: ["hot"]` on
   ingredient lines that make a dish hot (`ingest/daolicious_ingest/tastes.json`, `tastes.py`: chili,
   hot sauces, wasabi, horseradish …; not pepper, sweet paprika, ginger or mustard). The stamp is on
   the line in `ingredients_json`, not on a flag, because these lines often carry no flag. At runtime
   `TasteRule` notes "Scharf für Mia" on the recipe page and in the list, and hides nothing.
   `PersonProfile.Mild` is null until the switch was saved; until then the band decides (on for 1 to
   6 years). Choosing such a band anew clears the stored switch.
5. **"Kinder können mithelfen" is a step tag from the ingest** (`kids_steps.py`, `kids_steps.json`,
   stored as `step_tags_json`, one list per step). It is an allow list and decides per recipe: a step
   is tagged only when every sentence names a safe action, and only in a recipe without knife, heat,
   duration, raw meat, fish or eggs anywhere. Only a whole recipe says whether "stir the soup" is hot.
   A missed tag costs nothing, a wrong one could hurt a child. The cooking mode shows it only when a
   child is in "Heute für". Written variants carry no tags, their steps are their own.
6. **No health claims about children**: the age group only scales amounts. No calorie targets, no
   "healthy for kids".

## Appetite

`PersonProfile.Appetite` (`Small`, `Normal`, `Big`), for adults and children: a quarter of a portion
less or more, multiplied with the band's factor (`PortionFactors.For`). It is a household setting, not
a reference value, and `portion-factors.json` says so.

## Rejected

- A separate child profile: a second kind of person would repeat every setting and group.
- Own factors ("half a portion") or a free percentage: no source, false precision.
- Hot spices as an intolerance: too hot is a preference and has no place in the traffic light.
- An LLM that judges which steps are safe: a cost per recipe, and it would read like a promise.
