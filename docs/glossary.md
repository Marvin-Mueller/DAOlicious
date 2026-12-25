# Glossary

One term per concept, app-wide. The app speaks German first; this repository speaks
English. This table maps the three so a page, an issue and the code can be read together.
UI texts come from `src/DAOlicious.Web/Locales/` (de, en); if a label changes there, change
it here too.

## Verdict and rating

| Concept | UI (de) | UI (en) | Code |
|---|---|---|---|
| Traffic light of a recipe for the people at the table | – | – | `Verdict` (Green, Yellow, Red) |
| Fine as written | Passt | Suits | `Verdict.Green` |
| Fine with marked substitutes or a left-out line | Mit Anpassung | With changes | `Verdict.Yellow` |
| Nothing speaks against it, but a line has no data | Ungeprüft | Unchecked | `Verdict.Yellow` + `RecipeAssessment.Uncertain` ([ADR 0074](adr/0074-unknown-lines-make-a-recipe-uncertain.md)) |
| A defining line has no substitute, or too much is left out | Passt nicht | Doesn't suit | `Verdict.Red` ([ADR 0086](adr/0086-too-much-left-out-is-red.md)) |
| A potentially problematic recipe line with its load, role and substitutes, stored at ingest | a reason under „Warum diese Bewertung?“ | a reason under "Why this rating?" | `FlaggedIngredient`, `flags_json` |
| What an ingredient brings by itself: histamine class, lactose load, traits | – | – | `IngredientLoad`, `IntoleranceProfile` |
| What a line does in this dish: the dish is built on it / it supports / it decorates | – | – | `StructuralRole.Defining` / `Supporting` / `Garnish` |
| A property of a food a person may avoid: allergen, FODMAP group, meat, pollen kind | Unverträglichkeit, Allergie | intolerance, allergy | `FoodTraits` ([ADR 0007](adr/0007-diets-and-allergens.md)) |
| A fixed bundle of traits | Ernährung (vegetarisch, vegan …) | diet | `Diet`, `DietRules` |
| A line no rating list knows | keine Daten | no data | `KnowledgeGap` ([ADR 0070](adr/0070-knowledge-gaps-as-flags.md)) |
| A trait the product label decides | Etikett prüfen | check the label | `MayContain`, `Substitution.LabelCheck` |
| Small per-serving amount of a dosable trait is fine | Kleine Mengen | Small amounts | `IntoleranceSettings.SmallAmountsFine`, dose class ([ADR 0028](adr/0028-dose-class-per-flag.md)) |
| A person's own experience with a food | Vertragen / Nicht vertragen | Tolerated / Not tolerated | `IntoleranceSettings.Tolerates`, `DoesNotTolerate` |
| Swiss histamine food list the histamine rating is based on | SIGHI-Liste | SIGHI list | `SighiProfileRepository` ([ADR 0016](adr/0016-public-code-private-data.md)) |

How these fit together: [How a verdict is made](verdict.md).

## People and households

| Concept | UI (de) | UI (en) | Code |
|---|---|---|---|
| Someone with their own settings | Person | person | `PersonProfile`, `profiles.json` |
| Visitor for one meal | Gast | guest | a `PersonProfile` with a `GuestVisit` |
| Saved set of people | Gruppe | group | `CookingGroup`, `groups.json` (ids start with `g-`) |
| Who is eating today; expires at 04:00 | Heute für | Cooking for | selection key `alle` / `g-…` / `id,id`, cookie `dao-fuer` ([ADR 0006](adr/0006-today-for-and-groups.md)) |
| The people a verdict is made for | – | – | audience, party |
| Everyone sharing one data folder and recipe set | Haushalt | household | `households/<id>/`, `HouseholdRegistry` ([ADR 0036](adr/0036-households-as-tenants.md)) |

## Recipes

| Concept | UI (de) | UI (en) | Code |
|---|---|---|---|
| The recipe as imported | Original | Original | `recipes` row |
| The recipe with substitutes put into lines and steps | Angepasst | Adapted | `AdaptedRecipe`, written variants ([ADR 0034](adr/0034-recipe-variants.md)) |
| The household's own edited copy | Unsere Fassung | Our version | `own:<household>` rows ([features/our-version.md](features/our-version.md)) |
| A missed dish rebuilt so that it suits, numbered after every change | Version 1, 2 … | version 1, 2 … | `ComebackDish` ([features/bring-back.md](features/bring-back.md)) |
| Recipe draft from a photo, PDF or text, checked before saving | Entwurf | draft | `DraftStore` ([ADR 0011](adr/0011-import-sources-draft.md)) |
| Expensive, offline enrichment of a recipe | – | – | ingest (`ingest/`, `DAOlicious.Ingest.Cli`) |
| Cheap, read-only work per request | – | – | runtime ([ADR 0001](adr/0001-ingest-and-runtime.md)) |

## Main areas (tabs)

| UI (de) | UI (en) | Route |
|---|---|---|
| Rezepte | Recipes | `/` |
| Woche | Week | `/week` |
| Einkauf | Shopping | `/shopping` |
| Tagebuch | Diary | `/diary` |
| Auswärts | Eating out | `/eating-out` |
| Einstellungen | Settings | `/profile` |

## Project words

| Term | Meaning |
|---|---|
| ADR | Architecture decision record in [`adr/`](adr/README.md) |
| Plan | Design of a feature that is not live yet, in [`plans/`](plans/README.md) |
| Feature doc | How a live feature works, in [`features/`](features/README.md) |
| Wish *NNx* | A row in the backlog [`automation/ideas.md`](automation/ideas.md); the number is the direction, the letter the stage (wish 13c = scanner, stage c) |
| Changelog fragment | One file per user-visible change in [`changelog.d/`](../changelog.d/README.md) |
| `flags_version`, `rules_stamp` | Versions of the stored flags and of the rating rules ([data-contract.md](data-contract.md), [ADR 0019](adr/0019-re-rating-after-updates.md)) |
