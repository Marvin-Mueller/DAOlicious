# 0074. Lines no list knows make a recipe "uncertain": Yellow with its own label

- Status: accepted
- Date: 2026-12-09
- Amends: [ADR 0070](0070-knowledge-gaps-as-flags.md) (gaps as flags) and stage 2 of the
  unknown-lines plan (now [features/unknown-lines.md](../features/unknown-lines.md))

## Context
ADR 0070 stores the lines no rating list knows as gap flags; stage 1 only named them under
"Why?", so a recipe with "Pfeffer" on no list stayed Green ("Passt"). Stage 2 was planned as
"Green becomes Yellow with the step 'Selbst prüfen'" behind a coverage gate. The maintainer
(2026-12-09) asked why such a recipe shows "Passt" at all, and rejected "Mit Anpassung" for
it too: there is no substitute to make, only a line nobody checked. He approved a distinct
yellow label for it, "Ungeprüft", that names the unchecked lines ("Pfeffer: keine Daten").

## Decision
1. **Three colours, three verdicts stay.** `Verdict` keeps Green, Yellow and Red. A Green
   recipe with a gap that counts for someone in the party (`KnowledgeGapRule.Counts`) becomes
   Yellow, and `RecipeAssessment.Uncertain` marks that it is Yellow only because of gaps.
   Filters, the week plan, votes, the shopping list and the extension work on the colour as
   before; Yellow from the lists (a substitute, "Etikett prüfen") wins and is never labelled
   uncertain. A gap never makes a recipe Red and never changes a Yellow or Red.
2. **One rule, applied to recipes only:** `KnowledgeGapRule.EvaluateRecipe` = `VerdictRule.Evaluate`
   plus the gap step. The ingest uses it for the stored default verdict, the runtime
   (`RecipeEvaluation.Evaluate`) for every audience. Products (ADR 0032) and menu dishes
   (ADR 0033) keep their own "not sure" rules and call `VerdictRule.Evaluate` directly.
3. **Every role counts, a garnish too.** The plan exempted garnish lines; a garnish no list
   knows is not known to be harmless either, and the maintainer's example (pepper) is usually one.
4. **No coverage gate.** The maintainer asked for honesty over a quiet list; the coverage count on
   `/ops/status` stays the work list for the knowledge base, which shrinks the uncertain share
   (common names such as olive oil and lemon juice map to list entries; the full SIGHI list
   is asked for).
5. **The label is a display matter.** The UI shows "Ungeprüft" (`Verdict.Uncertain`) instead of
   "Mit Anpassung" where `Uncertain` is set, with the unchecked names ("{names}: keine Daten")
   in the list row and in the "Why?" group of the recipe page. No new colour or token.
   Named „Ungeprüft“, not „Unsicher“ as first proposed: the histamine list already calls a
   class „Unsicher“ (setting „Auch ‚Unsicher‘ meiden“), decided 2026-12-09.

## Consequences
- Old rows re-rate on their own (the domain assembly changes the rules stamp, ADR 0019); the
  list's default path shows "Ungeprüft" only where the stored verdict is already Yellow.
- The extension's badge and the JSON APIs keep the plain colour; they do not say "uncertain"
  yet.
- With today's short histamine list many recipes become "Ungeprüft" for histamine people
  until the knowledge base names their lines. That is the honest state, not a regression.

## Rejected alternatives
- **A fourth `Verdict` value:** every switch, filter, sort order and contract would change
  for what is a label on Yellow.
- **Keep "Mit Anpassung" with a step "Selbst prüfen"** (the plan): rejected by the maintainer, it
  promises an adjustment that does not exist.
