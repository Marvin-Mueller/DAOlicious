# Cooking course paths: the first path (wish 39b)

Status: built · 2026-12-08 · origin: automatic (developer agent, wish 39b)
Design: [auto-2026-12-08-course-paths-design.md](auto-2026-12-08-course-paths-design.md),
[ADR 0058](../adr/0058-cooking-course-paths-as-content-files-progress-from-answers.md)
(amended by this stage, see "Deviations").

## Problem and benefit
Someone starting a low-histamine diet gets a traffic light per recipe but no starting order.
A short path of articles and kinds of dishes from the household's own recipes gives a calm
start; its progress grows from the "How was it?" answers people give anyway.

## Alternatives considered
As in the design (own recipe collection, fixed demo recipes, a progress store, badges, a
tab or home card: all rejected there). New here:
- **A YAML list for the steps:** the shared front-matter reader (`SectionedFile`) knows only
  `key: value` lines; a second parser for one list is not worth it. Steps are numbered keys
  (`step1: read: dao`).
- **Matching `fresh` on the stored freshness flag:** the list query carries no flags, and a
  per-recipe detail read for every recipe would be slow. The stored traits (fish, seafood,
  meat) say the same for the dishes this step is about and are already on the list row.

## Fit (developer.md 4b)
- **Flow and navigation:** a third group "Kochkurse" in help's "Hintergründe" after
  "Küchentechniken"; the page lives under `/wissen/kurs/{id}` next to the articles; one quiet
  link on the diary's active elimination phase card when the path names that diet. No tab,
  header button or setting.
- **Concepts:** reuses articles, "Today for" and its verdict, the recipe categories (the
  household's own choice first), the stored traits and main ingredients, and the "How was
  it?" answers. No new store; "Kochkurs" is the only new word.
- **Design system:** help rows, the article page layout, `RecipeRow`, `Notice`. New pattern
  `.steps-list` with `.path-progress`, documented in `docs/design/README.md` ("Step list").
- **Code architecture:** content and parsing in `Web/Articles/` (`CoursePath`,
  `CoursePathFile`, `CoursePathCatalog`, `CourseProgress`, all pure except the embedded read);
  the page reads through `IRecipeQuery` and `RecipeExtrasStore` like the list (ADR 0004).
  Nothing in Domain, Data, ingest or the DB contract changes.

## Design
- `Articles/Paths/histamine-basics.md`: `for: Histamine`, five steps: read `dao`, cook
  `green category:hauptgericht`, read `fresh-and-leftovers`, cook `green fresh`, cook `yellow`;
  de, en, es (Swiss variants from German with ss).
- Vocabulary of `cook:` in this stage: `green`, `yellow` (verdict for "Today for"),
  `category:<key>`, `main:<canonical name>`, `fresh` (fish, seafood or meat in the stored
  traits). Unknown words fail the parser and so CI.
- Page: back link, title, intro, one line "Lena: 1 von 3 gekocht" per person of "Today for",
  the numbered steps (why line, then the article row or up to three recipe rows, Green
  first, or the notice "Noch kein passendes Rezept" with a link to the import), per person
  the latest answer on a dish of the step ("gekocht am 3. Dezember" or "nicht vertragen" in
  the warning colour), how a step counts, disclaimer, review month.
- Help: group, rows with "5 Schritte", question "Was sind Kochkurse?".

## Architecture
Runtime only, read-only, deterministic, no LLM, no network, no knowledge-base lookup:
matching reads stored list fields and the runtime verdict (ADR 0001). Content embedded like
the articles (logical names `DAOlicious.Web.CoursePaths.*`, so the article catalog does not
pick them up).

## Deviations from ADR 0058 (amended there)
- Step syntax `stepN: read: <id>` / `stepN: cook: <words>` instead of a YAML list.
- `fresh` reads the stored traits, not the freshness flag.
- The verdict is the one for the whole "Today for" party (the list's own verdict), and a
  person's progress counts their answers on recipes that match for that party. One query,
  the same rows the list shows.
- `technique:`, `lactose` and `trait:` are not in the vocabulary yet: the list row carries
  neither technique tags nor the substitute axis; the first path does not need them. A later
  path that needs them adds the field to the list row first.

## Test strategy
- `CoursePathTests`: shipped path parses with its articles and within the word limits;
  parser rejects unknown words, diets, ids and missing why lines; a read step without its
  article fails; Swiss text without ß; matching per word incl. own categories; recipes Green
  first, at most three, deleted ones out; latest answer per person; done count.
- `CoursePathPageTests`: page with steps, article link, a matching recipe and the notice;
  unknown id; help group.
- E2E `course-paths.spec.ts` (phone): help → path, a cook step lists a demo recipe, no
  horizontal scroll, no console error.

## Risks
- Thin households: empty steps say so and link the import.
- Medical reading: the intro says it is a cooking course, not a diet plan; disclaimer on the
  page; why lines only restate the linked articles.

## Acceptance criteria
- Help lists the path under "Kochkurse"; the page shows the steps in order with the why
  lines, the articles and the household's matching recipes.
- An answer on a matching recipe shows on the step and in the count; removing it removes it.
- No new store, no badges.

## Out of scope
Further paths (FODMAP, techniques), `technique:`/axis words, reminders.
