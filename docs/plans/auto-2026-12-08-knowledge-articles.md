# Knowledge articles: first articles (wish 23b)

Status: built · Date: 2026-12-08 · Origin: automatic (developer agent), wish 23b
(`knowledge-articles`), stacked on the design of 23a
([plan](auto-2026-12-08-knowledge-design.md), [ADR 0041](../adr/0041-knowledge-articles-as-content-files.md)).

## Problem and benefit
The "why" on the recipe page says *what* is wrong with a line in one sentence. People new
to histamine or lactose intolerance then ask *why* that matters (aged cheese, leftovers,
DAO, "small amounts", how much lactose). Short articles with public sources, one tap behind
the reasons, answer that inside the app's calm flow (principles item 1, transparency).

## Alternatives considered
All structural alternatives are in ADR 0041 ("Rejected alternatives"). Within 23b:
- **Rating article in the "Mehr dazu" line too:** rejected, "So bewerten wir" sits right
  below it and now opens that article; listing it twice is noise.
- **Help section title "Gut zu wissen"** (the design's wording): rejected, the disclaimer
  note above the recipe already carries that title. The section is "Hintergründe", which
  also matches the panel's "Alle Hintergründe".

## Fit (developer.md 4b)
1. **Flow and navigation:** as designed: one line at the end of the verdict panel, the
   existing "So bewerten wir" link (panel and disclaimer note) opens the rating article,
   the help page gets one section between tours and questions, and `/wissen/{id}` is the
   only new route (a page reached from those places, no tab, no header button). The
   settings' short "So bewerten wir" text links to the article ("Ausführlich erklärt").
2. **Concepts:** no store, no setting. Article files reuse the news fragments' layout
   through one shared reader (`News/SectionedFile`, the changelog parser now uses it too
   instead of a copy) and the news' Swiss fallback (ß → ss). Topics reuse the flag axes
   that `FlagText.Reason` already speaks about.
3. **Design system:** the panel line and the article page are new patterns, added to
   `docs/design/README.md` (building blocks) and the `/design` catalogue (panel example
   with the line, article and sources block) for travel packs, techniques and course
   paths to reuse. Help rows reuse `row--compact`. Styles in `css/articles.css`.
4. **Code architecture:** feature folder `src/DAOlicious.Web/Articles/` (record, file
   parser, Markdown subset renderer, catalog, topic map, `sources.json`, `*.md`), embedded
   like the changelog; pure topic map next to `FlagText`; page data through
   `ArticleCatalog` (ADR 0004); nothing in Domain, Data or the ingest. One row added to
   `docs/architecture.md`.

Small additions to ADR 0041, decided while building:
- Named topic `histamine`: a line that is on the list without a known mechanism
  ("ist laut Liste zu meiden") is the most common histamine reason; it links to
  `histamine-in-food`.
- Rows lifted by own experience add `personal`, rows lifted as small amounts add
  `small-amounts` (both `small-amounts` article).
- Every source needs a public https URL (checked at load).

## Design
| Article | Topics | Sources |
|---|---|---|
| `rating` (So bewerten wir) | `rating`, `role:Defining` | SIGHI list (cited, never quoted), EFSA 2010 lactose, Reese 2017 |
| `histamine-in-food` | `mechanism:HighHistamineContent`, `mechanism:OtherBiogenicAmines`, `histamine` | Reese 2017, EFSA 2011 biogenic amines |
| `fresh-and-leftovers` | `fresh` | EFSA 2015 fish storage, Reese 2017 |
| `dao` | `mechanism:DaoInhibitor`, `mechanism:GutPermeability`, `mechanism:HistamineLiberator` | Reese 2017 |
| `small-amounts` | `small-amounts`, `personal` | Reese 2017, EFSA 2010 lactose |
| `lactose` | `lactose` | EFSA 2010 lactose |

Notes on content checked against the sources:
- Reese 2017 (S1 guideline): DAO and HNMT degrade histamine; serum DAO measurement is not
  conclusive; there is no reliable evidence for histamine liberators in food (the `dao`
  article says so and explains why the note still shows); alcohol and NSAIDs are listed as
  factors of gut permeability, data on DAO-affecting drugs are inconsistent; avoidance,
  test phase, long-term individual diet; content varies widely within one product
  (Emmental, smoked mackerel).
- EFSA 2015: histamine forms in fish not kept cold enough; cooking, freezing and canning do
  not destroy it.
- EFSA 2010: most people with lactose maldigestion tolerate 12 g at once, more spread over
  the day, some react below 6 g.
- No dosing, diagnosis or treatment advice; every article page shows `About.Disclaimer`.

UI keys (`Articles.*`, five locales): "Mehr dazu:", "Alle Hintergründe", "Hintergründe",
"{0} Min. Lesezeit", "Zurück", "Quellen", "Stand: {0}", "Ausführlich erklärt".

## Test strategy
- Unit (`ArticleTests`): parser (front matter, languages, errors name the file), renderer
  (paragraph, list with continuation, bold, encoding), catalog (order by topic, unknown
  topic/source, topic claimed twice, Swiss fallback), `IsKnown`, `For` per axis and
  audience, shipped articles (all languages, ≤ 180 words, sources exist, every histamine
  mechanism has an article).
- Page (`ArticlePageTests`): article with disclaimer, sources, date and back link; foreign
  return URL ignored; unknown id; help order; panel line on a yellow recipe without the
  rating article; no line on green.
- E2E (`knowledge.spec.ts`, phone and desktop): tap "Mehr dazu" → article → back to the
  recipe; "So bewerten wir" → rating article; help list → article → back. Axe gate on
  `/wissen/dao` in light and dark.

## Risks
- Medical tone: only sourced statements, fixed disclaimer, reviewer checks sentences.
- Source drift: `reviewed` month per article.

## Acceptance criteria
- Six articles in de, en, es with sources; reachable from the panel, the rating links and
  the help; CI green.

## Out of scope
- Allergen, fructose and sorbitol, salicylate, nickel, nightshade, legume and diet articles;
  links from the ingredient check, trait picker and kitchen card (later rows).
