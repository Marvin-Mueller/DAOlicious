# One field for everything: stages

How it works today: [features/one-field.md](../features/one-field.md).

| Stage | What | State |
|---|---|---|
| 1 | Find from a wish, on "Today" and in the recipe list | live with its pull request |
| 2 | Answer ("Darf Robin Tomaten?", "Was statt Sahne?") and do ("Milch auf die Liste", "Lasagne am Freitag") with an undo | next |

## Stage 2
- `AskAnswer` under the field asks the readers in order: an evening with guests, a task (list, plan, pantry), a question
  about a food. The first that is sure answers; none means the recipe search.
- Reading never changes anything. A card shows what would happen; a tap or Enter sends it (`data-ask-enter`).
- Everything done is an entry of the [history](../features/history.md) with its undo.
- Answers about a food come from "Check an ingredient", never from the words.
