# 0086. Too much left out is Red; the broth of a soup is load-bearing

- Status: accepted
- Date: 2026-12-19
- Extends: the central domain rule (CLAUDE.md) and `VerdictRule`

## Context
A Yellow recipe may say "leave it out" for every problematic line that is not load-bearing.
On 2026-12-19 the maintainer found a ramen-style soup rated *Mit Anpassung* although soy sauce,
mirin, ginger, garlic and the broth powder were all to be left out: what is left is not the
dish any more. He decided (2026-12-19): Red when the base goes (the broth of a soup), when a
seasoning that gives the dish its character goes, and when the dish would taste clearly
different; one minor seasoning left out stays Yellow.

## Decision
1. **Count rule at runtime.** `VerdictRule.Evaluate` makes a recipe Red when
   `LeftOutLimit` (3) or more distinct *supporting* lines are problematic for the party and
   have no substitute that fits everyone. Garnish never counts, a replaced line never counts.
   It stays a pure comparison of stored flags with the party's settings (no new data).
2. **The broth of a soup is defining.** At ingest a broth or stock line in a recipe whose
   title names a soup or stew is `defining` (`structural_role.is_soup_base`), a hard rule
   like the title match, so a broth without a substitute makes the soup Red.
3. **Character seasonings** (soy sauce in teriyaki, curry paste in a curry) are left to the
   title rule and the LLM role classifier for borderline lines, whose prompt now names them
   (prompt version 2).
4. The verdict sentence names the reason: "Ohne Sojasauce, Mirin und Ingwer schmeckt es zu
   anders." (`Recipe.Why.RedLeftOut`).

## Consequences
- Recipes re-rate by themselves (the rules stamp hashes the scorer and the ingest package).
- A fixed count is coarse: three small spices in a long list count like three main flavours.
  It is easy to explain and to move; the threshold lives in one constant.

## Rejected alternatives
- **Only the base** (the maintainer's first answer): misses dishes whose character is their seasoning.
- **"Schmeckt deutlich anders" as a Yellow hint**: more text, and the maintainer wants such dishes Red.
- **A share of the recipe's seasonings**: needs a seasoning classification the flags do not carry.
