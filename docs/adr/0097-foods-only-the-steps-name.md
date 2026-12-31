# 0097. Foods only the steps or the title name are flags without a line

- Status: accepted
- Date: 2026-12-31
- Relates to: [ADR 0001](0001-ingest-and-runtime.md) (ingest and runtime),
  [ADR 0070](0070-knowledge-gaps-as-flags.md) (gaps as flags),
  [ADR 0073](0073-homemade-ingredients-as-stored-flag-overlay.md) (`via`, the other flag without a line)

## Context
The rating read the ingredient lines. Steps and title only helped to tell a line's role and heat. Recipes
often name a food nowhere else: "mit Erdnüssen bestreuen", "in Butter anbraten", "mit Brot servieren".

## Decision
1. The ingest looks for foods in the steps and the title (`mentioned_foods.py`), leaves out what a line
   covers by name, what the sentence rules out ("ohne Butter") and what a step visibly makes ("zu einem
   Pesto mixen", "die Guetzli backen"), and hands the rest to the scorer as `mentions`.
2. The scorer rates a mention like a line and drops it when the lines explain its load
   (`MentionedFoods`): "nuts" are the walnuts of the list, not its nutmeg. Names cannot tell that, loads can.
   That a recipe *could* make a food is no reason to drop it: starch in the list does not make "mit Brot
   servieren" a loaf of its own. Only what is visibly made skips the comparison (`made_here.py`), because
   "Brot" holds gluten in general and a loaf of gluten-free flour does not. That needs a sentence that says
   so: a dough of more than a few spoons of flour, bread that is baked and not just warmed, meat that is
   boiled in water before the first broth, "zu einem Pesto" and not "zu den Nüssen".
3. What remains is a **flag** with `named_in` (`step` or `title`), behind the flags of the lines. The
   ingredient lines stay as the recipe wrote them, so amounts, translations, versions and edits keep
   their positions.
4. A title is no ingredient list: what its foods contain only counts as "may contain".
5. A mention without a known load is dropped, not stored as a gap: it is mostly another word for a line.
6. When in doubt a mention stays. Too much is a wrong "with changes", too little a wrong "suits".

At runtime nothing is looked up. Such a flag is listed above the ingredients; its substitute shows in the
steps and is bought, and without a substitute the adapted steps lose it. A title food is only named.

## Consequences
- Flags version 12; stored recipes are rated anew at the first start (ADR 0019).
- The ticks, amounts, nutrition and seasons of the lines do not know these foods.
- A written version does not read its title: the version of "Erdnuss-Poulet" without peanuts keeps the name.
- Known limits: "alle Zutaten" and "Teig" name no food; a state only the steps give ("geräuchert") does not
  change its line; "mit Pizza servieren" names none either, because "Pizza" is read as the dish; "Milch"
  counts as the plant drink of the list; a food without any known load stays unnamed, also when somebody put
  it on their own list of foods they do not tolerate.

## Rejected alternatives
- **An extra ingredient line** for each food: every stored position (translations, edits, versions,
  shopping) would shift, and the list would no longer be the recipe's.
- **Comparing names only**: hides "Eier" behind "Eierschwämme" and "Butter" behind "Heilbutt", or reports
  every "Nüsse" next to walnuts.
- **A language model at import**: costs per recipe, and stored recipes would need it again after each change.
