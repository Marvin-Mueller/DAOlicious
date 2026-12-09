# Say what we do not know: unknown recipe lines

- Status: stages 1 and 1b built, 2026-12-09, automatic (core track, core source C4)
- Decision: [ADR 0070](../adr/0070-knowledge-gaps-as-flags.md)
- Extends: [ADR 0007](../adr/0007-diets-and-allergens.md) (traits), [ADR 0019](../adr/0019-re-rating-after-updates.md)
  (re-rating), [ADR 0032](../adr/0032-products-as-one-line-per-ingredient-recipes.md) (products are
  already "not sure" on unknown lines)

## Stages

| Stage | Slug | What | State |
|---|---|---|---|
| 0 | `unknown-lines-fit` | This plan and ADR 0070 | this PR |
| 1 | `unknown-lines` | Ingest marks gaps per line, flags version 7, the "why" panel names them, help text. **No verdict changes.** | this PR |
| 1b | `unknown-lines-coverage` | Coverage count in `ingest_meta`, shown by `/ops/status` (design step 5) | built (`coverage.py`, `KnowledgeCoverage`) |
| 2 | `unknown-lines-verdict` | A gap that counts for a person caps Green at Yellow with the step "Selbst prüfen", once the coverage gate below holds | open, after stage 1b and the gate |

## Problem

The scorer only flags what the knowledge base knows to be a problem
(`RecipeScorer.CollectFlags`: `LookupProfile(...) is null` means "no flag, green
contribution"). A line no list knows (a brand product, a rare spice, a line the parser read
badly) therefore counts as harmless, and nobody learns about it: not the person, who sees
Green, and not the knowledge-base work, which never sees which names are missing. Products
already do better: a scanned product with an unrecognised line is "not sure", never Green
(ADR 0032, `ProductAnswer`). Recipes should be as honest, without turning every recipe Yellow
because of a pepper the histamine list does not name.

Two kinds of gap matter:
- **Unknown:** no rating list knows the line at all (no histamine entry, no lactose entry, no
  trait, no hidden-ingredient entry). It could carry anything: histamine, lactose or an
  allergen. Relevant for every person with any setting.
- **Not on the histamine list:** a trait entry that states traits or lactose knows the line
  (so allergens and lactose were checked), but the histamine list (SIGHI) does not name it, also not through a
  synonym. Relevant only for people with histamine switched on. This is common for spices and
  herbs (the histamine cache has about 240 entries), so it is its own kind: it must not make a
  recipe Yellow for a person who only avoids gluten.

Lactose has no separate gap: dairy is matched by trait patterns with a lactose fallback, so a
known food without a lactose entry is not dairy. Traits have no separate gap either: trait
patterns are written to catch every word that carries an allergen or diet trait; a known food
without a match carries none.

**Benefit:** "Green" means "nothing on our lists, and we knew every line", as the principle
"no medical promise" and C4 ("never Green on missing data where the ingredient could matter")
ask. And the most frequent missing names become the work list for the knowledge base.

## Alternatives considered

- **A fourth verdict "not sure" for recipes** (as products have): rejected. Marvin fixed three
  labels (Passt / Mit Anpassung / Passt nicht), and filters, colours, the week plan, the
  shopping list and the extension are built on three. A product cannot be changed, so "not
  sure" is all it can say; a recipe has a cook who can check the line, which is exactly what
  Yellow means: tolerable with a marked step. The precedent is "may contain": a recipe with a
  product-dependent allergen is Yellow with the step "Etikett prüfen", not a new state.
- **Unknown counts as Red:** rejected. It would hide recipes for a missing list entry, and Red
  is reserved for a load-bearing ingredient that is known to be a problem.
- **A separate column `unknown_json` per recipe** (as products have): rejected, see ADR 0070.
  The reasons would live in two places, and the per-person rule would have to merge them.
- **An LLM guesses the load of unknown lines at ingest:** rejected. It would invent health data
  without a source; the knowledge base only takes entries with a source
  (`docs/knowledge-base/sources.md`). The LLM may still help the role detection as today.
- **Count the nutrition table as "known":** rejected. A food in the nutrition table (BLS) has
  values, not a histamine, lactose or allergen rating; it may only name the line in the coverage
  list.

## Fit

1. **Flow and navigation:** nothing new to find. The gap appears where people already ask
   "why?": the "Warum diese Bewertung?" panel on the recipe page, as one more reason line, and
   from stage 2 as a step in the same list as "Etikett prüfen" and "Weglassen". The recipe
   list shows nothing new in stage 1; in stage 2 the Yellow badge is enough. The coverage count
   is for the knowledge-base work, not for users: it goes to `/ops/status`, which agents read
   with the agent key ([prod-access](../automation/prod-access.md)).
2. **Concepts:** no new term or setting. A gap is a flag reason, like "may contain"; the short
   label "Selbst prüfen" sits next to "Etikett prüfen". A person's own experience applies as
   for every flag: an ingredient they marked as tolerated does not count as a gap for them,
   one they marked as not tolerated is a problem anyway. Scanned products keep their own "not
   sure" answer, but compute their unknown lines with the same rule (one definition of
   "unknown", stage 1).
3. **Design system:** the reason line reuses the "why" panel's existing row, the short label
   reuses the step chip (`Why.Short.*`). No new component, no new token.
4. **Code architecture:** fits ADR 0001: ingest decides which lists know a line (knowledge base
   lookup), runtime only compares the stored gap with the person's settings in `VerdictRule`.
   The structural part (gap as a field of the flag, flags version 7, coverage in
   `ingest_meta`) is ADR 0070.

## Design

### Ingest (stage 1)

1. `RecipeScorer.CollectFlags` also emits a flag for a line with a gap: the line's display
   name, role, canonical name, an empty load and a new field `Gap`:
   `Unknown` or `Histamine` (`KnowledgeGap` enum in the domain, stored as a string).
   A line that already has a flag gets the field on that flag (e.g. a trait match without a
   histamine entry: the trait flag carries `Gap = Histamine`). No substitution candidates
   for a pure gap flag.
2. "Known" is decided by the knowledge base in one place (`KnowledgeBase.GapOf(canonical,
   raw)`): a histamine entry (SIGHI, synonyms, umlaut fallback), a trait entry that states
   something (trait-less guard entries such as "drink" and a lactose value alone do not count),
   a hidden-ingredient entry, or the new small list `neutral.json` of checked foods that carry
   nothing to rate (water, ice cubes; each entry with its reason, maintained with the skill
   `maintain-knowledge-base`). A neutral food is known for every axis.
3. Lines without a canonical name (the parser could not read them) are `Unknown` with the raw
   text as display name; they are the parser's work list too.
4. `RecipeOutputDto.CurrentFlagsVersion` 6 → 7, contract updated (`data/recipes-db-contract.json`,
   `FlagsVersionContractTests`). No schema change: the gap lives inside `flags_json`. Re-rating
   picks every row up on its own: the scorer assemblies change, so the rules stamp changes
   (ADR 0019).
5. **Coverage count:** at the end of an import or re-rate job the ingest writes one row
   `knowledge_coverage` into `ingest_meta`: recipes rated, lines, lines per gap kind, recipes
   with at least one gap on a defining or supporting line (per kind), and the 50 most frequent
   gap names with their count. Canonical names and counts only, no recipe text (nothing
   third-party). Built as `ingest/daolicious_ingest/coverage.py`: written at the end of
   every re-rate run (every app start) and of a batch or `--refresh-all` run of
   `import_recipes`, so the count is as of the last start or batch import. A single web
   import, an edit, a delete or a photo/text import does not recount (the web importer waits
   for the process; the full recount would eat into its timeout). Gap lines without a
   canonical name are only counted (`unnamed`), never listed, since their display name is the
   raw recipe text. A failed first import creates no DB. Deleted recipes are left out, rows from before flags
   version 7 are counted only in `recipes` until re-rated. `green_with_gap` per kind is the
   gate number of step 9 (Green for the default settings with a defining or supporting gap;
   the stage-2 PR still checks which kinds count for the default settings). The idea agent's C1/C4 runs read it through `/ops/status` and turn the top
   names into knowledge-base rows with a source.
6. Products: `IngestProcessor.UnknownNames` uses the same `GapOf` (only `Unknown` counts for
   products, as today), so a neutral food stops making a product "not sure".
6a. Menus (eating out, ADR 0033) keep no load-less gap flags in stage 1: a dish has its own
   uncertainty ("likely" lines); a flag with a load keeps its `gap` field. "Hidden-ingredient
   entry" in step 2 turned out not to apply: hidden ingredients are dish types, not foods.

### Runtime

7. **Stage 1:** `VerdictRule` ignores gaps for the verdict. The "why" panel lists gaps that
   count for the people of "Today for" in a quiet group under the reasons: "Nicht in unseren
   Listen: {names}. Selbst prüfen." (`Unknown`) and "Nicht auf der Histaminliste: {names}"
   (`Histamine`, only when someone has histamine on). Plain-language variants for both.
   A gap counts for a person when: `Unknown` and the person has any setting (histamine,
   lactose or an avoided trait); `Histamine` and histamine is on; and in both cases the
   person has not marked the ingredient as tolerated.
8. **Stage 2:** a gap that counts for someone, on a defining or supporting line, caps Green at
   Yellow with the step "Selbst prüfen" (like "Etikett prüfen": the same ingredient stays, no
   substitute). A gap on a garnish line stays a note (it can be left out). A gap never makes a
   recipe Red and never changes Yellow or Red. In a group the strictest person decides, as
   for every flag. "Why yellow?" then answers with the gap line.
9. **Coverage gate for stage 2:** stage 2 is built only when the live count from step 5 shows
   that fewer than 10 % of the recipes that are Green for the default settings would turn
   Yellow (defining or supporting gaps). Until then the knowledge-base rows from the coverage
   list come first. The stage-2 PR quotes the count it relied on.
10. Old rows (flags version 6) have no gaps and are rated as today until re-rated; an older
    app image reading a version-7 row ignores the unknown `gap` field and sees a flag with an
    empty load, which is not problematic for anyone (checked in stage 1 with a test that reads
    a version-7 flag through the version-6 reader path).

### Texts and help

11. Locale keys (de, en, es, gsw-zh, gsw-be, plain variants for de/en/es):
    `Why.Gap.Unknown`, `Why.Gap.Histamine`, `Why.Short.CheckYourself` (stage 2).
12. Help "How we rate" (`About.Text` and the FAQ) gets one sentence: lines that are on none
    of our lists are named in "Warum?" and are never silently counted as fine.
13. Changelog fragment with stage 1 (`kind: improved`, spot on the recipe page's "why"
    panel); stage 2 gets its own (`kind: improved`), since badges change.

## Test strategy

- Domain: `RecipeScorer` emits gap flags (unknown line, histamine-only gap on a trait match,
  neutral food, line without canonical name); `VerdictRule` stage 1 unchanged verdicts;
  stage 2: cap to Yellow for defining/supporting, not for garnish, not for a person without
  settings, not for histamine gap without histamine, not when tolerated, never Red, group =
  strictest.
- Knowledge: `GapOf` for each source (SIGHI synonym, umlaut fallback, lactose only, trait only,
  hidden ingredient, neutral).
- Contract: flags version 7 in contract file and both constants; old reader ignores `gap`.
- Ingest (Python): coverage row written after an import and a re-rate, names only, top 50.
- Web: "why" panel lists gaps only for the people they count for; E2E on the phone profile
  opens "Warum diese Bewertung?" on a demo recipe with a gap line and sees the note (demo data
  gets one such line).
- Golden recipes (`verdict-golden-recipes`, when built) get one recipe per gap kind.

## Risks

- **Noise:** spices and herbs missing from the histamine list would fill the panel for every
  histamine person. Mitigated by the separate `Histamine` kind, the quiet group, and the
  coverage list driving knowledge-base entries; stage 2 waits for the gate.
- **Green to Yellow at once** in stage 2 would look like a regression to Marvin. The gate and
  the changelog item cover it; the stage-2 PR names the expected share.
- **Parser errors as gaps:** a line read badly becomes `Unknown`. That is honest (we did not
  understand the line) and shows the parser's weak spots in the coverage list.
- **Flags size:** one more flag per gap line; recipes have tens of lines, so `flags_json` grows
  by a few hundred bytes at most.

## Acceptance criteria

- Stage 1: every re-rated recipe stores its gaps; the "why" panel names them for the people
  they matter to; verdicts are byte-identical to before for all demo and golden recipes;
  `/ops/status` shows `knowledge_coverage`; help and changelog updated.
- Stage 2: Green with a counting defining or supporting gap is Yellow with "Selbst prüfen";
  the gate number is quoted in the PR.

## Out of scope

- Asking an LLM about unknown lines at any point.
- A user-facing coverage page or a "report a missing ingredient" form (could come later via
  the existing feedback issues).
- Gaps in amounts (unknown grams already count as large, ADR 0028) and freshness (already a
  reason of its own).
- Making the less certain lists (salicylates, nickel) a gap kind: they have their own notes
  (`Why.Salicylates`, trait hints).
