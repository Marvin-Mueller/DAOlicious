# After cooking: one tap, and the pantry follows by itself

The cooking mode's last screen is the one place that ends a cooking. It asks as little as possible:
whatever the app can work out it does by itself, names it afterwards and takes it back with one tap.

## How it works
Above the question the dish stands on its plate (`CookDishServed`): the photo the recipe page shows, one's own first.
The plate lands when the last screen opens, then the dish; with reduced motion both fade in. A recipe without a photo
shows none, never another dish. A last step with a photo of its own already shows the dish, so the plate stays away.
With either, a step that serves drops its drawing of an empty plate.

1. **"Alles gut" answers for everybody named.** Below "Wie war's?" stands for whom it counts (today's
   people who have not answered yet). One tap stores for each of them 4 stars ("gladly again") and
   "tolerated", and that the substitutes worked. It only fills gaps: an earlier answer stays.
2. **"Nicht ganz" unfolds what was not good**: per person "did not taste good" (2 stars) and "not
   tolerated", per substitute "did not work". What is not ticked was good. Two exceptions, because
   nobody said it: whoever did not tolerate the dish gets no stars, and when it did not taste good
   the substitutes stay unanswered. A tick always wins over
   "Alles gut", and only substitutes that were really cooked are judged. "Not tolerated" leads on to the question which ingredient it was.
3. **"Fertig" sends the same form.** With ticks it stores them, without it says nothing about the dish.
4. **"Alles gut" is not yet "tolerated".** Complaints often come hours later. The answer keeps its
   moment (`TriedEntry.At`) and shows as "Alles gut" instead of "Vertragen". Complaints in the diary
   within the usual window (`DiaryPatterns.Window`) take it back (`RecipeExtrasStore.WithdrawEarly`): the question is open again, a note stays,
   and the hints count it only like a logged meal: when the day was recorded or complaints followed.
   An answer given on the recipe page is final, as before; a note alone changes nothing about it. Cooked
   again, an "Alles gut" from last time is asked anew.
5. **What was cooked leaves the pantry by itself.** Amounts are worked out from the lines as cooked
   (`PantryCooked.Lines`: party, substitutes, portions taken out). Only rows the app cannot know (no
   amount, or used in another measure) are offered as chips under "Jetzt leer?"; not
   ticked, they stay and count as open from now on.
6. **Everything is named and can be undone.** The recipe page shows for whom it was stored, what left
   the pantry, which packs are open now and what went back on the shopping list, with "Rückgängig". Later the
   household's [history](history.md) offers the same undo for 30 days, for a cooking that changed the pantry. Undo adds the amounts to what is there now, so
   something bought since stays (also when a later dish has used up the rest), takes the restock lines off again and removes the answers, unless
   somebody changed them since. A pack the dish had opened counts as opened by the earliest cooked of the
   other dishes that used it, on that dish's day, and as closed once none is left. A cooking that is put back opens a pack again, on its own day, when the undo
   of another dish had closed it; undone once more, it hands the day back to the dish that still counts. Put back
   after a dish of a later day, it moves the day back to its own, so the pack does not look fresher than it is: with
   any number of dishes the pack is open since the earliest one that counts.
7. **Once per cooking.** `cooked.json` (`CookedStore`) keeps a finished dish for its undo; for six hours a second
   tap or a second phone takes nothing out twice, but can still add the answer and what is "Jetzt leer". A tap that waited
   offline counts for the moment and the people it was tapped for, also when it arrives much later.
8. **Every way forward counts.** A photo of the dish, keeping it as our version or asking for the next
   version of a missed dish takes the pantry's amounts out too (`js/cook-finish.js`). The close button
   does not. Without a connection the tap waits in the outbox. While two people cook together, the
   screen asks nothing; once they are done, it asks as for one, on
   both phones for the party that was cooked for (`?ended=` in the address; a later cooking of the same
   dish asks for whoever is picked then).

## Rejected
- **A sheet "What is used up?"** with a save button: it asked for something the app already knew.
- **Asking everybody for stars and tolerance one by one:** up to five taps after every dish.
- **Taking out from the plan** when the day passes: plans change, only finishing the cooking counts.
