# Technique how-tos in the cooking mode: design (wish 34a)

Status: done (docs only) · 2026-12-08 · origin: automatic (developer agent), wish 34a
(`techniques-design`), direction 34 of [big-directions.md](big-directions.md#34-technique-how-tos-in-the-cooking-mode).
Decision: [ADR 0054](../adr/0054-technique-how-tos-as-tagged-steps.md).
Mock-up: [`docs/design/mockups/techniques.js`](../design/mockups/techniques.js).

## Problem and benefit
Recipes say "unterheben", "anschwitzen", "blind backen" or "pochieren" and assume the reader
knows how. Cooking around an intolerance means cooking more from scratch (no stock cubes,
no ready-made sauces, substitutes that behave differently), so people meet these words more
often and at the worst moment: mid-step, hands busy, a timer running. A short how-to on the
step's screen answers "how exactly?" without leaving the cooking mode.

## Alternatives considered
- **Match techniques at display time** like the timers: rejected, a curated vocabulary is
  knowledge and belongs in the ingest (ADR 0021, "Consequences"; ADR 0001).
- **A separate content type** for how-tos: rejected, knowledge articles (ADR 0041) already
  are reviewed, translated prose with a page and a help list.
- **Open the article page from the step:** rejected, it leaves the cooking mode mid-step.
- **LLM tagging from the start:** postponed; keywords first, an LLM fallback only if a
  sample shows real misses (ADR 0054, decision 1).
Details in ADR 0054, "Rejected alternatives".

## Fit (developer.md 4b)
1. **Flow and navigation:** the how-to lives on the step screen of the cooking mode, as one
   quiet row under the step text, opening a bottom sheet. Help lists all how-tos as a second
   group "Küchentechniken" in the existing "Hintergründe" section. No new page, tab, header
   button or settings section; the article page `/wissen/{id}` already exists.
2. **Concepts:** a how-to is a knowledge article of kind `technique` (same folder, parser,
   renderer, review rules, page, help list). The technique tag is a property of the recipe
   line's step, like the structural role and the cooking context belong to the recipe line
   (`cooking_context.py`); it never touches the rating.
3. **Design system:** reuses the bottom sheet (`[popover].sheet`), `row--compact` rows and
   the help section. New: the "So geht's" row on a step (`.howto-link`, a pill button with
   the book icon, 44 px high), added to `docs/design/README.md` and `/design` in 34b next to
   the timer chip, so step media (41) and later step helpers reuse the slot.
4. **Code architecture:** tagging is a pure ingest module next to `cooking_context.py`,
   stored as a nullable column (`techniques_json`) on `recipes` and `recipe_variants`; the
   runtime maps stored ids to embedded article files. Fits ADR 0001, 0021, 0034 and 0041
   without bending them; ADR 0054 records the two additions to ADR 0041 (`kind`, sources
   only for knowledge).

## Design
- **Ingest (Python):** `techniques.py` (pure: `tag(steps) -> list[{step, at, id}]`),
  vocabulary `techniques.json` (`id`, `patterns` as German regexes on word boundaries,
  `unless` patterns that rule a match out), called from the pipeline after parsing, from
  `rerate` (rules stamp hashes the json) and from `write_variant.py`. Schema: nullable
  `techniques_json` on `recipes` and `recipe_variants` (skill `change-schema`).
- **Data (C#):** `StepTechnique(int Step, int At, string Id)`; `Recipe.Techniques` and the
  variant's `Techniques` read from the column, `NULL` = empty list.
- **Runtime (Web):** pure `StepHowTos.For(techniques, step, parts, isGerman)` returns the
  technique ids per screen (ADR 0054, decision 2); `CookingMode.razor` gets one component
  `<CookHowTos>` for the row and one `<HowToSheets>` that renders the sheets of the recipe's
  techniques once. `ArticleFile` learns `kind` and empty `sources`; `HelpArticles` groups
  by kind.
- **First how-tos (34b):** the techniques the demo and a sample of stored recipes use most;
  a starting list for the vocabulary: anschwitzen (sweat), unterheben (fold in), blind
  backen (blind-bake), pochieren (poach), ablöschen (deglaze), blanchieren und abschrecken
  (blanch), Eischnee schlagen (whip egg whites), al dente (cook pasta al dente). 34b checks
  the list against the stored recipes before writing texts.

## UI (mock-up, German draft wording)
- Step screen: under the step text a pill with the book icon, "So geht's: **Anschwitzen**"; several
  techniques on one screen stack (at most three).
- Sheet: title = technique, one sentence what it is, three to five numbered steps, an
  optional quiet tip, link "Ganzer Artikel". "Fertig" closes it; the timer row stays.
- Help: "Hintergründe" keeps its list, then a small group label "Küchentechniken" with the
  how-tos (title and reading time).
Screenshots of the mock-up (light and dark, step, sheet, help) are in the PR.

## Architecture
- Ingest: tagging (keywords, later maybe LLM), stored once per row and variant.
- Runtime: stored ids → embedded files, placement by offset or first part. No knowledge
  base lookup, no network, no LLM (ADR 0001). The verdict and `FlaggedIngredient` are not
  touched.
- Contract change: one nullable column on two tables; `docs/architecture.md` gets the
  column in the data contract section in 34b.

## Test strategy (for 34b)
- Python: `techniques.py` per technique (hit, `unless` miss, word boundary, offsets, at most
  three per step, one per technique and step), golden test on the demo recipes,
  `rules_stamp` changes when the vocabulary changes.
- C#: `StepHowTos.For` (German offset in part 2, translated text → first part, offset no
  longer matching → first part, unknown id → nothing), reading `NULL` and `[]`, article
  parser with `kind: technique` and empty sources, every vocabulary id that has an article
  file is a valid topic.
- E2E (phone profile): tap "So geht's" on a cooking step, the sheet opens, "Fertig" closes
  it, the step and a running timer are still there; sheet listed in `sheets.spec.ts`.

## Risks
- Wrong tags show a how-to that does not fit: precision-first vocabulary, `unless` words,
  golden test.
- Article texts in three languages slow down new how-tos: the vocabulary may know more
  techniques than there are texts (a tag without an article shows nothing).
- Offsets drift when a recipe is edited before re-tagging: fallback to the first part.

## Acceptance criteria
- ADR 0054 merged; plan and mock-up in the repo; big-directions.md records the decision.
- 34b can be built from this plan without new design questions.

## Out of scope
- Code (34b), LLM tagging, voice commands for how-tos, videos or animations, how-tos on the
  recipe page.
