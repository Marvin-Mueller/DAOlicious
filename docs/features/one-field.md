# One field for everything

One field, the same on "Today" and in the recipe list: a dish, a food or a wish in own words
("schnell, ohne Ofen, mit Zucchini"). Stage 1, finding, is live; answering questions and doing things with an
undo come next ([plan](../plans/one-field.md)). No chat: a text in, a list out, nothing to talk to.

## What it does
- **Understood parts become chips** under the field, in the order typed. × takes the part's words out of the text.
- **A wish nothing stored answers** ("einfach", "gesund", "ohne Xyz") shows struck through and narrows nothing,
  so nobody takes the list for an answer to it.
- **What is left is searched** in titles and ingredients as before. "Zucchini oder Aubergine" needs one of them,
  and so does "vegetarisch oder vegan". Between a word and a wish "oder" shows struck through: both are then needed.
- **An ordinary search stays one.** Without any known word the text is searched exactly as typed. A dish whose
  name is the text ("Schneller Apfelkuchen") is always found, however long it takes, unless something is left out.
- **On "Today"** the first five dishes take the place of the day, the rest is one tap away. An empty field shows the day.
- **Empty and focused**, the field shows four examples and the last searches (kept on the device).

## Rules
1. **Fixed words, no model** (`RecipeSentence`, `recipe-words.json`: German with Swiss German, English, Spanish).
   It costs nothing, needs no network, is the same every time, and nothing typed leaves the server. Add a word
   only when it is no dish and no food.
2. **Words never decide what somebody tolerates.** "Ohne Milch", "glutenfrei", "histaminarm" name a setting of a
   person; `WishReader` asks the stored rating for somebody with that setting and keeps only what is green as
   written: no swap, nothing unchecked, no old rating ([ADR 0001](../adr/0001-ingest-and-runtime.md)).
   "Today for" keeps applying on top.
3. **Other foods** ("ohne Zwiebeln") are compared with the stored ingredient names and their other names, like "does
   not tolerate" of a person. A recipe whose ingredients nobody recognised is left out, and so is one
   without translated names when only those know the word ("without parsnips").
4. **Nothing behind "ohne" is ever searched for**, up to "mit" or a wish: "ohne Milch, Eier" must not find eggs. Foods
   and the oven become parts however they are joined, words in between that change nothing ("jegliche", "frische") are
   passed over, and the rest shows struck through. Foods that share an ending ("gluten- und laktosefrei", "cream and
   egg free") are one part each; in doubt the word in front counts as one of them.
5. **The oven** is a tag per step, set at ingest (`step_appliances.py`, `oven` in `step_tags_json`). When in doubt a
   step needs it. A recipe without a stored answer shows neither under "ohne Ofen" nor under "aus dem Ofen". Our own
   version of a recipe keeps the original's answer.
6. **Words are listed in every form**, never with an open ending: "dessert…" would swallow "Dessertcreme".
7. **The address keeps the words** (`q`), not what was read from them, so a link stays readable and a better reader
   improves old links.

## Where it lives
`AskField` and `AskStarters` (field, examples), `TodayAnswers` (on "Today"), `RecipeWish` with
`RecipeListView.Wish` (filtering, also for the counts of the filter sheet), `ActiveFilters` (chips).
"/" with a text is never kept for offline use (`X-DAO-Once`), or it would stand in for the start page. Without a
connection the live search asks once and says that it needs one.

## Deliberately not
- A language model that reads the sentence: fixed words cover how people search, and a wrong guess about "ohne" could
  make somebody ill. Reopen if the struck-through parts show that much stays unread.
- "Einfach", "gesund", "günstig": no stored value answers them honestly.
