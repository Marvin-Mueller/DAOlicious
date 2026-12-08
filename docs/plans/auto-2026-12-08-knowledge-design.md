# Knowledge articles: design (wish 23a)

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 23a
(`knowledge-design`), direction 23 of [big-directions.md](big-directions.md#23-knowledge).
Decision: [ADR 0041](../adr/0041-knowledge-articles-as-content-files.md).
Mock-up: [`docs/design/mockups/knowledge.js`](../design/mockups/knowledge.js).

## Problem and benefit
The "why" on the recipe page names the problem in one sentence ("Parmesan: contains
histamine and a little lactose, releases histamine"). People new to histamine intolerance
then ask the next question: *why* is aged cheese a problem, why are leftovers, what is
DAO, what does "small amounts are fine" mean? Today the app cannot answer; they search
the web and find contradicting lists. Short, sourced explanations right behind the reason
make the rating understandable and trustworthy (principles item 1, transparency).

## Alternatives considered
- **Longer "why" sentences:** every recipe page grows; the same paragraph repeats on every
  recipe with cheese. Rejected.
- **Texts in the locale files, a sheet on the recipe page, an article per ingredient,
  generated articles, a knowledge tab:** see ADR 0041, "Rejected alternatives".
- **Link to external pages** (SIGHI, patient leaflets): sources differ in quality and
  language, some are not public, links rot, and the app leaves its calm flow. Sources are
  cited inside the article instead.

## Fit (developer.md 4b)
1. **Flow and navigation:** an article answers a question that comes up while reading a
   verdict, so it opens from the verdict panel (one "Mehr dazu" line under the reasons) and
   from "So bewerten wir" in the same panel. Browsing all of them belongs to the help page
   (`/hilfe`), which already holds tours and common questions: a new section
   "Gut zu wissen" there. The only new route is the article page `/wissen/{id}`; no tab, no
   header button, no settings section. Why a page and not a sheet: ADR 0041, point 3.
2. **Concepts:** no new store or setting. Articles are content like the news files and
   reuse their format (front matter plus language sections, ADR 0023) and their Swiss
   fallback. The link from a reason reuses the axes the "why" already uses
   (`FlagText.Reason`: histamine content, liberator, DAO, gut, fresh, lactose, traits,
   personal, small amounts). "So bewerten wir" today jumps to a short text in the settings
   (`/profile#bewertung`); it becomes the `rating` article, so there is one explanation of
   the traffic light instead of two.
3. **Design system:** the "Mehr dazu" line reuses the panel's quiet info link
   (`verdict-panel__info`, icon `info`); help rows reuse `row--compact`; the article page
   uses `narrow`, `page-title` and the existing typography (`docs/design/README.md`) with
   one new pattern, the source list (`article__sources`, small muted text, numbered).
   Both go into the `/design` catalogue in 23b so travel packs (25), techniques (34) and
   course paths (39) reuse them.
4. **Code architecture:** a feature folder `src/DAOlicious.Web/Articles/` (catalog,
   parser, renderer, topic map, endpoint-free page in `Components/Pages`), embedded files
   like the changelog. The topic map is presentation logic next to `FlagText`, pure and
   unit-tested; nothing in Domain, Data or the ingest changes. Fits ADR 0001 (no lookup at
   runtime), ADR 0004 (page gets data through `ArticleCatalog`, no SQLite), ADR 0008 (UI
   strings stay keys; articles are prose like the news). Recorded in ADR 0041.

## Design

### Topics and first articles
| Article id | Title (de) | Topics | Stage |
|---|---|---|---|
| `histamine-in-food` | Warum gereifte und fermentierte Lebensmittel? (short: Histamin im Essen) | `mechanism:HighHistamineContent`, `mechanism:OtherBiogenicAmines` | 23b |
| `fresh-and-leftovers` | Warum frisch, warum keine Reste? | `fresh` | 23b |
| `dao` | Was ist DAO? | `mechanism:DaoInhibitor`, `mechanism:GutPermeability`, `mechanism:HistamineLiberator` | 23b |
| `small-amounts` | Was heisst „wenig ist ok“? | `small-amounts`, `personal` | 23b |
| `lactose` | Wie viel Laktose geht? | `lactose` | 23b |
| `rating` | So bewerten wir | `rating`, `role:Defining` | 23b |
| `allergens` | Allergene und „kann enthalten“ | `trait:` the 14 EU allergens | later |
| `fructose-sorbitol` | Fruktose und Sorbit | `trait:Fructose`, `trait:Sorbitol` (FODMAP groups when merged) | later |
| `salicylates`, `nickel`, `nightshades`, `legumes`, `diets` | … | their traits | later |

Liberators sit in `dao` for 23b (one article on "how the body handles histamine": DAO,
liberators, alcohol); they get their own article only if the text gets too long.

### Article file (example, shortened)
```markdown
---
id: fresh-and-leftovers
topics: fresh
sources: EAACI-2017 EFSA-2011
reviewed: 2026-12
---

## de
# Warum frisch, warum keine Reste?
short: Frisch und Reste
Bakterien bilden Histamin, solange Fisch, Fleisch und gekochtes Essen warm oder lange
liegen. …
- Fisch und Hackfleisch frisch kaufen und am selben Tag kochen.
- Reste rasch abkühlen und einfrieren statt im Kühlschrank aufbewahren.
…
```
Draft wording only; the 23b PR writes and sources every text.

### Candidate sources (checked and entered in `sources.json` in 23b)
- Reese I. et al., "Guideline on management of suspected adverse reactions to ingested
  histamine", Allergo J Int 2017 (DGAKI, ÄDA, SGAI and others): mechanisms, DAO, the
  role of a diet and of testing one's own threshold.
- EFSA Panel on Biological Hazards, "Scientific Opinion on risk based control of biogenic
  amine formation in fermented foods", EFSA Journal 2011;9(10):2393: histamine formation
  by bacteria, ripening, storage temperature.
- EFSA NDA Panel, "Scientific Opinion on lactose thresholds in lactose intolerance and
  galactosaemia", EFSA Journal 2010;8(9):1777: most people with lactose intolerance
  tolerate about 12 g at once.
- Regulation (EU) 1169/2011, Annex II, and Commission Notice 2017/C 428/01 (allergens,
  "may contain") for the later allergen article.
- The SIGHI list is cited as the basis of the rating in `rating`, never quoted.

### Runtime
- `ArticleCatalog` (singleton, built once at startup from the embedded files): articles
  by id and by topic, per language with fallback (de-CH, gsw → de with ß → ss; unknown →
  en). Fails the start on a malformed file (the tests catch it first).
- `ArticleTopics.For(FlaggedIngredientDto flag, Concerns concerns)`: topics of one "why"
  row, from the same branches as `FlagText.Reason` (histamine only when `concerns.Histamine`,
  lactose only when `concerns.Lactose`, traits from `concerns.Traits | UncertainTraits`,
  `personal` when `concerns.Personal`), plus `role:Defining` when the row blocks.
  Small-amount rows (`RecipeSmallAmounts`) add `small-amounts`.
- Recipe page: `RecipeArticles` component (own file, ADR 0023 hotspot rule) under the
  "why" lists: "Mehr dazu:" plus up to three article links, distinct, order of the rows;
  more than three adds "Alle Hintergründe" (`/hilfe#wissen`). Nothing when no article
  matches (green recipe without notes).
- `/wissen/{id}`: `ArticlePage.razor`; unknown id → the existing not-found page. Back link
  from `returnUrl` (validated by `ReturnUrl`), default `/hilfe#wissen`.
- Help: section `id="wissen"` "Gut zu wissen" with one row per article (title, reading time), between "Rundgänge" and "Häufige Fragen".

### UI (draft wording, German; keys in `Locales/*.json` for all languages when built)
- Panel line: "Mehr dazu:" + the articles' short titles as links ("Histamin im Essen",
  "Laktose"), wrapping like words, each link at least `--tap-min` high.
- Help section title: "Gut zu wissen"; row meta: "{0} Min. Lesezeit" (from the word count).
- Article page: back link "Zurück", source heading "Quellen", date line "Stand: {0}"
  (month and year in the UI culture), the disclaimer sentence `About.Disclaimer` as a quiet
  line above the sources (not the dismissable card).
- Empty states: none needed (the catalog ships with the app; a topic without an article
  shows no link).

## Architecture
- `DAOlicious.Web/Articles/`: `Article` (record), `ArticleFile` (parser, shares the
  front-matter and section reading with `ChangelogFragment` through one small helper
  instead of a copy), `ArticleCatalog`, `ArticleTopics`, `ArticleMarkup` (subset renderer,
  HTML-encoded), `sources.json`, `*.md`.
- `Components/Pages/ArticlePage.razor`, `Components/UI/RecipeArticles.razor`, a help section
  in `HelpSettings.razor` (or its own `HelpArticles.razor` to keep the file small).
- `docs/architecture.md`: one row in "Where a new feature goes".
- No new project, store, dependency or contract change; nothing in the ingest.

## Stages
- **23b `knowledge-articles`:** the folder, catalog, parser, renderer, topic map, page,
  help section, panel line, the six articles of the table (de, en, es) with sources, tests,
  E2E (phone): on the yellow demo recipe tap "Mehr dazu" → article page with sources, back
  link returns to the recipe; help lists the articles. News fragment `kind: new` with a
  `spot` on the panel line.
- **Later rows** (idea agent): allergen, fructose and sorbitol, salicylate, nickel,
  nightshade, legume and diet articles; links from the ingredient check, trait picker
  and kitchen card; techniques (34) and course paths (39) reuse the article page.

## Test strategy
- Unit (`DAOlicious.Web.Tests`): parser (front matter, sections, missing language,
  unknown topic, unknown source → error with file name), renderer (paragraph, list, bold,
  HTML encoding, nothing else passes through), catalog (fallback chain, ß → ss), topic map
  per axis and audience (lactose-free person does not get the histamine article), length
  limit, one article per topic.
- E2E (phone profile): the flow above, light and dark, axe gate on `/wissen/{id}`.

## Risks
- **Medical tone:** an article could read like advice. Mitigation: only sourced statements,
  fixed disclaimer, reviewer checks every sentence against the sources.
- **SIGHI leakage:** listing foods "as SIGHI rates them" would republish the list.
  Mitigation: mechanisms and a few examples from public sources only (ADR 0041, point 4).
- **Translation drift:** three languages per article; CI checks presence, the reviewer
  checks meaning. Articles stay few and short.
- **Stale content:** `reviewed` month on every article; the idea agent's quality check can
  list articles older than a year.

## Acceptance criteria
- ADR 0041 accepted, plan and mock-up in the repo, ideas rows 23b and the later articles
  match the stages.
- Mock-up rendered at 390 px in light and dark (recipe panel line, article page, help
  section) without horizontal scrolling or console errors.

## Out of scope
- Any product code (stage 23b).
- Articles beyond the six of 23b; links from other pages than the recipe page and help.
- Search over articles, a feed, notifications about new articles.
- Personalised article text (per person or threshold).
