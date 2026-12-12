# Technique how-tos: steps tagged at ingest, how-tos as knowledge articles

> How the feature works and why. Formerly ADR 0054 (2026-12-08); kept as a feature description since the feature is live.

## Context
Wish 34 ([big-directions.md](../plans/big-directions.md#34-technique-how-tos-in-the-cooking-mode)):
when a step needs a technique ("unterheben", "anschwitzen", "blind backen", "pochieren"), a
short how-to should open right there in the cooking mode. Recipes are written for people who
already know these words; people who cook around an intolerance often cook more from scratch
than before (no ready-made sauces, no stock cubes) and meet them for the first time.

Four things have to be settled before code:

- **Who finds the technique in a step.** The cooking mode already reads timers and step
  ingredients from the stored text at display time ([features/cooking-mode.md](cooking-mode.md), `StepTimers`,
  `StepIngredients`), but that ADR names the limit: matching that needs knowledge belongs in
  the ingest, with a new column. A technique vocabulary per language is curated knowledge,
  and big-directions.md asks for the structural-role pattern (keywords first, LLM only for
  borderline cases), which is ingest work (ADR 0001).
- **Where the how-to texts live.** Knowledge articles (ADR 0041) are already content files
  with three languages, sources, review rules, a parser, a renderer, a page and a help list.
- **Where the how-to opens** without leaving the step: the cooking mode is one step per
  screen, timers run in it, and the kitchen is often offline (ADR 0017).
- **Which text versions carry the tags:** the stored German steps, their translations
  (`recipe_translations`, same step count, checked by `llm_translate.py`) and written
  variants (`recipe_variants`, ADR 0034, own steps).

## How it works
1. **Steps are tagged at ingest, stored per recipe row.** A new pure module
   `ingest/daolicious_ingest/techniques.py` reads a curated vocabulary
   `ingest/daolicious_ingest/techniques.json` (technique id, German patterns, words that
   rule a match out) and tags the stored German steps. Result in a new nullable column
   `techniques_json` on `recipes` and on `recipe_variants` (its own steps):
   ```json
   [{"step": 2, "at": 41, "id": "sweat"}, {"step": 4, "at": 0, "id": "fold-in"}]
   ```
   `step` is the 0-based index into `instructions_json`, `at` the character offset of the
   match in the German step, `id` the technique. At most one entry per technique and step;
   at most three entries per step (the first three in text order). `NULL` = not tagged yet
   (older row), `[]` = tagged, nothing found.
   - **Keywords only in the first stage.** Patterns are chosen to be unambiguous ("unterheben",
     "blind backen", "anschwitzen"); a word that is ambiguous in German ("aufschlagen": whip
     or crack an egg; "abschrecken" outside cooking water) is listed only with the context
     that settles it, or not at all. A missed tag costs nothing (the step reads as before);
     a wrong tag shows a how-to that does not fit, so precision beats recall. The LLM
     fallback named in big-directions.md is not built now: it becomes a row of its own only
     if a sample of real recipes shows that keywords miss techniques people ask about, and
     then it runs at ingest and is cached like `llm_role.py`.
   - **Backfill through the rules stamp.** The vocabulary is a `*.json` of the ingest
     package, so `rules_stamp.py` already hashes it and `rerate` re-tags every row after a
     change, without fetching anything. No `flags_version` bump: the flags do not change.
   - **Variants** are tagged by `write_variant.py` from the variant's own steps with the
     same function.
2. **Translations reuse the German tags by step index.** Translated steps line up one to one
   with the German ones, so a tag's `step` holds for every language; `at` only holds for the
   German text. The runtime places a how-to on a screen of the step like this: German text
   (incl. Swiss variants) → the part (`StepSplitter`) that contains offset `at`; any other
   language, and a German text that no longer contains the matched word at `at` (an edited
   recipe before re-tagging) → the step's first part. Deterministic, no lookup.
3. **How-tos are knowledge articles of kind `technique`.** One file per technique in the
   existing `src/DAOlicious.Web/Articles/` folder, same parser, renderer, review rules and
   `/knowledge/{id}` page (ADR 0041), with two additions in the front matter:
   ```markdown
   ---
   id: fold-in
   kind: technique
   topics: technique:fold-in
   sources:
   reviewed: 2026-12
   ---
   ```
   - `kind: technique` (default `knowledge`) groups the help list and sets a shorter limit
     (about 120 words per language: a how-to is three to five short steps).
   - Topic `technique:<id>` joins the topic keys of ADR 0041; `ArticleCatalog` maps the
     stored id to its article like any topic. A tag whose technique has no article yet shows
     nothing, so how-tos can arrive one by one, and the vocabulary may know more techniques
     than there are texts.
   - **Sources:** ADR 0041 requires at least one public source per article. A technique
     how-to that only says how to handle food in the pan needs none: it is the app's own
     kitchen advice, reviewed like any text. As soon as it says something about food safety,
     histamine or an intolerance ("cool blanched vegetables quickly", "eggs for a
     low-histamine kitchen"), the rule of ADR 0041 applies, and it links the knowledge
     article that explains it instead of repeating it. The CI test enforces sources for
     `kind: knowledge` only.
4. **The how-to opens as a sheet on the step's screen.** Under the step text (above "Dafür
   brauchst du"), one quiet row per tagged technique: book icon and "So geht's:
   Unterheben" (`short:` title). Tapping it opens a bottom sheet (`[popover].sheet`, design
   system) with the how-to text and a link "Ganzer Artikel" to `/knowledge/{id}` with
   `returnUrl` back to the step. The sheets of a recipe's techniques are rendered into the
   cooking page itself (a recipe has a handful, usually none to three), so they work
   offline wherever the cooking page does and the timers keep running. The same technique
   on several steps shares one sheet. Voice ([features/voice-in-cooking-mode.md](voice-in-cooking-mode.md)) gets no command for it in this
   stage.
5. **No how-to on the recipe page.** The recipe page shows steps whole for reading and
   planning; the how-to is help for the moment of cooking. Help lists the how-tos in the
   existing "Hintergründe" section as a second group "Küchentechniken", so they can be
   read before cooking; course paths (39) can list them like articles.

## Consequences
- One new ingest module, one vocabulary file and one nullable column on two tables
  (contract change, skill `change-schema`; C# reads `techniques_json` into the recipe and
  variant models as `IReadOnlyList<StepTechnique>`, `NULL` = empty). The runtime only maps
  stored ids to embedded files: no knowledge base lookup, no network (ADR 0001).
- The article parser learns `kind` and empty `sources`; the article page and help list
  learn one group. `ArticleTopics` stays unchanged (technique topics come from the stored
  tags, not from flags).
- Every vocabulary change re-tags all recipes on the next start (cheap: keyword matching,
  no network).
- Edited recipes (own edits, ADR 0011 drafts) are tagged when they are written, like their
  flags; until then the fallback in decision 2 keeps the display safe.
- Three languages per how-to is real translation work, so the first stage ships few how-tos
  (the most common techniques), and the vocabulary grows with them.

## Rejected alternatives
- **Matching at display time like `StepTimers`:** a curated vocabulary in three languages
  is a knowledge lookup at runtime, cannot use an LLM for borderline words later, and would
  be repeated on every page view. [features/cooking-mode.md](cooking-mode.md) already named the ingest as the place once
  matching needs knowledge.
- **Tagging each translation separately:** three vocabularies to curate and keep in step;
  the step index already lines up, and the German source is what the ingest knows best.
- **A second content type next to the articles** (`Techniques/*.md`): a parallel parser,
  catalog, page and help list for the same kind of reviewed, translated prose (developer.md
  4b, question 2).
- **Navigating to `/knowledge/{id}` from the step:** leaves the cooking mode mid-step; the page
  stays one tap further for the full text.
- **Videos or animations:** no hosting of media (big-directions.md); step media is wish 41
  and links to the source.
- **A how-to on every keyword everywhere** (recipe page, shopping list): noise where nobody
  is cooking.
