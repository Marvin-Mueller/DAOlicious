# History: what the app added, and undoing it later

Whatever the app adds or takes out by itself or in one go lands in one list, `/history`: what,
when, by whom, with an undo on each row. It is there for corrections after the message has gone, so
nobody has to watch for one.

1. **What is noted.** A new recipe, a recipe or a week put on the shopping list, bought lines moved
   home, a scanned product put into the pantry, a scanned or pasted shopping list, a receipt (prices
   and what the app learned from it), what cooking took out of the pantry, a line the app put on the
   list by itself, a meal from a photo, an evening set up from one sentence (its occasion, invitation,
   planned dishes and their lines; the plan's stores are compared only for a write that asks for
   them, so a cooking never takes a planned dish along), a dish of such an evening exchanged
   because a guest's answer turned it Red (`MenuRefit`, written without a name: the guest's request
   made it). A line typed by hand is
   not: it is visible where it was typed, and has its own delete.
2. **Ways in.** The last thing as a small picture beside the shutter on the camera page
   (`<HistoryLast>`), like the last photo in a phone's camera: a recipe's picture or an icon, never
   the scanned photo. The row "History" in the settings. And its symbol, a clock running backwards,
   on "At home", where a wrong amount is noticed. Nothing else, so daily use stays calm.
3. **Row by row.** `household.Record(source, now, write, …)` compares the rows of the list, the
   pantry, the prices, the learned products and the receipt texts before and after a write and keeps
   the difference. A feature wraps its write and needs no undo of its own. A new store joins by
   adding an `IHistoryRows` to `HouseholdStores.HistoryRows`.
4. **Only its own part.** A row goes back only when it still is as the history left it. For amounts
   at home, which several entries add to, only the entry's own amount goes. What a person changed
   since stays. A food that stays at
   home does not come back on the list as well.
   Where nothing can be undone any more, the row says "Changed since" instead of offering it; what
   stayed is named after the undo.
5. **Undone is not gone.** An undone entry stays in the list and can be put back: exactly what the
   undo had taken, as it was right before. An open line does not come back when the same recipe or
   item came onto the list again meanwhile, so nothing is bought twice, and open lines of a
   recipe that is gone stay away (in the trash: until it is back). Bought lines do come back: they
   are food somebody has.
6. **Recipes** go to the trash (ADR 0013), so putting one back works for its seven days. Once the
   household planned, rated, annotated or rewrote the recipe, has it on the shopping list or made it
   stand for an ingredient, only its own page deletes it. Reading a recipe again that is already
   there is not noted.
7. **Private stays private.** The file never says what somebody ate, only which diary entry it was;
   the title is read from the diary. Only who may see that diary (ADR 0025) sees the row. A deleted
   person takes their rows along. A removed meal can be put back until the server restarts, because
   what someone deleted must not stay on the disk. "Download everything" leaves the file out: it
   would tell whose meals were added when.
8. **Joined writes.** `Record` can join writes with the same `group` into one entry, until that one is
   undone. The bought lines that go home by themselves use it: one entry per day
   ([pantry.md](pantry.md) point 3). So does a second tap at the end of the same cooking ("Now empty?").
9. **Undoing teaches.** Taking back a receipt also forgets which product and which text it had
   assigned, so the next receipt does not repeat the mistake, that it was a purchase the usual
   product is learned from ([learned-market.md](learned-market.md)), and what it noted as bought on its
   day ([restock.md](restock.md) point 7). Taking back a line the app put on the list by itself
   counts like removing it by hand: it waits a whole gap, and after two in a row the app stops.
   What it had learned is taken back quietly (`IHistoryRows.IsQuiet`): whatever became of it since, it
   neither blocks an undo nor is it named as kept.
10. **A cooking** knows more than its rows: `CookFinish.Undo` also takes back the answers and
    counts in what later dishes used ([after-cooking.md](after-cooking.md)). The history calls it, and
    the message on the recipe page strikes the history's row through. Putting a cooking back uses the
    food again and lets the same cooking count again, so a second "Done" takes nothing out twice. Of
    two dishes it is then the later one: the other may have used the same food meanwhile. The answers
    do not return, "How was it?" is open again, and so is what is left of the dish: where that went is no
    part of the entry, the today card has its own undo for it. It cannot be put back once the same recipe was
    finished anew within those six hours.
11. **Kept** in `history.json` for 30 days, at most 150 entries and 2,000 changed rows. The limits
    are a choice, not measured.

Opened from the camera page, the way back leads there (`?from=scan`).

**Pictures before words.** A row shows the recipe's photo or up to four drawn foods
(`<HistoryPicture>`), a symbol with a count for what happened, and the undo as a symbol. The
sentence behind each symbol is there for screen readers only. "Changed since" and what stayed are
words: no symbol says that by itself. The drawings are the ones the ingest
stamped (`ShoppingIcons`, as on the shopping list); a food no recipe has goes without.

`POST /history/undo` and `/history/redo` take `id` and optionally `back`; asked for JSON, the undo says whether it worked and what
stayed (`UndoAnswer`, for the scan's message). Only the page posts
there; the message after cooking posts to `/recipes/cooked/undo` and strikes the same entry
through. The undo of a single removal (`UndoBin`, seconds long, in memory) stays separate: it brings
back what a person removed, the history what the app added.
