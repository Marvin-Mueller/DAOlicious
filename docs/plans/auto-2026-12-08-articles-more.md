# Knowledge articles: more why articles (wish 23b·)

Status: built · Date: 2026-12-08 · Origin: automatic (developer agent), wish 23b·
(`articles-more`), follows [first articles](auto-2026-12-08-knowledge-articles.md) and
[ADR 0041](../adr/0041-knowledge-articles-as-content-files.md).

## Problem and benefit
The first six articles explain the histamine and lactose reasons. A recipe that is yellow
because of an allergen, fructose, sorbitol, a FODMAP group, salicylates or nickel shows no
"Mehr dazu" line yet, although these are exactly the reasons people new to them ask about
("what does *may contain* mean?", "why apples?", "is a low-salicylate diet proven?").

## Alternatives considered
- **One article per trait** (14 allergens, five FODMAP groups): rejected, the texts would
  repeat each other; one article per kind of reason reads better and stays within the
  180-word limit.
- **Separate `fructose-sorbitol` article** as in the design table: merged into `fodmap`,
  because fructose and sorbitol are two of the six FODMAP groups and the app already
  treats "low FODMAP" as their union (`Fodmap.Traits`).
- **All remaining rows in one PR** (also nightshades, legumes, diets): split. For those
  three no source was checked yet that says more than the app's own rules (for example on
  animal rennet in cheese); they follow as their own row instead of unsourced text.

## Fit (developer.md 4b)
1. **Flow and navigation:** nothing new. The existing "Mehr dazu" line of the verdict panel
   picks the new articles through `ArticleTopics.For` (trait topics already existed), and
   the help section "Hintergründe" lists them.
2. **Concepts:** no new term, store or setting; only content files and sources.
3. **Design system:** article page and panel line unchanged.
4. **Code architecture:** content only (`src/DAOlicious.Web/Articles/*.md`,
   `sources.json`), as ADR 0041 planned. No code change.

## Design
| Article | Topics | Sources |
|---|---|---|
| `allergens` | the 14 EU allergens, the eight single tree nuts, pine nuts | EU 1169/2011 Annex II, FSA guidance on precautionary allergen labelling |
| `fodmap` | `trait:Fructose`, `Sorbitol`, `Fructans`, `Gos`, `Mannitol` | Monash University "3 steps", Benardout et al. 2022 (BJN) |
| `salicylates` | `trait:Salicylates` | Skypala et al. 2015 (Clin Transl Allergy) |
| `nickel` | `trait:Nickel` | EFSA CONTAM 2020 nickel opinion |

Facts checked against the sources:
- 1169/2011: 14 allergen groups emphasised in the ingredients list of prepacked food,
  sulphites above 10 mg/kg or 10 mg/l, information also for non-prepacked food.
- FSA: "may contain" is voluntary and only for a cross-contact risk that cannot be
  removed.
- Monash: step 1 two to six weeks with a dietitian, step 2 reintroduction, step 3 avoid
  only triggers; tolerance can change, retest later.
- Benardout 2022: only apples, pears, mangoes (and Asian pears) bring more than 1 g of
  excess free fructose per serving.
- Skypala 2015: no published evidence for the efficacy of low-salicylate diets; values vary
  widely between studies (origin, processing, storage); high in spices, herbs, berries,
  raisins, tomato purée, tea, wine; reintroduce, dietitian oversight.
- EFSA 2020: eczematous flare-ups in nickel-sensitised people are the critical acute
  effect; grains contribute most to chronic exposure; beans, coffee, ready-to-eat soups,
  chocolate and breakfast cereals for high acute exposure.

## Test strategy
- `ArticleTests.Shipped_*`: the ten articles load in every language within 180 words, all
  sources exist, and every allergen, sugar and sensitivity trait has exactly one article
  (diet traits, legumes and nightshades excluded until their row lands).
- Existing page and E2E tests cover the panel line and article page unchanged.

## Risks
- Medical tone: only sourced statements, no dosing, the article page keeps the disclaimer.

## Acceptance criteria
- Four new articles in de, en, es with sources; reachable from the panel line and the help;
  CI green.

## Out of scope
- Articles for nightshades, legumes and diets (follow-up row).
- Links from the ingredient check, trait picker and kitchen card (`articles-links`).
