# Diets, allergies and other intolerances

As of 2026-12-07. Decision and rationale: [ADR 0007](../adr/0007-diets-and-allergens.md).

## Goal
Besides histamine and lactose, every person can have a **diet** (everything,
pescatarian, vegetarian, vegan) and any **allergies/intolerances**. Traffic light,
filters, "Today for", "Why?" and substitutes take them into account
automatically, even mixed in one round ("vegan + celiac disease").

## Stages

| Stage | Content | Status |
|---|---|---|
| 1 | Assessment: `FoodTraits` (14 EU allergens, meat, pork, honey, animal rennet, alcohol), knowledge base `traits.json`, substitute with residual load, `flags_version` 4, hardened parser, golden set | PR 1 |
| 2 | Settings: diet + traits per person, most common on top, the rest with search; "Why?" names gluten, meat …, „Etikett prüfen“ ("check the label") | PR 2 |
| 3 | Fructose and sorbitol: built as two food traits instead of a load of their own (reasons in `auto-2026-12-07-fructose-sorbitol.md`), sources: Monash FODMAP groups, DGE | PR #28 |
| 4 | Individual nuts (only hazelnut …), nightshades, legumes; blocking a specific ingredient is done as "not tolerated" (#70) and dislikes (#18) | planned, wishes 10a–10d in [more-intolerances.md](more-intolerances.md) |
| 5 | Hidden fructose, amounts per serving, FODMAP with phases, salicylates, nickel | planned, wishes 7a–9b in [more-intolerances.md](more-intolerances.md) |

## UX (stage 2, implemented)
- Per person below the intolerances, **allergies and more**: the most common as
  chips (gluten, milk protein, egg, nuts, peanuts, soy), below that „Weitere“ ("More": fish,
  crustaceans, mollusks, sesame, celery, mustard, lupins, sulfites, pork,
  alcohol). Expanded as soon as something there is selected.
- **Eats**: everything / pescatarian / vegetarian / vegan as chips (four segments don't fit
  side by side on the phone), for pescatarian and vegetarian additionally
  „Käse mit tierischem Lab ist ok“ ("cheese with animal rennet is OK", shown and hidden via
  CSS `:has`).
- Deliberately **no search field**: there are 16 choices, all readable at a glance.
  A search field would be an extra control with no gain. If stage 3/4 brings a
  longer list (individual nuts, own ingredients), it will be added there.
- Texts central in `TraitText` (`T.DietName`, `T.TraitName`, `T.TraitNames`), all languages.
- "Why?" on the recipe page names the traits via `RecipeEvaluation.ConcernsFor`
  (rework of "Why?" in the design thread, PR #37), „Etikett prüfen“ for „je nach Produkt“
  ("depends on the product").

## Accuracy
- Golden set `tests/DAOlicious.Knowledge.Tests/Golden/traits-golden.txt`: real
  ingredient lines with expected traits, exact comparison. Every reported gap
  is added there as a case.
- Conservative: rather „je nach Produkt“ than a wrong green. Traces
  („kann Spuren enthalten“, "may contain traces") are a matter for the label and not part
  of the assessment.
- Sources: [docs/knowledge-base/sources.md](../knowledge-base/sources.md).
