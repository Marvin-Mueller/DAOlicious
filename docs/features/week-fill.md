# "Fill the week" plans the free evenings, and any dish can be exchanged

> How the feature works and why. Replaces "Surprise me" (formerly ADR 0057), which was a second
> button for the same job.

## How it works
1. **One button.** "Woche füllen" plans one dinner per open evening of the shown week for the party
   under "Today for", or without a choice everybody who eats on one of those evenings ([today-for](today-for.md)) (`POST /week/fill`, `WeekFill`). It never touches a planned dish.
2. **What may come** (`WeekFillMode.For`): every green dinner, plus a yellow one when everyone of the
   party gave it 4 or 5 stars; they cooked it with its substitutes before. Red never. What somebody of
   the party answered "Tolerated it?" with "no", or whose "yes" was taken back by complaints, never comes, whatever its verdict. Deleted recipes,
   sides and desserts never come.
3. **Everyone's taste takes turns** (`WeekFillTaste`, [learned taste](learned-taste.md)):
   the people's turns go round the week, every third evening asks for a dish nobody had yet, and what
   somebody dislikes comes last. Taste never beats the category or the verdict: a favourite soup does
   not take the evening of a main dish.
4. **The rules between dishes:** main dishes first, nothing planned this or last week, no main
   ingredient shared with the day before or after, in season first (ADR 0039), cheaper first when
   a budget is set ([budget.md](budget.md) point 8), Green before "Mit Anpassung" before "Ungeprüft".
5. **Stable for a week, new every week.** The order comes from a hash of week and recipe id, no
   random numbers and no clock.
6. **Another dish** (`WeekSwap`, `POST /week/swap`): swiping a planned dish to the right, or "Anderes
   Gericht" in its "⋯" sheet, puts the next fitting dish of the same order in its place, for the
   meal's own party. Among dishes of the same category and verdict those to that evening's taste come
   first, then the ones nothing is known about, whatever dish the meal holds: the first exchange begins
   at the top of the dish's own category and verdict, and only with nothing learned behind the dish.
   Swapping on shows every dish once and then comes round; the dish the exchanges began with comes back with the next round.
   The meal remembers the round that runs. Under the dish the week
   says what was there before, with one tap to take it back, as long as the meal still has the dish the swap brought and could
   itself be exchanged. A dish exchanged this way stays on the meal (`PlannedMeal.SwappedAway`) and counts,
   once that day is over, as a very light sign against it in the learned taste; taken back, it counts for nothing.
7. **What cannot be exchanged:** breakfast, past days, sides and desserts, courses of an occasion, a
   dish other days or the freezer live on, one already cooked, and portions from the freezer. Moving, removing and
   planning by hand work as before.

8. **A dish for one day** (`DayPicks`): "+" on a day, or its dashed "Abendessen", offers three dishes of
   the same order (here also yellow ones, since people see the verdict and choose), planned with one tap for the dinner, then the lunch. "Anderes Rezept suchen" opens
   the whole list. What another day offers already comes later, so the days do not offer the same. Among equally good
   dishes the first two places go to the people in turn and the third is something new (`TasteChoice`, as in the vote). A small sign says
   why: a heart with the faces of who probably likes it, a sparkle for something new (`OfferedWhy`).
9. **"Einkaufen"** beside it puts the week from today on onto the shopping list and opens the list.

10. **The finished week before the shopping day** (`WeekFiller.Proposal`): on the day before the
   household's usual shopping day and on the day itself, the start page and the week show the same
   dishes "Woche füllen" would plan, as pictures under their weekday. "Übernehmen" plans them; until then
   nothing is planned and nothing is on the list, and planned dishes stay. The day is learned from
   ticked lines (`ShoppingDay`): the weekday with at least five ticked lines in three of the last six
   weeks. Shopping from Friday on is for the next week. Without a usual day nothing shows, and there is no message about it.

The heart is not used: it is one per household and says nothing about this party.

## Rejected alternatives
- **Two buttons** ("Woche füllen" and "Überrasch mich"): people had to know the difference before
  they could tap. One mix serves both, and a dish nobody wants goes with a swipe.
- **Favourites only:** the same ten dishes every month, and new recipes never get their stars.
- **Random picks on every tap:** breaks determinism and makes a bug look like a feature.
- **A swap button beside every dish:** seven more buttons on the page for something done now and then.
