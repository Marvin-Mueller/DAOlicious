# What can I eat?

Someone newly diagnosed wants an overview first, while "Check an ingredient" only answers for a
name they already think of. `/profile/person/{id}/foods` ("Was kann Alex essen?") lists the
foods of the household's own recipes for one person.

## Where it lives
A row on the person page, above the allergy card, as soon as something is set that could speak
against a food. Both answer "what is this person's food like", one for the household, one for a
restaurant. Each food is a tile with its drawing
([ingredient-icons.md](ingredient-icons.md)), the one most of its recipe lines carry, or its first
letter when they carry none; conditions and reasons stay in words. A tile opens the recipe search with that food: the ingredient check on top
(reason, substitute) for this person, not for "Today for", and the recipes with it below. A new
choice under "Today for" hands the question back to the party.

## How it is sorted
`FoodOverview` (pure, `DAOlicious.Data`) reads the index of the ingredient check, no knowledge
base at runtime, and applies `VerdictRule` with the person's settings:

- **Suits:** no condition needed. A food the list advises against but the person tolerates says so.
- **Depends:** fine under a condition, which the row names: only very fresh, up to the person's own
  amount, a little per serving, only cooked, check the label, test carefully. The fewest
  conditions that make it fine are shown, the vaguest given up first.
- **Better not:** a problem under every condition, with a word per reason. Whether a substitute
  exists does not move a food: the question is the food itself.
- **Unchecked:** a list the person needs does not know the food, or only older recipes hold it.
  "Only older recipes" counts as in the ingredient check: for people who need what the old format
  lacks (`RecipeEvaluation.NeedsFullFlags`); their own experience settles that, but never for an
  allergy or a diet. Tolerated up to an amount, a food moves to "Depends" with that amount. A group of its own under "Depends", never under "Suits" (ADR 0074).

The kind of food is the store department the ingest stored.

## Rules
- The amount and cooking of the one recipe line behind a stored flag never count: they say nothing
  about the food.
- When recipes disagree about one name, the strictest answer counts, each load, trait and gap on its
  own (`StrictestFlag`): a line worse on histamine never hides the lactose of another, a checked one
  never hides an unchecked one.
- The ingredient check answers with the same rule (`FoodOverview.Judge`) and names the same condition.
- In another language a food has its translated name where the list entry is the food itself
  ("Tomaten"), otherwise the recipes' own one.
- Lines that name several foods and collective entries stay out. The list knows onions or courgettes
  only as "vegetables", so no answer of their own is stored; the page says that such foods are missing.
- What may be shown of the histamine list: [ADR 0090](../adr/0090-what-a-food-overview-may-show.md).
