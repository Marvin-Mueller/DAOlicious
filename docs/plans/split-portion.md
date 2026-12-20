# One pot, two portions (split portion)

- Status: plan (stages 1, 2a and 2b built), 2026-12-10, automatic (core track: better
  substitutes per person)
- Decision: [ADR 0076](../adr/0076-split-point-per-line.md)
- Extends: [features/substitutes.md](../features/substitutes.md) (sheet, per-recipe pick),
  [ADR 0071](../adr/0071-heat-state-per-flag.md) (a per-line fact decided at ingest from the
  steps), [plans/kids.md](kids.md) (portion weights, "likes it mild")
- Mock-up: [`docs/design/mockups/split-portion.js`](../design/mockups/split-portion.js)
  (states `why`, `sheet`, `adapted`, `cook`)

## Stages

| Stage | Slug | What | State |
|---|---|---|---|
| 0 | `split-portion-fit` | This plan, ADR 0076, mock-up | done |
| 1 | `split-portion-ingest` | `split_point.py`, `split` on lines, golden lines, rules stamp, contract doc; no UI | done |
| 2a | `split-portion-offer` | `SplitRule`, `AllergyTraits`, `split` read into `RecipeIngredientDto.Split`, the offer in the "Why?" sheet (information, with the portion's substitute), help text, news | done |
| 2b | `split-portion-pick` | The pick under the offer in the "Why?" sheet, stored in `SubstitutePickStore`, adapted ingredient line with the portion's sub-line, shopping list buys both by portion weights | done |
| 3 | `split-portion-cook` | Cooking mode: step note at the split, both lines in "Dafür brauchst du" and on the prepare screen; the taste-note hint and the same note for dislikes and "likes it mild" (moved here from 2b); the cooking mode keeps a split line as the original; the pantry's "Cooked" takes out the same two amounts; an accepted written version shows the split line too (today it swaps the line for everyone while the list buys both) | idea, after 2b |

## Problem and benefit

A household where one person avoids lactose and the others do not cooks pasta with crème
fraîche. Today the app has two answers: a substitute for everyone (coconut milk: "kaum anders",
but the others never asked for it) or leaving the line out for everyone. What households
actually do is simpler: take Robin's portion out of the pan before the crème fraîche goes in,
and finish it with the substitute or without. The same holds for cheese over a gratin (own
small dish), chili for a child who likes it mild, nuts as garnish.

The app already knows the parts: who at the table is affected (`VerdictRule`), whether the line
is load-bearing (role), which substitute works for whom (`PartialSubstitution`), the steps.
What is missing is the fact *when* the line goes in, and a way to choose this adaptation.
Benefit: the others keep the original dish, the affected person gets a fitting portion, and
the shopping list buys exactly both. It fits the unique selling point: precise per person,
with clearly marked adaptations.

## Alternatives considered

- **Always the substitute for everyone (today):** stays the default; the split is offered next
  to it, not instead of it.
- **Cook two dishes:** that is choosing another recipe; the app already filters for that.
- **Decide the split point at runtime from the steps** (as the cooking mode finds a step's
  ingredients): changes what is bought and cooked, so it is a rating fact (ADR 0076).
- **Make the split the automatic default** whenever no substitute works for everyone: it adds
  a step to the cooking and changes the shopping list without the household asking; kept under
  "Ideas for later" until households have used the pick.
- **Allow the split for allergies with a hint "clean spoon":** rejected, see "Safety".
- **Split Defining lines** (chili in chili con carne): the affected portion would be another
  dish; Red stays Red.

## Fit

1. **Flow and navigation:** no new place. The offer sits where a substitute is explained: the
   "Why?" row of the line (a quiet line right after the reason) and the substitute sheet
   (a section "Portion abnehmen" next to "Andere Möglichkeiten"). The choice then shows where
   the chosen substitute shows today: the adapted ingredient list, the shopping list, the
   cooking mode. Dislikes and "mag es mild" notes get the same hint where they already show.
2. **Concepts:** reuses the per-recipe pick (`SubstitutePickStore`, substitutes decision 7):
   one choice per recipe and line, now either a substitute or a split. Reuses the affected
   people (`VerdictRule.IsProblematic` per person), the substitute that works for the affected
   ones only (`VerdictRule.ChooseSubstitution` over that subset, as `PartialSubstitution`
   does), portion weights (`PortionFactors`, kids), and the step matching of the heat state
   (`heat_state.py`). No new store, setting or term besides "Portion abnehmen".
3. **Design system:** existing `why__item`, `swap-sheet` groups, `ingredients__action`,
   `cook-step__note`, `hint`. One small addition: an ingredient line can show a second, indented
   sub-line ("Für Robins Portion: 75 g Kokosmilch"), added to `/design` as "Zutat mit
   Portion" so the shopping list and the cooking mode reuse it.
4. **Code architecture:** the step fact is ingest (ADR 0076), the offer is a pure domain rule,
   the pick is the existing household store, the views read one evaluated result. The pick
   resolution moves into the one place that resolves substitute picks today
   (`RankedRecipeQuery`), so the four readers stay in step.

## Design

### Ingest: split point per line (stage 1)

`split_point.py`, called from `departments.annotate` like `tastes.annotate_line` (written variants
pass `split=False` and carry none), stamps
`"split": {"step": k, "at": "pot" | "dish" | "serve"}` on a line, or nothing. Rules in this order:

1. Role `Defining`: no split.
2. **Adding step:** k is the first step that names the line (same name matching as
   `heat_state._mentions`: whole word, head word, umlaut plural) and does more than prepare it
   (`heat_state._only_prepares`: "Käse reiben" in step 2 does not count, "Käse darüber
   streuen" in step 5 does). No such step: no split.
3. **Nothing hidden earlier:** a step before k that adds "alle Zutaten", "die restlichen
   Zutaten", "alles Übrige" or names a collective word for the line's group ("das Gemüse",
   "die Milchprodukte") blocks the split: the line may already be in the pot.
4. **Nothing new after:** every line other than basics (`basic`: salt, pepper, oil, water) that
   a step at or after k names must be named in an earlier step too (cooked pasta added to the
   sauce in step 5 is fine, a first-time "Pilze dazugeben" in step 6 blocks the split), or be
   added in step k as well (cream and butter stirred in together).
5. **Kind:**
   - `serve`: the adding step has a raw or serving sign (`heat_state._RAW_SIGNS`: "zum
     Servieren", "darüberstreuen", "garnieren", "nach dem Backen").
   - `dish`: step k or one of the next two steps bakes (`heat_state._BAKE_WINDOW`), the line
     goes on or into the dish ("darüber verteilen", "in die Form").
   - `pot`: the adding step stirs it in ("einrühren", "unterrühren", "unterheben",
     "dazugeben", "zugeben", "beigeben", "hinzufügen"), an earlier step heats the base, step k or
     the one before it is still at the hot pot (not at a cold salad bowl), and no step from k on
     bakes or names a time over 10 minutes (a portion taken out before a long braise would be raw).
   - Anything else: no split.

Demo lines (expected): crème fraîche in the pasta `pot` 4; Sahne and Butter in the mash `pot`
4; Gouda in the gratin `dish` 4; Sahne in the gratin no split (mixed in raw in step 3, the
dish bakes 45 minutes); Honig in the shakshuka no split (`Supporting`, but the eggs come after
it, and the tomatoes are the base).

### Runtime: when the split is offered (stage 2)

Built in stage 2b (deviations from the draft below): the pick sits right under the offer in the
"Why?" sheet ("So machen", once chosen "Für dieses Rezept gewählt." with "Wieder für alle gleich"),
not in a group of the substitute sheet: the offer already lives there, and a line without any
substitute has no substitute sheet. The pick is one per line (`SubstitutePick.Split`, replacing a
substitute pick) and is kept regardless of "Today for"; it applies only where the table allows a
split. The household's reader puts it on the detail (`RecipeDetail.SplitPicks`), so the recipe
page and the shopping list read the same choice (`RecipeEvaluation.PickedSplitFor`). Shares follow
the people's portion weights; guests are not counted in the share. The recipe page's adapted steps keep a split line as
the original; the cooking mode still shows the substitute for it until stage 3.

Built in stage 2a (deviations from the draft below): `AllergyTraits.All` is a domain mask equal to
`TraitText.Traceable` (a test keeps them in step; the picker keeps its ordered array); an allergy
concern is a trait from the person's own `Avoid` (expanded by family), not from a diet, so a vegan may
split; when several lines share the flag's name, every one must carry a split and the earliest step
counts. The texts avoid the possessive ("die Portion für Robin" instead of "Robins Portion"), so no
language needs a name-dependent pattern.

`SplitRule.Offer(line, flag?, party)` in `DAOlicious.Domain`, pure:

- the line carries `split`, and its role is not `Defining`;
- the line concerns some but not all of the party (per person `VerdictRule.IsProblematic`
  for a flag; for a taste note, the person with the dislike or "mag es mild");
- **Safety:** no affected person is concerned by an allergy trait (the EU allergens, the single
  nuts and legumes: today `TraitText.Traceable`, moved to the domain as
  `AllergyTraits.All`). Intolerances (histamine, lactose, FODMAP groups, fructose, sorbitol),
  diets and dislikes may split.
- Result: the affected people, the split kind and step, and the substitute for their portion:
  `VerdictRule.ChooseSubstitution(flag, affected)` (works for them only; the others do not eat
  it), else "without".

The verdict does not change: the line stays a reason under "Why?", the recipe stays "Mit
Anpassung". A party where everyone is affected sees no split.

### Recipe page (stage 2, mock-up states `why`, `sheet`, `adapted`)

- **"Why?" row** (`why`): after the reason, a quiet line with the split icon
  `users`: "Oder: Robins Portion vor Schritt 4 abnehmen." (`dish`: "… in eine eigene kleine
  Form geben."; `serve`: "Oder: Robins Teller ohne Crème fraîche anrichten."). It opens the
  substitute sheet.
- **Sheet** (`sheet`): a group "Portion abnehmen" before "Andere Möglichkeiten": one sentence
  what happens ("Die anderen essen das Original. Robins Portion kommt vor Schritt 4 aus der
  Pfanne und bekommt 75 g Kokosmilch."), the amounts by portion weight, and "Für dieses Rezept
  so machen" (primary in that group). Once chosen: "Für dieses Rezept gewählt." with "Wieder
  für alle ersetzen". The pick replaces a substitute pick for the same line (one choice per
  line).
- **Adapted ingredient list** (`adapted`): the line keeps the original for the others with
  its share ("150 g Crème fraîche · ohne Robins Portion") and gets the indented sub-line
  "Für Robins Portion: 75 g Kokosmilch" (or "Robins Portion ohne Crème fraîche").
- **Dislikes and "mag es mild"**: the existing taste note gets the same hint ("Lenas Portion
  vor Schritt 4 abnehmen, dann kommt der Chili rein."), information only, no pick and no
  change to the list.

### Shopping list (stage 2)

With a split pick, the list buys the original for the others' share and the substitute for
the affected share, both by portion weights and the existing rounding; a split "without" buys
only the others' share. Each line names its portion ("für Robin") in the existing detail text.

### Cooking mode (stage 3, mock-up state `cook`)

- Step k gets a `cook-step__note` at the top, before the step text (with the space below it that the mock-up still lacks): "Zuerst: Robins Portion
  abnehmen und warm stellen." (`dish`: "Zuerst: Robins Portion in eine kleine Form geben.";
  `serve`: on the last step, "Robins Teller ohne Crème fraîche anrichten.").
- "Dafür brauchst du" and the prepare screen show the original with the others' share and the
  sub-line for the portion, with the substitute's info button.
- Dislikes and "mag es mild" get the same note when the household chose it in the taste note
  (stage 3 adds the one-tap "So machen" to the note, stored as a split pick too).

### Texts (draft, de; en, es, gsw in the build stages)

| Key | de |
|---|---|
| `Split.Offer.Pot` | Oder: {0}s Portion vor Schritt {1} abnehmen. |
| `Split.Offer.Dish` | Oder: {0}s Portion vor Schritt {1} in eine eigene kleine Form geben. |
| `Split.Offer.Serve` | Oder: {0}s Teller ohne {1} anrichten. |
| `Split.Sheet.Title` | Portion abnehmen |
| `Split.Sheet.What` | Die anderen essen das Original. {0}s Portion kommt vor Schritt {1} aus der Pfanne und bekommt {2}. |
| `Split.Sheet.Pick` | Für dieses Rezept so machen |
| `Split.Line.Others` | ohne {0}s Portion |
| `Split.Line.Portion` | Für {0}s Portion: {1} |
| `Split.Cook.Pot` | Zuerst: {0}s Portion abnehmen und warm stellen. |

Several affected people join their names ("Robins und Lenas Portion"; plural forms per
language in the locale file). Names come from the profiles; the possessive is a locale
pattern, not string building in code.

## Architecture

| Part | Where | Stage |
|---|---|---|
| `split_point.py`, call in `departments.annotate`, rules stamp | `ingest/daolicious_ingest/` | 1 |
| `split` on lines, contract text | `docs/data-contract.md`, `data/recipes-db-contract.json` (optional line key) | 1 |
| `RecipeIngredientDto.Split`, reader | `DAOlicious.Runtime`, `SqliteRecipeQuery.Json.cs` | 2 |
| `SplitRule`, `AllergyTraits` (moved from `TraitText.Traceable`) | `DAOlicious.Domain` | 2 |
| Pick kind in `SubstitutePickStore`, resolution in `RankedRecipeQuery` | `DAOlicious.Web/Recipes` | 2 |
| "Why?" line, sheet group, ingredient sub-line, list share | `Components/UI` (own components: `RecipeSplitOffer`, `SplitSheetGroup`) | 2 |
| Step note, sub-lines | `CookingMode.razor` via a `CookSplitNote` component | 3 |

Runtime stays read-only: no step parsing, no knowledge base; the step number and kind come
from the line, the people from the party, the substitute from the stored candidates.

## Test strategy

- Stage 1: `test_split_point.py` with the demo lines above and counterexamples per rule
  (cheese grated early and sprinkled late, "alle Zutaten in den Topf", a new line after k,
  a 30-minute braise after the cream, a defining line); golden lines in the golden set with
  precision reported (a wrong `split` counts as a false positive, a missing one is fine).
- Stage 2: `SplitRuleTests` (subset affected, everyone affected, allergy blocks, defining
  blocks, substitute for the subset only, verdict unchanged); store round trip with the new
  kind and an old file without it; reader test for a line with and without `split`; shopping
  list amounts by portion weight (two adults and a toddler); Playwright on `handy`: tap the
  offer, pick, see the adapted line and the list.
- Stage 3: cooking mode note on the right screen part, sub-lines, offline copy still works.

## Risks

- **A wrong split point** puts the line into a portion it should stay out of. The rules fire
  only on clear wording (any doubt gives no split), the golden set reports precision, and
  allergies never split. For an intolerance a wrong split is a dose, not a reaction to traces.
- **Cooking effort:** a split adds a step. It is offered, never automatic.
- **Possessive names** in German ("Robins", "Max'") and other languages: locale patterns
  with the name as a parameter, reviewed per language.
- **Steps edited in "our version"**: own versions and written variants carry no split; the
  offer simply does not show there.

## Acceptance criteria

- The demo pasta, for a party of two where one avoids lactose, offers "Oder: Robins Portion
  vor Schritt 4 abnehmen."; choosing it shows both lines with shares, and the shopping list
  buys both.
- A party where everyone avoids lactose, or where the affected person has a milk allergy, sees
  no split.
- The verdict of every demo recipe is unchanged for every party.
- No step text is parsed at runtime.

## Out of scope

- Splits for written variants and own versions; splits in the week plan's batch cooking.
- More than one split per recipe and person in the cooking mode note order (stage 3 shows them
  in step order, no merging).
- Season or time-of-day logic, and any change to the traffic light.

## Ideas for later

- Make the split the suggestion when no substitute works for the whole party and the line
  would otherwise be left out for everyone (after the pick has been used).
- "Take the portion out" for guests in the guest menu (cooking for guests).
- Comparison: family planners such as [Forks in Common](https://apps.apple.com/app/id6752518389)
  adapt one shared meal per person; DAOlicious adds when in the steps the split is possible
  and keeps the traffic light honest.
