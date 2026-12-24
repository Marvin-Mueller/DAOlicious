# One pot, two portions (split portion)

> How the feature works and why. The structural decision (the split point per line is stamped at
> ingest) is in [ADR 0076](../adr/0076-split-point-per-line.md).

## What it does

One person avoids lactose, the others do not, and the crème fraîche goes into the pan late.
Instead of a substitute for everyone, the household takes that person's portion out before and
finishes it with the substitute or without. The same goes for cheese on a gratin (own small dish)
and for what somebody only dislikes or finds too hot.

The split is offered, never automatic, and never changes the verdict: the line stays a reason
under "Why?" and the recipe stays "Mit Anpassung".

## Where it lives

- **"Why?" sheet of the line** (`RecipeSplitOffer`): the offer and "So machen". One choice per
  recipe and line (`SubstitutePickStore`), so a split replaces a substitute pick and the other way
  round. It is kept regardless of "Today for" and applies whenever the table allows a split.
- **Adapted ingredient list, share text, printed menu**: the original for the others' share, the
  portion on its own line (`SplitLine`, `SplitLines`).
- **Shopping list**: buys both amounts by portion weights (`ShoppingList.Split`).
- **Cooking mode** (`CookingContent`): the first screen of the step that adds the line says first
  what to take out, also when read aloud. The prepare screen and "Dafür brauchst du" show the
  others' amount and what the portion gets, with the info button for the portion's substitute. A
  split whose step the text does not have is said at the line instead.
- **"Was ist aufgebraucht?"** takes out the same two amounts (`Pantry.Cooked`).
- **Taste notes** (`RecipeTasteSplits`, rule in `TasteSplits`): the same choice for a dislike or
  "likes it mild". It only adds the note at the step: no amount changes and nothing else is bought.
  It is kept per person (`SubstitutePick.Taste`) beside the line's substitute or split, so it replaces
  neither, and the cooking mode says it for the text as written too.

## Rules

- **Ingest decides when** (`split_point.py`): the first step that adds the line, and how: `pot`
  (stirred in), `dish` (goes on something that is baked next) or `serve` (added at the table). Any
  doubt gives no split: a load-bearing line, a collective "alle Zutaten" before it, something new
  after it, a long cooking time after it. The runtime parses no step.
- **Runtime decides for whom** (`SplitRule.Offer`): the line concerns some but not all of the
  table. Every line of the same food must carry a split, the earliest step counts. A problem inside
  a homemade ingredient (`via`, ADR 0073) is never split: it names a line of the own recipe.
- **Never for allergies** (`AllergyTraits`): one pot, one spoon and one board are not safe.
  Intolerances, diets and dislikes may split.
- **Portion**: the first candidate that works for the affected people only, else without the line.
  Guests, freezer portions and rounded-up portions count with the others.
- **Tastes**: only for a line nobody at the table has a problem with, and only when everything the
  person does not want goes in late. A dish with chili in step 1 is not mild because the chili oil
  comes last. What one person does not want is one choice: their portion is taken out once, before
  the first of these lines, and the note names them all. With a problem no line shows
  (`IngredientMarks`, also inside a homemade ingredient) nothing is offered.
- **Written version**: it replaces lines and steps for the whole table and has its own steps. While
  a portion is taken out it steps back and the recipe is adapted line by line
  (`RecipeVariantEndpoints.StateFor`; for a taste the recipe page and the cooking mode, because the
  printed menu carries no taste notes); without the split it is back.
- **A taste choice belongs to the person**, not to the lines: these change with a new dislike or when
  somebody else has a problem with one of them, and the portion stays, without everything the person
  does not want. Whoever minds the same lines joins it. Undoing forgets it for all of them, deleting
  the person too.
- **A portion leaves the pot once** (`PortionNotes`, also in the printed menu): at later steps it is
  already out, so they only say what it goes without or gets. A portion from the pot still gets its
  own dish.
- **Our version** has one line for everyone, so it carries no split. Its original is only shown as
  written, so next to our version no split is offered there, and one chosen before rests, also for the
  shopping list (`RankedRecipeQuery`); a taste changes no amount and stays possible. The cooking mode
  does not offer to keep the adapted recipe as our version while a portion is taken out.

## Rejected

- **Split as the default** when no substitute works for everyone: it adds a cooking step and
  changes the shopping list without anyone asking.
- **Allergies with a "clean spoon" hint**: the app cannot see the kitchen.
- **Splitting load-bearing lines**: the portion would be another dish.
- **Finding the step at runtime**: it changes what is bought, so it is a rating fact.

The mock-up from the design stage is
[`mockups/split-portion.js`](../design/mockups/split-portion.js).
