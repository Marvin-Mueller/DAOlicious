# How a verdict is made

The traffic light is the heart of DAOlicious. This page explains it end to end in one place:
what the ingest stores, what the runtime compares, and why a recipe ends up *Suits*,
*With changes*, *Unchecked* or *Doesn't suit*. The rules themselves live in
`DAOlicious.Domain` (`VerdictRule`, `KnowledgeGapRule`); the decisions behind them are the
ADRs linked in each section. Words in *italics* are the app's English UI labels; the
[glossary](glossary.md) maps them to the German ones and to the code.

## The short version

1. **Ingest, once per recipe:** every line that could be a problem for *anyone* becomes a
   stored flag: its load (histamine, lactose, traits), its structural role in this dish,
   the substitutes that would fix it, and what we do not know about it.
2. **Runtime, every request:** the flags are compared with the settings of the people at
   the table. No lookup, no scoring, no network: the same flags and the same people always
   give the same verdict.
3. **The colour follows two separate axes:** *whether* a line is a problem comes from the
   person (their settings and experience); *how bad* it is comes from the line's role in the
   recipe and whether a substitute exists.

```mermaid
flowchart LR
    subgraph Ingest["Ingest (Python + C#, once per recipe)"]
        A[recipe lines] --> B[parse and match<br/>to the knowledge base]
        B --> C[structural role<br/>per line]
        C --> D[flags_json:<br/>load, role, substitutes,<br/>gaps, doses, heat]
    end
    subgraph Runtime["Runtime (C#, every request)"]
        E[people at the table<br/>'Cooking for'] --> F{VerdictRule}
        D --> F
        F --> G{KnowledgeGapRule}
        G --> H[verdict + reasons]
    end
```

## 1. What the ingest stores

The ingest ([ADR 0001](adr/0001-ingest-and-runtime.md)) reads each ingredient line, finds
its canonical name and looks it up in the knowledge base. A line becomes a
**flag** (`FlaggedIngredient`) when it could be problematic for *some* settings
(`VerdictRule.IsCandidate`): histamine not "well tolerated", any lactose, or any trait.

| Part of the flag | Meaning | Decided by |
|---|---|---|
| Histamine class | `WellTolerated`, `Uncertain` or `Avoid` from the SIGHI list, plus whether freshness matters | knowledge base ([ADR 0016](adr/0016-public-code-private-data.md) for where the list lives) |
| Lactose load | `None`, `Low` or `High` | `lactose.json` |
| Traits | `Contains` (certainly in it) and `MayContain` (depends on the product): the 14 EU allergens, FODMAP groups, meat, pollen kinds and more | `traits.json`, word-part matching ([ADR 0007](adr/0007-diets-and-allergens.md)) |
| Structural role | `Defining` (the dish is built on it, tomato in shakshuka, the broth of a soup), `Supporting` or `Garnish` | heuristics in `structural_role.py` (one line at a time) and `dish_carrier.py` (the main protein and base, by kind and weight); a food the title names only as a side ("salmon with lemon", `title_side.py`) is judged like any other line; an LLM only for borderline lines ([ADR 0086](adr/0086-too-much-left-out-is-red.md) for soups) |
| Substitutes | every candidate with the load it *still* has, plus "check the label" for product-dependent traits | `substitutions.json` ([features/substitutes.md](features/substitutes.md)) |
| Knowledge gap | `Unknown` (no list knows the line) or `Histamine` (only the histamine list misses it) | knowledge base ([ADR 0070](adr/0070-knowledge-gaps-as-flags.md)) |
| Dose class | per trait with a published threshold (fructose, sorbitol): `small`, `large` or `unknown` per serving | `trait-doses.json` ([ADR 0028](adr/0028-dose-class-per-flag.md)) |
| Heat state | for pollen traits: whether a step really heats the line | `cooking_context.py` ([ADR 0071](adr/0071-heat-state-per-flag.md)) |

A food that only the steps or the title name ("mit Erdnüssen bestreuen") becomes a flag too, unless a
line explains it; it says so with `named_in` ([ADR 0097](adr/0097-foods-only-the-steps-name.md)).

Lines that nobody could have a problem with get no flag. Nothing person-specific is stored,
except one precomputed `verdict` column for the default settings, used for sorting.

When the knowledge base or the rules change, a fingerprint of them (`rules_stamp`) no longer
matches and the app re-rates every outdated recipe from its stored lines at the next start
([ADR 0019](adr/0019-re-rating-after-updates.md)).

## 2. Is this line a problem for this person?

`VerdictRule.IsProblematic` answers this per flag and per person, in this order:

1. **Own experience first.** A line the person marked "I don't tolerate it" always counts.
   A line they marked as tolerated (optionally up to an amount per serving) counts only for
   an avoided trait without a dose, such as a diet or an allergy: experience never overrides
   an allergy ([features/personal-thresholds.md](features/personal-thresholds.md)).
2. **Histamine** (only with histamine on): `Avoid` always counts; `Uncertain` counts if the
   person avoids uncertain foods, unless the food only matters when stale and the person
   assumes fresh produce.
3. **Lactose** (only with lactose on): `High` always counts; `Low` counts if the person also
   avoids residual lactose.
4. **Traits:** a trait counts when the person avoids it, either chosen directly or through a
   diet, which is only a preset of traits ([ADR 0007](adr/0007-diets-and-allergens.md),
   [ADR 0029](adr/0029-intolerance-settings-that-scale.md)). "May contain" counts too: for
   an allergy the label decides.
5. **Lifts by strictness:** a person can mark a trait "small amounts are fine" (a `small`
   dose class then drops out, [ADR 0028](adr/0028-dose-class-per-flag.md)) or, for pollen
   kinds, "cooked is fine" (a heated, heat-labile line drops out,
   [ADR 0071](adr/0071-heat-state-per-flag.md)). Nothing turns small or heated by guessing:
   `unknown` always counts.

A lifted line is never silently dropped: "Why?" still shows it with the reason it was lifted
(`IsLiftedBySmallAmount`, `IsLiftedByCooking`, `IsLiftedByOwnExperience`).

## 3. Several people at the table

The party is the set of people chosen under *Cooking for*, a group, or everyone
([ADR 0006](adr/0006-today-for-and-groups.md)). A flag counts as soon as it is a problem for
**anyone**, so the result is the strictest individual verdict. Guests are people too: they
can change the verdict when they bring settings.

For each counting flag, `ChooseSubstitution` picks the **first substitute that leaves no
problem for anyone at the table**, skipping substitutes someone does not tolerate and, for a
person who does not tolerate the original, "check the label" (the same food again).

## 4. From flags to a colour

Each counting flag contributes (`VerdictRule.ContributionOf`):

| The line | has a substitute that fits everyone | has none |
|---|---|---|
| `Defining` | *With changes* | **Doesn't suit** |
| `Supporting` | *With changes* | *With changes* (left out), counted |
| `Garnish` | *With changes* | *With changes* (left out) |

"Left out" is one clear instruction, never "or use sparingly": an amount within the person's own
limit (tolerated up to X g, small amounts fine) does not count in the first place, so a line that
counts goes.

Then two recipe-wide rules apply:

- **Too much left out** ([ADR 0086](adr/0086-too-much-left-out-is-red.md)): three or more
  different supporting lines without a substitute (`VerdictRule.LeftOutLimit`) make the recipe
  *Doesn't suit*: one seasoning less is an adaptation, four gone is another dish. Garnish never
  counts.
- **What we do not know** ([ADR 0074](adr/0074-unknown-lines-make-a-recipe-uncertain.md),
  `KnowledgeGapRule`): if the recipe would be *Suits* but a line with a knowledge gap counts
  for someone, it becomes *Unchecked* (yellow, marked `Uncertain`) and names the line
  ("Pfeffer: no data"). A gap never makes a recipe red and never changes a yellow or red
  that the lists decided. Garnish counts here too: an unknown garnish is not known to be
  harmless.

The result, `RecipeAssessment`, carries the colour **and** every counting flag with its
chosen substitute, so the recipe page can answer "why?" line by line. That breakdown is never
optimised away.

| Verdict | Label | Means |
|---|---|---|
| Green | *Suits* | Fine according to the list, as written. "Test your own threshold" still applies: this is never a medical promise. |
| Yellow | *With changes* | Fine with the marked substitutes or a left-out line. |
| Yellow + `Uncertain` | *Unchecked* | Nothing on the lists speaks against it, but at least one line has no data. |
| Red | *Doesn't suit* | A defining line has no substitute, or too much is left out. Hidden by default. |

## 5. Worked example

Shakshuka from the golden set (`tests/DAOlicious.Ingest.Cli.Tests/Golden/verdicts-golden.json`),
with the verdicts the tests pin for different people:

| Line | Role | Flag |
|---|---|---|
| 800 g Tomaten | `Defining` | histamine `Avoid` (liberator), nightshade, pollen cross-reactions |
| 4 Eier | `Defining` | trait egg |
| 2 Knoblauchzehen | `Supporting` | fructans |
| 2 EL Pflanzenöl | `Supporting` | – |

| Cooking for | Verdict | Why |
|---|---|---|
| histamine intolerance | **Doesn't suit** | tomato is defining and nothing replaces it |
| vegan | **Doesn't suit** | eggs are defining, no substitute |
| lactose intolerance, vegetarian or gluten-free | *Suits* | no flag counts |
| fructans, small amounts fine | *With changes* | garlic → garlic oil |
| histamine + vegan together | **Doesn't suit** | both reasons are listed |

## Where the rules live

| What | Where |
|---|---|
| Per-line and per-recipe rule | `src/DAOlicious.Domain/VerdictRule.cs` |
| Knowledge gaps | `src/DAOlicious.Domain/KnowledgeGapRule.cs` |
| Doses, heat, traits | `TraitDoseRule.cs`, `TraitHeatRule.cs`, `Traits.cs` in the Domain |
| Collecting flags at ingest | `RecipeScorer.CollectFlags` (Domain), run by `DAOlicious.Ingest.Cli` |
| Stored form of a flag | [data-contract.md](data-contract.md) (`flags_json`) |
| Reading flags at runtime | `src/DAOlicious.Runtime/RecipeEvaluation.cs` |
| Golden recipes with pinned verdicts | `tests/DAOlicious.Ingest.Cli.Tests/Golden/verdicts-golden.json` (`VerdictGoldenTests`; `ingest/tests/test_golden_verdicts.py` checks the ingest builds the same lines) |

Related rules that use the same flags but never change the verdict: scanned products and
restaurant dishes have their own "not sure" answers
([ADR 0032](adr/0032-products-as-one-line-per-ingredient-recipes.md),
[ADR 0033](adr/0033-eating-out.md)); measured histamine is shown as a detail only
([ADR 0075](adr/0075-measured-histamine-as-detail.md)); splitting a portion before adding a
line is an offer, not a verdict ([ADR 0076](adr/0076-split-point-per-line.md)).
