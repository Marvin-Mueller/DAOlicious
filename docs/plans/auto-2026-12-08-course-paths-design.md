# Cooking course paths (design, wish 39a)

Status: designed · 2026-12-08 · origin: automatic (developer agent, wish 39a)
Decision: [ADR 0058](../adr/0058-cooking-course-paths-as-content-files-progress-from-answers.md).
Mock-up: [`docs/design/mockups/course-paths.js`](../design/mockups/course-paths.js). Builds:
39b `course-paths` ([ideas.md](../automation/ideas.md); also needs 23b `articles-more` for
the articles the first path links).

## Problem and benefit
Someone new to a histamine-low or low-FODMAP diet gets a traffic light per recipe, but no
starting order: which dishes are safe first steps, what to learn about freshness, how a
substitute works in practice. The knowledge articles explain, the recipes exist, but nothing
ties them into "do this first, then this". A short path of five steps gives a calm start,
and its progress grows from answers the person gives anyway ("Vertragen?").

Benefit: onboarding for the core audience, the articles (23) and how-tos (34) get a reading
order, and the household's own recipes get a reason to be cooked and answered.

## Alternatives considered
- **Our own recipe collection for the paths:** writing, testing, translating and shipping
  recipes into every household; a separate effort if ever (ADR 0058).
- **Fixed demo recipes per step:** no household has them.
- **Stored progress with enrolment:** duplicates "Vertragen?" and drifts from it.
- **Gamification (badges, streaks, levels):** pressure around eating; rejected.
- **A tab or a home card:** paths are help content; one contextual link in the diary phase
  card is enough.

## Fit (developer.md 4b)
- **Flow and navigation:** help already lists "Hintergründe" and "Küchentechniken"; paths
  are a third group there. The path page joins the article pages under `/wissen/`. The one
  contextual entry sits on the elimination phase card in the diary, the moment a person
  starts a stricter diet. No new tab, header button or setting.
- **Concepts:** steps reuse knowledge articles and how-tos (ADR 0041, 0054), "Today for",
  the verdict per person, the stored tags, the technique tags and the "Vertragen?" answers.
  "Kochkurs" is the only new term (glossary row added; "gekocht" means an answer exists).
- **Design system:** help rows (`row--compact`), the article page layout, recipe rows from
  the list (`RecipeRow`), the verdict dot, `Notice` for "no matching recipe yet". New: a
  numbered step list (`.steps-list`: number, why line, content) that the article page family
  can reuse; added to `/design` by 39b.
- **Code architecture:** content and parsing stay in `Web/Articles/` (a `Paths/` subfolder,
  a `CoursePath` record, `CourseStep.Matches` pure); the page in `Components/Pages/`; data
  through `IRecipeQuery` and `RecipeExtrasStore` like the list (ADR 0004). Nothing in Domain,
  Data, ingest, the DB contract or the stores changes.

## Design

### Content file
`Articles/Paths/histamine-basics.md` (39b), front matter `id`, `for` (optional
`EliminationDiet` value), `reviewed`, `steps` (3 to 7 lines `read: <article id>` or
`cook: <criteria>`), then per language a title, a `short:` line, an intro of at most about
60 words and one numbered why line per step (at most about 40 words).

Vocabulary of `cook:` (space separated, all must hold): `green` | `yellow` (verdict for the
person; `yellow` = with a marked substitute), `category:<tag>`, `technique:<id>`, `fresh`,
`main:<canonical name>`, `lactose` | `trait:<FoodTraits value>` (only with `yellow`: the dish
has this load and it is solved by a substitute). Unknown words fail the CI test.

First path (39b, wording to be checked against the linked articles' sources):
1. `read: dao`: why histamine from food matters.
2. `cook: green category:hauptgericht`: a main dish that is Green for you as it is.
3. `read: fresh-and-leftovers`: fresh, frozen, leftovers.
4. `cook: green fresh`: fish or minced meat bought and cooked the same day.
5. `cook: yellow`: a dish with a marked substitute, to see how substitutes work.

### UI
- **Help:** group heading `Paths.Group` "Kochkurse" after "Küchentechniken"; row title
  and meta `Paths.Steps` "5 Schritte".
- **Path page `/wissen/kurs/{id}`:** title, intro, then the steps:
  - number and why line;
  - `read`: one row to the article (title, minutes);
  - why lines use the traffic light's own words ("passt", "Mit Anpassung"), never
    "grün"/"gelb" (the mock-up's first draft did; `green`/`yellow` stay only as file keys);
  - the step number circle aligns with the first line of the why text;
  - `cook`: up to three matching recipes of the household as list rows (Green first, then
    the list's default order), and per person of "Today for" one quiet line:
    "Lena: gekocht am 3. Dezember" (check icon), "Lena: nicht vertragen" (warning colour),
    or nothing; no matching recipe: `Notice` info "Noch kein passendes Rezept" with a link
    to the import;
  - at the top, per person: "Lena: 2 von 3 gekocht" (`cook` steps only).
  - the disclaimer line and the article sources as on article pages; back link.
- **Diary phase card:** one quiet link `Paths.ForPhase` "Kochkurs: {title}" when a path's
  `for` equals the active phase's diet.
- Texts in de, en, es, gsw-zh, gsw-be; help answer "Was sind Kochkurse?"; changelog with a
  spot on the help group.

### Logic
- `CoursePathCatalog` (embedded files, parsed once, like `ArticleCatalog`).
- `CourseStep.Matches(RecipeListItem recipe, Verdict forPerson, IReadOnlySet<string>
  techniques)`: pure, the techniques from the stored column (ADR 0054); `yellow` + axis
  checks the stored flags' substitute on that axis through the list's flag summary.
- Progress: for each person, `Tried` entries on matching recipes; latest answer per recipe.

## Architecture
- Runtime only, read-only towards the recipe DB, deterministic, no LLM, no network, no
  knowledge-base lookup (ADR 0001): matching reads stored fields and the runtime verdict.
- No new store, no contract change; content files embedded like articles and news (ADR
  0023, 0041).

## Test strategy
- Parser tests: every path parses, three languages, 3 to 7 steps, why lines per step and
  language, `read` ids exist, `cook` words in the vocabulary, length limits.
- `CourseStep.Matches` per word (verdict, category, technique, fresh, main, yellow + axis)
  and combinations; progress from `Tried` (yes, no, latest wins, other person's answer does
  not count).
- E2E (phone profile): help shows "Kochkurse", open the path, a `cook` step lists a demo
  recipe, answer "Vertragen? Ja" on it, back on the path the person shows "gekocht"; no
  horizontal scroll, no console error. Accessibility gate gets the path page.

## Risks
- **Thin households:** few recipes leave steps empty; the step says so and links the import.
- **Medical reading:** the why lines could sound like a treatment plan; ADR 0041 point 4
  applies (no dosing, no diagnosis, disclaimer on the page), and the intro says the path is a
  cooking guide, not a diet plan.
- **Matching `yellow` + axis needs the substitute's axis per flag:** the list's flag summary
  must carry it; if it does not, 39b reads the stored flags of the few candidate recipes,
  still without the knowledge base.

## Acceptance criteria
- Help lists the path under "Kochkurse"; the page shows the steps in order with the why
  lines, the articles and the household's matching recipes.
- After a person answers "Vertragen?" on a matching recipe, that step shows "gekocht" for
  them; deleting the answer removes it; other people are unaffected.
- No new store, no badges, no third-party recipe text in the content files.

## Out of scope
- A shipped recipe collection, paths written by households, sharing paths.
- Low-FODMAP and lactose paths (content PRs after 39b; the format supports them).
- Reminders to continue a path (wish 30 is opt-in reminders in general).

## Ideas for later
- `course-path-fodmap`: a low-FODMAP starter path linked from the FODMAP phase.
- `course-path-techniques`: a path through the kitchen how-tos (poach, sweat, al dente).
