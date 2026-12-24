# Say what we do not know: lines no list knows

> How the feature works and why. From the plan `unknown-lines` (#395, stages 1, 1b and 2:
> #435, #467 and the "Ungeprüft" PR); decisions in [ADR 0070](../adr/0070-knowledge-gaps-as-flags.md)
> and [ADR 0074](../adr/0074-unknown-lines-make-a-recipe-uncertain.md).

## What people see
- A recipe that would be Green but has a line no list knows, for someone of "Today for",
  is Yellow with the label **„Ungeprüft“** (not „Mit Anpassung“: there is nothing to replace).
  The list row shows the label (since 2026-12-10 without naming the lines); the recipe page says "Zu diesen
  Zutaten haben wir keine Daten." and lists them in the quiet "Why?" group
  (`RecipeGaps`). Week plan, Today card, votes and cooking mode show the same label.
- A recipe that is Yellow or Red by the lists stays so and keeps its label; the gap lines are
  still named under "Why?". A gap never makes a recipe Red.
- "Vertrage ich" on an unknown line lifts it for that person (own experience comes first).
  Right below the group, each person of "Today for" the gaps count for gets one chip per
  line ("Schon vertragen? Antippen, was … verträgt"); a tap puts the canonical name on their
  "Verträgt trotzdem" list in any amount (`ToleranceSuspects.NoteTolerated`, POST
  `/recipes/gap/tolerates`) and confirms under the group. Lines without a canonical name get no
  chip, because the list could never match them again.

## Three kinds of gap (decided at ingest, `KnowledgeBase.GapOf`)
- **Unknown:** no list knows the line at all (no histamine entry, no trait entry that states
  something, not in `neutral.json` or `allergen-free.json`), or the parser found no canonical name. A line that
  is not eaten (skewers, toothpicks, kitchen twine, baking paper, foil: `neutral.json`,
  section `nonFood`) is never a gap and never takes a trait from its text. Counts for anyone
  with any setting (histamine, lactose or an avoided trait).
- **Histamine:** a trait entry knows the line (allergens and lactose checked), the histamine
  list does not, also not through a synonym or a common name. Counts only with histamine on.
- **Allergens** (since flags version 10): the histamine list knows the line, but nobody checked its
  allergens and lactose. Counts only for people who avoid lactose or a trait. Before, such a line
  passed as checked, so a food whose trait entry was missing came out Green ("Spätzli" for gluten).

Allergens count as checked when a trait entry states something, or when `allergen-free.json` names
the food. That list is strict: every word of the name must be a listed food, a part of it
("Limettenabrieb", "Blätter Basilikum") or a describing word, so "Sauce Zitrone" stays open. A
compound counts only when its first part is a listed food, a describing word or a reviewed prefix
("Spitzkohl", "Sushi-Reis"), so "Bratreis" and "Gewürzzucker" stay open. Words that change what is
in the product never describe: "süss-sauer" anywhere, "getrocknet" next to fruit (often sulphited).
Drying, pickling and filling words count wherever they stand in the recipe line ("Papaya,
getrocknet", "Oliven, gefüllt"), and so does a sauce or crust ("Mais, in Marinade", not "Öl für die
Marinade"), because the parser drops them from the name. Vegetables nobody named ("gemischtes
Gemüse", "Wurzelgemüse") may contain celery and the other vegetable traits (`traits.json`,
`mixture`), but only as plain food: every other word of the line must be an amount, a cut or a
reviewed word such as "nach Wahl" (`addsNothing`). Any other word ("Gemüse, im Teigmantel") leaves
the allergens open and keeps the celery hint, so a word the list lacks never makes a line Green.
"Gemüse allgemein" is also the histamine list's entry for vegetables without one of their own: on a
line that names its vegetable ("2 Zucchini") that vegetable answers, not the mixture.
Corn chips count only without a flavour. For the FODMAP groups, salicylates and nickel the lists
hold only the high sources, so for these "checked" means "no known high source" (`sources.md`, row
AFR). Foods that depend on the product (flavourings, sweeteners, olive spreads) stay out on purpose.
A joined or either-or line keeps every open question: one food open for histamine and another for
allergens make the line unknown (`KnowledgeGapRule.Combine`).

## Rules
- Stored as a field `gap` on the flag (flags version 7, no schema change); a pure gap flag
  has an empty load, so an older app image rates it as before (ADR 0070).
- The runtime only compares: `KnowledgeGapRule.Counts` per person, `EvaluateRecipe` for the
  verdict (ADR 0074). Every role counts, a garnish too. In a group one person is enough.
- Scanned products keep their own "not sure" answer (ADR 0032, same `GapOf`). Lines nobody recognises
  and names that do not say which food it is ("Gemüse") make it "not sure" for everyone; a line with an
  allergens gap ("Zitronensaftkonzentrat") does so for the people it counts for and is named as "Allergene und
  Laktose nicht geprüft" (`ProductAnswer.Unchecked`), also when its brackets are recognised. On a full
  label yeast extract without a named allergen is checked, and a flavouring is open (`unlabelled`) only for
  people who avoid something a label need not name, such as meat or alcohol (`LabelKnowledge`, source LBL). On a lactose-free product it counts only for an avoided trait. A histamine gap is not reported there yet;
  menu dishes keep their own "likely" uncertainty (ADR 0033).
- Coverage: after every re-rate (each app start) and batch import the ingest writes
  `knowledge_coverage` into `ingest_meta` (`coverage.py`): lines per gap kind, recipes with a
  gap, Green recipes with a gap, the 50 most frequent gap names (canonical names only).
  `/ops/status` shows it as `knowledgeCoverage`; the idea agent turns the top names into
  knowledge-base rows with a source. That list, not a gate, keeps "Ungeprüft" rare.

## Rejected
- Unknown counts as Red: hides recipes for a missing list entry.
- An LLM guesses the load of an unknown line: health data without a source.
- The nutrition table counts as "known": it has values, not a rating.
- A separate `unknown_json` column per recipe, or computing gaps at runtime (ADR 0070).
- „Mit Anpassung“ with a step „Selbst prüfen“ and a coverage gate (the plan's stage 2):
  decided 2026-12-09, there is no adjustment to make (ADR 0074).
