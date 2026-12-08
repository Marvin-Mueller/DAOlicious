# Implementation plan — DAOlicious iteration 1

> Status: draft | Branch: `feat/domain-core` | Date: 2026-06-10
> Scope: entire project, steps 1–6 from BRIEF §6. Ground principle: **ingest expensive/offline, runtime cheap/read-only** (CLAUDE.md, non-negotiable).

## 0. Architecture overview

Two strands, one data boundary (SQLite):

```
[Python ingest]  --writes-->  recipes.db (SQLite)  <--reads only--  [C# domain + web]
   expensive/offline            data boundary                         cheap/read-only/deterministic
```

- **Python (ingest):** PDF→SIGHI cache (one-off, LLM), Chefkoch scraping, ingredient parsing, structural-role heuristic (+LLM only for edge cases), scoring → writes enriched recipes to SQLite.
- **C# (domain + runtime):** pure assessment logic (records, no I/O), knowledge base repositories, `IRecipeQuery` as the entire runtime path, Blazor web app. Only reads SQLite.

Important consequence of the cut: **scoring lives in C# as a pure function** (`RecipeScorer`), but is **called by the Python ingest** — not at runtime. Two options for that (see §7, assumption A1): the scorer as a CLI tool that Python calls per recipe, OR re-implementing scoring in Python. **Recommendation: C# scorer CLI** (`Ingest.Cli`), so the core traffic-light rule exists exactly once and is tested exactly once.

## 1. Solution layout

```
DAOlicious/
  DAOlicious.sln
  src/
    DAOlicious.Domain/            # pure domain: records, Verdict, RecipeScorer (no I/O)
    DAOlicious.Knowledge/         # knowledge base repos: reads SIGHI cache + substitutions, implements lookup interfaces
    DAOlicious.Data/              # SQLite access (Microsoft.Data.Sqlite), IRecipeQuery impl, DB schema
    DAOlicious.Ingest.Cli/        # C# CLI: takes parsed recipes (JSON via stdin), calls RecipeScorer, returns the assessment
    DAOlicious.Web/               # Blazor (SSR) runtime UI, depends only on DAOlicious.Data
  tests/
    DAOlicious.Domain.Tests/      # xUnit: core traffic-light rule (shakshuka etc.)
    DAOlicious.Knowledge.Tests/   # xUnit: SIGHI mapping, lookup
    DAOlicious.Data.Tests/        # xUnit: data boundary (read round trip against a test DB)
  ingest/                         # Python strand
    daolicious_ingest/
      sighi_extract.py            # PDF -> JSON cache (one-off, LLM)
      scrape_chefkoch.py          # recipe-scrapers, JSON-LD preferred
      parse_ingredients.py        # amount/unit/name parsing
      structural_role.py          # heuristic + LLM edge case
      score_bridge.py             # calls DAOlicious.Ingest.Cli
      write_db.py                 # writes SQLite
      pipeline.py                 # orchestration
    tests/                        # pytest
    pyproject.toml
  data/                           # gitignored sources + caches (PDF, sighi-cache.json, recipes.db)
  docs/
    archive/iteration-1.md
  .gitignore
```

**Rationale / assumptions:**
- **Namespaces:** `DAOlicious.<Layer>`. Solution name `DAOlicious`.
- **Test framework xUnit** (A2): de facto standard in the .NET 10 ecosystem, clean `[Theory]`/`[InlineData]` for the traffic-light table, good tooling integration. The alternatives NUnit/MSTest bring no advantage here.
- **SQLite access: `Microsoft.Data.Sqlite` (raw, no EF Core)** (A3): the runtime is purely read-only over a few precomputed fields (`Verdict`, `HasUnfixableCore`) plus a JSON column for the flag breakdown. EF Core would be overhead (migrations, change tracking) without benefit, since Python owns writing and the schema. Raw SQL keeps the runtime path cheap and deterministic.
- **Blazor variant: Blazor Web App with static SSR** (.NET 10) (A4): the UI is a filter/list view plus a detail view with a "why yellow?" expander. Static SSR renders server-side, needs no SignalR connection, no WASM download — the fastest, cheapest, most deterministic runtime. Interactivity (show/hide red, axis filters) via query string/form post or selectively `InteractiveServer` only for the toggle component, if needed. Fits the "tool character".

## 2. Domain model (`DAOlicious.Domain`)

The two independent axes are kept separate at the type level (CLAUDE.md §central rule):
- **Intrinsic load** → belongs to `Ingredient`/`IntoleranceProfile` (knowledge base).
- **Structural role** → belongs to `RecipeIngredient` (recipe line).

### Enums / value objects
```csharp
public enum Verdict { Green, Yellow, Red }

public enum StructuralRole { Garnish, Supporting, Defining }   // garnish … load-bearing
public enum SubstitutionQuality { Equivalent, Acceptable, Noticeable }
public enum CookingContext { Any, Searing, Baking, RawTopping, Sauce, ... }   // extensible; start: Any + a few

// Histamine: categorical from SIGHI, NOT numeric 0–3 (see PDF)
public enum ToleranceClass { Avoid, Uncertain, WellTolerated }   // avoid / uncertain / well tolerated

public enum LactoseLoad { None, Low, High }   // nearly binary; Low for residual lactose in cream/hard cheese
```

### IntoleranceProfile (intrinsic load, categorical per the PDF)
Maps the PDF structure 1:1 — three tolerance classes per category + mechanism flags from page 4 + freshness criterion:
```csharp
public sealed record HistamineProfile(
    ToleranceClass Class,                 // from the column avoid/uncertain/well tolerated (pages 1–3)
    HistamineMechanisms Mechanisms,       // flags from page 4
    bool FreshnessDependent);             // "depending on ripeness/freshness" (e.g. fish, meat)

[Flags]
public enum HistamineMechanisms {
    None = 0,
    HighHistamineContent = 1,   // page 4: histamine-containing foods
    OtherBiogenicAmines  = 2,   // page 4: other biogenic amines
    HistamineLiberator   = 4,   // page 4: histamine liberators
    DaoInhibitor         = 8,   // page 4: diamine oxidase inhibitors
    GutPermeability      = 16   // page 4: increased gut permeability
}

public sealed record LactoseProfile(LactoseLoad Load);

public sealed record IntoleranceProfile(HistamineProfile Histamine, LactoseProfile Lactose);

public sealed record Ingredient(
    string CanonicalName,
    string DisplayName,
    IntoleranceProfile Profile,
    SighiCategory Category);              // meat/fish/milk/vegetables/… (PDF rows)
```

### Recipe side
```csharp
public sealed record RecipeIngredient(
    string RawText, string CanonicalName,
    Quantity? Amount, StructuralRole Role);   // Role is the structural axis, determined at ingest

public sealed record FlaggedIngredient(        // transparency anchor, "why yellow/red?"
    string DisplayName,
    StructuralRole Role,
    ToleranceClass HistamineClass,
    HistamineMechanisms Mechanisms,
    bool FreshnessDependent,
    LactoseLoad Lactose,
    Substitution? SuggestedSubstitution);      // null = not replaceable

public sealed record RecipeAssessment(
    Verdict Verdict,
    bool HasUnfixableCore,                      // load-bearing + problematic + not replaceable
    IReadOnlyList<FlaggedIngredient> Flags);    // complete reasoning, never optimize away

public sealed record Recipe(
    string Id, string Title, string SourceUrl,
    IReadOnlyList<RecipeIngredient> Ingredients,
    RecipeAssessment Assessment);               // embedded (BRIEF §5: OK for 2 fixed users)
```

### Deriving the verdict (`RecipeScorer`, pure function)
- Input: `Recipe` ingredients, `IntoleranceSettings` (which intolerances are active, freshness assumption), `IIntoleranceProfileLookup` (= `LookupProfile`/`DisplayName`), `ISubstitutionLookup`.
- Per ingredient: look up the profile → determine the load (histamine class `Avoid`/`Uncertain` relevant; lactose `High`/`Low`). For `FreshnessDependent` the freshness assumption from the settings applies (default: fresh → milder rating; the transparency flag stays).
- Look up the substitution with the cooking context of the recipe line (`RecipeIngredient.Context`). *Addendum:* the context is now determined in the Python ingest (`cooking_context.py`: a hint in the ingredient line such as „zum Anbraten“ ("for frying"), otherwise keywords in the instruction steps; a tie → `Any`) and passed to the C# CLI as the optional field `context`.
- Verdict logic (see §3 acceptance criteria).
- **No I/O, no LLM** — lookups are interfaces, mocked in tests, wired to the knowledge base in the ingest.

## 3. Core traffic-light rule — acceptance criteria

Combine two axes per problematic ingredient:

| # | Load (histamine/lactose) | Structural role | Replaceable? | Expectation |
|---|---|---|---|---|
| 1 | none relevant | – | – | **Green** (recipe) |
| 2 | high (e.g. crème fraîche, lactose High) | Garnish/Supporting | yes (Equivalent/Acceptable) | **Yellow**, flag with substitution |
| 3 | high + **load-bearing** (tomato in shakshuka) | Defining | **no** | **Red**, `HasUnfixableCore = true` |
| 4 | high + load-bearing | Defining | yes | **Yellow** (load-bearing, but rescuable) |
| 5 | high | Supporting | no, but can be left out/garnish-like | **Yellow** (leaving out is marked) |
| 6 | several yellow ingredients | mixed | all replaceable | **Yellow** |
| 7 | one red ingredient + several green | – | – | **Red** dominates |

The rule in words (CLAUDE.md): *high score + replaceable = Yellow. High score + load-bearing + not replaceable = Red.* `HasUnfixableCore` is true exactly when at least one `Defining` ingredient is problematic and has no usable substitution. The verdict is the maximum over all ingredient verdicts (Red > Yellow > Green).

**Tests (`DAOlicious.Domain.Tests`):** xUnit `[Theory]` with the table above as `[InlineData]`/`MemberData`. The shakshuka case explicitly as a named test. Every row checks `Verdict` **and** `HasUnfixableCore` **and** that `Flags` carries the reasoning (transparency).

## 4. Knowledge base layer (`DAOlicious.Knowledge`)

- **SIGHI cache → IntoleranceProfile mapping:** reads the `sighi-cache.json` produced by the Python ingest (gitignored). Mapping table:
  - Column "Zu meiden" (avoid) → `ToleranceClass.Avoid`; "Unsicher" (uncertain) → `Uncertain`; "Gut verträglich" (well tolerated) → `WellTolerated`.
  - Mechanism lists on page 4 → `HistamineMechanisms` flags (histamine content / biogenic amines / liberators / DAO inhibitors / gut permeability).
  - Freshness markers (PDF: "depending on ripeness", "absolutely freshly caught", the general freshness rule) → `FreshnessDependent = true` for meat/fish and overripe fruit.
- **The repository implements the open spots** of `RecipeScorer`: `IIntoleranceProfileLookup.LookupProfile(canonicalName)` and `DisplayName(canonicalName)` (BRIEF §3 — so far `NotImplementedException`). Normalization of ingredient names (lowercase, synonyms: "Rahm"="Sahne" (cream), "Crème fraîche", "Mozzarella"→fresh cheese group).
- **Lactose (nearly binary):** small curated table from the PDF row "dairy products": hard cheese/butter → `Low`, fresh milk/cream/fresh cheese → `High`, lactose-free/plant-based → `None`. No LLM needed.
- **Tests:** mapping of known PDF entries (tomato→Avoid+Liberator+HighContent; pollock→WellTolerated+FreshnessDependent; salami→Avoid; young Gouda→WellTolerated/lactose low).

## 5. Substitution knowledge base (`DAOlicious.Knowledge`)

- `Substitution(string FromCanonical, string ToDisplay, CookingContext Context, SubstitutionQuality Quality, string Note)`.
- `ISubstitutionLookup.Find(canonicalName, CookingContext)` → best matching substitution (context match before `Any`, highest quality first), or null.
- **Curated starter set** (JSON, versioned — our own work, no SIGHI license):
  - Crème fraîche / cream → coconut milk (Sauce, Acceptable) / lactose-free cream (Equivalent).
  - Butter for frying → vegetable oil (Searing, Equivalent); butter in buttercream → (no Equivalent, Noticeable) — illustrates context dependency (BRIEF §2).
  - Red wine → grape juice + a dash of vinegar (Sauce, **Noticeable**, marked).
  - Vinegar/balsamic → (context-dependent, often Noticeable or none).
  - Mozzarella/fresh cheese → lactose-free variant (Equivalent).
  - Tomato → **deliberately NO** usable substitution in the Defining role → produces Red (shakshuka).
- **Tests:** context resolution (butter Searing vs. Baking), quality grade passed through correctly, "no substitution" → null.

## 6. Ingest pipeline (`ingest/`, Python 3.14)

Order per recipe; everything expensive happens here:
1. **`sighi_extract.py` (one-off, LLM):** PDF (4 pages) → structured `sighi-cache.json`: per food `{name, category, class, mechanisms[], freshness_dependent}`. The LLM extracts the categorical table + mechanism lists from page 4. Result cached, only regenerated when the PDF hash changes. **Gitignored.**
2. **`scrape_chefkoch.py`:** `recipe-scrapers`, **schema.org/Recipe JSON-LD preferred** over HTML. Check robots.txt, rate limit (e.g. ≥2s between requests), user agent with tool character. Only Chefkoch in iteration 1.
3. **`parse_ingredients.py`:** raw line → (amount, unit, canonical name). Synonym normalization shared with the C# knowledge convention.
4. **`structural_role.py`:** heuristic first (BRIEF §3) — position in the ingredient list, amount/share, occurrence in the title, share of steps that mention the ingredient → `Garnish`/`Supporting`/`Defining`. **LLM only for proven edge cases**, result cached. With a few hundred recipes, hand annotation is allowed.
5. **`score_bridge.py`:** calls `DAOlicious.Ingest.Cli` (recipe JSON in → `RecipeAssessment` JSON out). That way the traffic-light logic exists only in C#.
6. **`write_db.py`:** writes to SQLite (schema §6.1).

### 6.1 Data boundary — SQLite schema (Python writes, C# reads)
```sql
CREATE TABLE recipes (
  id TEXT PRIMARY KEY,
  title TEXT NOT NULL,
  source_url TEXT NOT NULL,
  verdict INTEGER NOT NULL,        -- 0 Green / 1 Yellow / 2 Red (precomputed)
  has_unfixable_core INTEGER NOT NULL,
  ingredients_json TEXT NOT NULL,  -- RecipeIngredient[] incl. StructuralRole
  flags_json TEXT NOT NULL,        -- FlaggedIngredient[] = "why yellow?" breakdown
  ingested_at TEXT NOT NULL
);
CREATE INDEX ix_recipes_verdict ON recipes(verdict);
```
The runtime filters on `verdict`/`has_unfixable_core` (indexed) — no scoring, no network, deterministic.

### Python tests (pytest)
- Ingredient parsing (amounts/units/synonyms).
- Structural-role heuristic against annotated fixtures (incl. tomato in shakshuka → Defining).
- SIGHI extraction against expected cache entries (test the LLM step with mocked/recorded output, not live).

## 7. Runtime path (`DAOlicious.Data` + `DAOlicious.Web`)

- **`IRecipeQuery`** (entire runtime path, BRIEF §5): `IReadOnlyList<Recipe> Query(RecipeFilter)` — filter on `Verdict`, `HasUnfixableCore` (red can be hidden), optional axis filters. Implemented with `Microsoft.Data.Sqlite`, deserializes JSON columns into domain records. Read-only.
- **Blazor Web App (static SSR):** list view (green/yellow, red hidden by default with a toggle), detail page with the `FlaggedIngredient` breakdown ("why yellow?": ingredient, role, mechanism flags, freshness note, suggested substitution + quality grade). Disclaimer banner (CLAUDE.md: no medical promise).
- **Integration test (`DAOlicious.Data.Tests`):** test DB with fixtures → `IRecipeQuery` returns correct filtering and complete flags (round trip across the data boundary).

## 8. .gitignore

```
# .NET
bin/
obj/
*.user
# OS
.DS_Store
# License / private data (SIGHI not public domain — CLAUDE.md)
*.local.*
data/sighi-merkblatt.local.pdf
data/sighi-cache.json
data/*.db
data/recipes.db
# Python
__pycache__/
.venv/
*.pyc
```

## 9. Phase breakdown (order, dependencies, parallelism)

- **P0 — Bootstrap (sequential, first):** solution + projects + `.gitignore`. Blocks everything.
- **P1 — Domain (sequential after P0, core):** records, enums, `RecipeScorer` with mocked lookups + traffic-light tests (§2, §3). The heart; tested early and well.
- **P2 — SIGHI knowledge base (can run in parallel with P3, depends on P1 interfaces):** mapping + `IIntoleranceProfileLookup` + lactose. Needs `sighi-cache.json` from P4a; until then develop against a hand-maintained fixture.
- **P3 — Substitutions (parallel with P2):** starter set + `ISubstitutionLookup` + tests. Depends only on P1 types.
- **P4a — SIGHI extraction in Python (parallel with P1/P2/P3):** PDF → cache. Depends only on the PDF.
- **P4b — Scraping/parsing/roles in Python (parallel with P1–P3):** Chefkoch + parsing + heuristic. Independent.
- **P5 — Ingest bridge + DB schema (sequential after P1, P2, P3, P4b):** `Ingest.Cli` + `score_bridge` + `write_db`. Connects both strands.
- **P6 — Runtime (sequential after P5):** `IRecipeQuery` + Blazor web + integration test.

**Parallelizable:** P2 ∥ P3 ∥ P4a ∥ P4b after P1. **Strictly sequential:** P0 → P1 → {P2,P3} → P5 → P6; P4b → P5; P4a → P2(final).

Each phase can be split into small reviewable PRs on `feat/domain-core` (or derived feature branches); P1 and the traffic-light tests should be a separate, easily reviewable PR.

## 10. Open points / assumptions

**Chosen defaults (assumptions, not blocking):**
- A1: Scoring logic only in C#, Python calls `Ingest.Cli` (instead of duplicating scoring in Python).
- A2: Test framework xUnit (C#), pytest (Python).
- A3: SQLite access via `Microsoft.Data.Sqlite` (no EF Core).
- A4: Blazor Web App with static SSR (.NET 10), interactivity only selectively.
- A5: Histamine model categorical (`ToleranceClass` + `HistamineMechanisms` flags + `FreshnessDependent`) per the PDF — **not** numeric 0–3.
- A6: `CookingContext` starts with `Any` + a few values; `ContextFrom` initially returned `Any` (BRIEF §3); since replaced by context detection in the ingest.
- A7: `RecipeAssessment` stays embedded in `Recipe` (2 fixed users, BRIEF §5) — keep the cut for later per-user assessment in mind.

**Still to be decided/provided by the user:**
- LLM provider/model + access for the one-off SIGHI extraction and role edge cases (ingest).
- `IntoleranceSettings` defaults of the two users (which axes active, freshness assumption).
- Scope of the substitution starter set (which ingredients to curate first).
- Confirmation of Chefkoch robots.txt/ToS compliance and the desired rate limit.
- How many recipes to scrape initially (determines whether roles are annotated by hand).

## 11. Split (step 1) — core P0+P1

Sequential (P0 → P1), small and reviewable. User approval: 2026-06-10.

- **2a — P0 bootstrap (Sonnet):** `DAOlicious.sln` + projects `src/DAOlicious.{Domain,Knowledge,Data,Ingest.Cli,Web}` + test projects `tests/DAOlicious.{Domain,Knowledge,Data}.Tests` + project references. Build green. Pure scaffolding → **deliberate TDD deviation (approved by the user)**: no real unit tests in this subtask.
- **2b — P1 domain + traffic light (Sonnet, TDD):** records/enums (§2), `RecipeScorer` with mocked lookup interfaces, xUnit `[Theory]` table of the traffic-light rule (§3) incl. the shakshuka case. Depends on 2a.

Confirmed decisions since §10:
- The SIGHI cache `data/sighi-cache.json` is **committed** (not gitignored); the PDF stays out. Clarify the license again before a public release.
- Build order: core first (P0+P1), then a gate, then P2–P6.
- `IntoleranceSettings` default: histamine + lactose active, freshness assumption = "fresh".

## Critical Files for Implementation
- `src/DAOlicious.Domain/RecipeScorer.cs` (core traffic-light rule, pure function)
- `src/DAOlicious.Knowledge/SighiProfileRepository.cs` (SIGHI mapping, fulfills LookupProfile/DisplayName)
- `ingest/daolicious_ingest/sighi_extract.py` (one-off PDF→cache extraction)
- `ingest/daolicious_ingest/write_db.py` + SQLite schema (data boundary)
- `src/DAOlicious.Data/RecipeQuery.cs` (IRecipeQuery, entire runtime path)
