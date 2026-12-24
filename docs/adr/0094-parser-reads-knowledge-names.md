# 0094. The parser reads the food names of the knowledge base

- Status: accepted
- Date: 2026-12-24
- Relates to: [ADR 0001](0001-ingest-and-runtime.md) (ingest and runtime),
  [ADR 0016](0016-public-code-private-data.md) (the histamine list is private)

## Context
In "Reis, Kimchi" the word behind the comma is a second food, in "Kartoffeln, Bintje" it is a
note. The Python parser has to tell them apart before the C# side rates anything. It only knew a
food by its store department, so a food without one was dropped as a note and the line was rated
too mild. The knowledge base in `src/DAOlicious.Knowledge/data` already names these foods, but it
belongs to the C# strand, and the strands are kept apart.

## Decision
1. The parser reads the food **names** from the public data files `traits.json`, `lactose.json`,
   `substitutions.json` and `allergen-free.json` at run time (`known_foods.py`). The Docker image
   carries that folder; a test checks the copy line.
2. It only asks whether a word names a food. What the food holds, its load and its substitutes
   stay with the C# side; no rating moves to Python.
3. The private histamine list is not asked. Otherwise a line would be read differently in CI,
   which has only the demo excerpt, than in the live app.
4. All of this runs at ingest. The runtime path is unchanged.

## Consequences
- A food added to the knowledge base is known to the parser without a second entry.
- The format of these files is now read by two languages: a new match mode in `traits.json`, or a
  renamed file or field, needs a look at `known_foods.py`. Its tests fail when a file is missing.
- A new key can turn a former note into a food. Words that name a food but say something else
  behind a comma ("Walnussgrösse", "Fischtheke") are listed in `known_foods.py`.

## Rejected alternatives
- **A generated copy** of the names under `ingest/`: a second file that goes stale whenever the
  build step is forgotten, for no gain, because both strands live in one repository and image.
- **A list of its own** in Python: it would have to be kept in step by hand, and every food
  missing there is a line rated too mild.
- **Asking the C# scorer** while parsing: a process call per line, and the scorer needs the parsed
  names first.
