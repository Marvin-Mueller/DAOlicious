# BRIEF.md — Project briefing

> **Archived (2026-12-07).** One-off bootstrapping document, kept for the *why* behind
> the first domain sketch. Code comments still cite it as "BRIEF §n". The stable rules
> live in `CLAUDE.md`, the current structure in `docs/architecture.md` and `docs/adr/`.

---

## 1. Goal

Assess and filter recipes from common portals so that dishes tolerable with
**histamine** and **lactose intolerance** become visible — including those that
become tolerable through **simple, labeled substitutions**.

**Main purpose: filtering.** Substitutions matter, but are secondary, and must
be marked as such (the user should know *that* something is replaced and *what*).

Recipes that are hard or impossible to rescue (load-bearing problematic
ingredient) should **be hideable** instead of floating along as useless noise.

## 2. The central design decisions (and why)

### Two independent axes
An ingredient has (a) an **intrinsic load** (histamine/lactose) and (b) a
**structural role** in *this* recipe (garnish … load-bearing). These are
independent. Crème fraîche in a soup: high lactose, but trivially replaceable →
the recipe stays. Tomato in shakshuka: high histamine *and* load-bearing → out.

### Histamine is graded, not binary
SIGHI rates 0–3, and several mechanisms overlap (histamine content, other
biogenic amines, liberators, DAO inhibitors). Some ingredients are only
problematic depending on **ripeness/freshness** (fresh vs. aged fish) — the
model has a freshness flag for that, which gives transparency in the UI.
Lactose, by contrast, is nearly binary and easy to substitute.

### Substitutions are an entity of their own, not a flag
"Replace A with B, in context C, with this degree of compromise." Context
matters: butter for frying is uncritical for lactose, butter in buttercream is
not. Quality grades: Equivalent / Acceptable / Noticeable (red wine → grape
juice + vinegar is noticeable and should be marked). This curated substitution
knowledge base is the real asset of the project — practically nothing like it
exists for histamine.

### Ingest/runtime separation
See `CLAUDE.md`. Made visible in the model: everything expensive
(`RecipeAssessment`, `FlaggedIngredient`, `StructuralRole`) is written once at
ingest and only read at runtime. `IRecipeQuery` is the entire runtime path — a
filter, no scoring.

### Transparency as a first-class concern
`FlaggedIngredient` carries the reasoning for each verdict (which ingredient,
which role, which substitution). That is both the "why yellow?" UI and the
liability anchor for a later public release.

## 3. Deliberately open spots

- `LookupProfile` / `DisplayName` in `RecipeScorer` are `NotImplementedException` —
  they come from a **knowledge base repository** whose shape depends on how
  SIGHI is read in. **This is the recommended first work step.**
- `ContextFrom(RecipeIngredient)` returns `CookingContext.Any` for now. Some
  optional cleverness could go here later (deriving the cooking context from the
  instructions). Don't optimize prematurely.
- Determining structural roles at ingest: purely heuristic at first (position in
  the ingredient list, amount, occurrence in the title, share of steps). LLM only
  for proven edge cases, once at ingest, result cached. With a few hundred
  recipes, feel free to annotate by hand at first.

## 4. Do I need LLMs at runtime? — No.

All the "intelligence" sits in the ingest pipeline and is optional/replaceable
by heuristics. The runtime is a fast, free DB application. LLM use scales with
the accuracy required when *building* the DB, not with usage.

## 5. Open architecture point for later (public release)

Currently `RecipeAssessment` is embedded in `Recipe` and therefore bound to
**one** `IntoleranceSettings`. Correct for two users with fixed intolerances.
As soon as users have **different** intolerances/thresholds, the verdict has to
move out of the recipe: persist the raw per-ingredient flags, compute the
`Verdict` per user settings at runtime (stays cheap — just a comparison over
pre-assessed ingredients, no scoring). Keep this cut in mind from the start.

**Implemented (Dec. 2026):** `RecipeScorer.CollectFlags` returns at ingest all
ingredients that could be problematic for *any* profile; `VerdictRule` derives
the traffic light and reasoning from them per `IntoleranceSettings` (or, for a
group: the strictest verdict). New thresholds: `AvoidUncertainHistamine`,
`AvoidLowLactose`.

## 6. Suggested order

1. Set up the solution structure (domain / ingest / tests separated).
2. **Knowledge base layer**: SIGHI → `Ingredient` + `IntoleranceProfile`,
   plus a repository that fulfills `LookupProfile`/`DisplayName`. Makes the
   vague spots concrete and is easy to test.
3. Wire `RecipeScorer` to the knowledge base, unit tests for the core
   traffic-light rule (Green/Yellow/Red, especially the shakshuka case).
4. Substitution knowledge base + `ISubstitutionLookup`.
5. Separately: scraping pipeline (Python, `recipe-scrapers`) → data boundary to
   the domain.
6. Runtime query + minimal UI.
