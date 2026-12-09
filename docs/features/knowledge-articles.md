# Knowledge articles: content files, linked from the stored reasons

> How the feature works and why. Formerly ADR 0041 (2026-12-08); kept as a feature description since the feature is live.

## Context
Wish 23 ([big-directions.md](../plans/big-directions.md#23-knowledge)): short, vetted
explanations with sources ("why aged cheese?", "why not leftovers?", "what is DAO?",
"what does 'small amounts' mean?"), reachable from every verdict and from the help. The
"why" on the recipe page already says *what* is wrong with a line in one sentence
(`FlagText.Reason`: "contains histamine, releases histamine"); it cannot say *why that
matters* without growing into a paragraph on every recipe.

Four things have to be settled before any text is written:

- **Where the articles live** and how they are translated (de, en, es, Swiss variants).
- **How a reason finds its article** without a knowledge base lookup at runtime (ADR 0001).
- **Where a person opens them** without a new tab, feed or bolted-on button (principles,
  item 3; "not a blog" in big-directions.md).
- **What an article may say**: sources, review, no medical promise, and the SIGHI list is
  not in the public domain (ADR 0016).

## How it works
1. **One content file per article in the web project.** `src/DAOlicious.Web/Articles/<id>.md`,
   embedded like the changelog fragments (ADR 0023), same layout: front matter, then one
   section per language.
   ```markdown
   ---
   id: dao
   topics: mechanism:DaoInhibitor mechanism:GutPermeability
   sources: EAACI-2017 EFSA-2011
   reviewed: 2026-12
   ---

   ## de
   # Was ist DAO?
   short: DAO
   Diaminoxidase (DAO) baut Histamin aus dem Essen schon im Darm ab. …

   ## en
   # What is DAO?
   …

   ## es
   # ¿Qué es la DAO?
   …
   ```
   - `de`, `en` and `es` are required; `de-CH`, `gsw-zh` and `gsw-be` use German with
     ß → ss, like the news (`NewsCatalog`). No locale keys: an article is prose of several
     paragraphs, not a UI string (ADR 0008 keeps keys for UI texts; the news files set the
     precedent for translated prose next to them).
   - Body: a title line (`# …`), a `short:` line with a two- or three-word title for links
     in tight places (the verdict panel), then at most about 180 words per language, paragraphs and simple lists
     only (`**bold**`, `- item`). A tiny renderer in `Articles/` turns that subset into
     HTML with encoding; no Markdown package, no raw HTML in the files.
   - `sources` names entries of one shared file `Articles/sources.json` (id, author or
     publisher, title, year, URL). The article page lists them under the text with the
     `reviewed` month. The same source used by five articles is written once.
2. **Topics are fixed keys of the stored flags, not ingredient names.** An article declares
   which reasons it explains: `mechanism:<HistamineMechanisms value>`,
   `fresh` (`FreshnessDependent`), `lactose`, `trait:<FoodTraits value>`, `small-amounts`
   (dose class, ADR 0028 and [personal-thresholds.md](personal-thresholds.md)), `personal` (own experience), `role:Defining`
   (why a load-bearing line makes "Passt nicht"), `rating` (how the traffic light works).
   A pure function `ArticleTopics.For(flag, concerns)` in `Articles/` (next to `FlagText`,
   which builds the sentence from the same fields) returns the topics of one "why" row in
   the order of its clauses; `ArticleCatalog` maps topics to the articles that exist. So
   the runtime maps a handful of enum values to file ids: no ingredient names, no knowledge
   base, no network (ADR 0001). A topic without an article simply shows no link, so
   articles can arrive one by one.
3. **Opened from the verdict, read on its own page.**
   - **Recipe page:** one quiet line at the end of the verdict panel, "Mehr dazu:" with the
     short titles of the articles behind the shown reasons (distinct, in the order of the rows,
     at most three, then "Alle Hintergründe" to the help list). No link per row: the rows
     stay one sentence each and the panel gets one line, not one per ingredient.
   - **"So bewerten wir"** in the panel, today a jump to `/profile#bewertung`, opens the
     `rating` article instead, and so does the same button on the disclaimer card
     (`DisclaimerHint`); the short `About.Text` on the settings page stays and links there
     too.
   - **Article page** `/wissen/{id}`: title, text, the disclaimer sentence
     (`About.Disclaimer`, always shown as a quiet line, not the dismissable card), sources
     with date, and a back link to where the person came from (`returnUrl`,
     `ReturnUrl.cs`, same pattern as the tours). A page and not a sheet: articles are long
     enough to scroll, can be shared and bookmarked, and the service worker caches them for
     offline use like any page (ADR 0017).
   - **Help** (`/hilfe`): a section "Gut zu wissen" between the tours and the common
     questions, listing all articles as rows (the existing `row--compact` pattern). This is
     the only list; there is no feed, no new tab, no header button and no order by date.
   - **The same line elsewhere** (`ArticleLinks.razor`, one component for all places): under
     the ingredient check ("Zutat prüfen", topics of each person's answer,
     `ArticleTopics.ForAdvice`), below a person's settings and under the kitchen card
     (topics of what they set: histamine, lactose, each ticked trait, own experience, small
     amounts, `ArticleTopics.ForSettings`). Diet traits do not count there: a vegan is not
     sent to the allergen article. On the person page the line sits after the form, from
     the saved settings, never inside it: the form saves with a button and a tap on a link
     would drop unsaved changes. The guest sheet shows no line (guests have no access to
     the article pages).
4. **What an article may say.**
   - Only what its listed sources say, in own words; every article cites at least one
     public source. Sources that are not public (the SIGHI list) are never quoted and their
     per-food ratings are never reproduced: an article explains mechanisms ("matured foods
     contain more histamine") and names typical examples from public sources, it does not
     publish a list.
   - No dosing, no diagnosis, no treatment advice (no DAO supplements, no antihistamines);
     each article ends in the same disclaimer as the verdict ("Kein medizinisches
     Versprechen …") and, where it fits, "talk to your doctor or dietitian".
   - Reviewed like knowledge base data: a PR that adds or changes an article needs its
     sources in `sources.json`, all three languages and the reviewer's check that every
     statement is covered by a source.
5. **Tests in CI** (`DAOlicious.Web.Tests`): every file parses; `de`, `en`, `es` present;
   every topic key is a real enum value or one of the named keys; every source id exists;
   no topic is claimed by two articles; length limit per language; `ArticleTopics.For`
   per axis (histamine content, liberator, DAO, fresh, lactose, trait, small amounts,
   personal). The glossary check (wish `glossary-check`) covers the German texts once it
   exists.

## Consequences
- One new folder `Articles/` in the web project (catalog, parser, topic map, renderer), one
  new page and one help section; no new store, no new setting, no contract change.
- `docs/architecture.md` gets one line in "Where a new feature goes" ("Explanations for
  people: `Articles/*.md`").
- Articles stay valid without re-rating: they hang on the axes of the flags, which do not
  change when the knowledge base grows.
- Wording in the verdict panel stays as it is; the article carries the explanation the
  one-line reason cannot.
- Translating an article is real work for every new article (three languages, reviewed),
  so articles stay few and short.

## Rejected alternatives
- **Article text in `Locales/*.json`:** multi-paragraph prose as keys is hard to review
  and translate, and the locale CI rules (no hard-coded text, same key set) do not fit
  optional prose.
- **A link on every "why" row:** five rows with "Mehr dazu" on a red recipe is noise; the
  reasons of one recipe usually share two or three articles.
- **Sheet on the recipe page** instead of a page: every recipe page would carry the
  hidden text of all its articles, a sheet cannot be shared or bookmarked, and the help
  list would still need a page.
- **Article per ingredient** ("Parmesan", "Tomato"): hundreds of texts, a knowledge base
  lookup at runtime or a new stored field per line, and too close to republishing the
  SIGHI list.
- **Generated articles** (LLM at runtime or at ingest): unreviewed health text; articles
  are written and reviewed once, in the PR.
- **A knowledge tab or a feed:** big-directions.md, "not a blog"; the help page already is
  the place for background.
