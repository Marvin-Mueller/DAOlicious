# An evening from one sentence

## Problem
Having guests takes five separate steps today, each in its own place on `/week`: name the
occasion, make the guest link, wait for the answers, tap "Menu for everyone", put the week on the
shopping list, open the timeline, open the menu card. Every piece exists
([guests.md](../features/guests.md), [occasions.md](../features/occasions.md),
[menu-booklet.md](../features/menu-booklet.md)); nothing ties them together, and the menu is not
looked at again when a guest answers after it was planned.

The household says one sentence instead: "Samstag kommen vier Freunde zum Znacht". The app names
the meal, makes the link that asks the guests, plans a menu, and keeps menu, shopping list,
timeline and menu card right while the answers come in.

## Fit in the flow
- **No new concept.** The evening is the occasion of a meal slot, as decided for guests and
  occasions: one `Occasion`, one `GuestInvite`, ordinary `PlannedMeal`s. No event entity, no page
  of its own, no second list of dishes or people.
- **One way to read sentences**, shared with the search field (thread "one search field for
  everything"). That field is the entry on Today and on the recipe list: its `AskAnswer`
  component asks pure readers in a fixed order (`EveningSentence`, `TaskSentence`,
  `FoodQuestion`, else a recipe search) and draws the first that answers. Reading happens at
  every pause in typing, so it is cheap and changes nothing; the answer is a small card with one
  form. Until that field is on master the same card stands behind a field in the week's "more"
  sheet, so this feature ships alone; whoever merges second wires the one line.
- **Nothing to choose beforehand.** No mode, no wizard. What the sentence leaves open takes the
  usual value (dinner, 18:30) and is changed where it shows afterwards, on the occasion block.

## Design

### Reading (Runtime, pure)
`EveningSentence.Read(text, words, today, known)` returns an `EveningReading` or null. Fixed
words in `data/evening-words.json` (de with Swiss German, en, es), on `SentenceTokens`, like the
diary sentence: same sentence, same result, no model, no network.

- **It is an evening only on proof:** a guest word ("Gäste", "Besuch", "Freunde", "Eltern",
  "kommen … zum Essen", "einladen", "zu sechst") or an occasion word ("Geburtstag", "Weihnachten",
  "Brunch"). Anything else is null and falls through to the next reader, so a recipe search is
  never stolen. A question or a past day ("gestern hatten wir Gäste") is null too.
- **Day** comes from `SentenceDates`, a new small reader for days that lie ahead: "heute",
  "morgen", "übermorgen", a weekday (the next such day, today included), "nächsten Samstag",
  "am 14.", "14.2.", "14. Februar" (the next such date). It reuses the day, weekday, month and
  number lists of `diary-words.json` and leaves `SentenceTimes`, which only looks back, untouched.
  The search field uses the same reader for "Lasagne am Freitag". No day in the sentence: today
  while the meal is still ahead, else tomorrow (`DaySaid` is false then).
- **Meal and time:** a meal word or day part picks the slot, a clock time ("um 19 Uhr", "19:30",
  "halb acht") the serving time and, without a meal word, the slot. Defaults: dinner 18:30,
  lunch 12:30, breakfast and brunch 10:00.
- **Guests:** a number before a guest word ("vier Freunde", "6 Gäste"), a fixed group
  ("meine Eltern" = 2), "zu sechst" (the whole table; guests = six minus the household's own
  people). A name of a person the household already keeps as a visitor seats that person with
  the settings stored for them; they are not asked again. No number: unknown, nothing is assumed.
- **Name:** the occasion word as typed ("Geburtstag"), else the text's own word for the visit
  ("Gäste", the glossary word).
- The card says what was read in one line of values (day, time, guests) and has one button.

### Doing it (`POST /evening`)
One request, one history entry ("Evening planned", undo takes all of it back):
1. `OccasionStore.Set` names the slot with the serving time.
2. Known visitors join the party of the slot.
3. `GuestInviteStore.Open` makes the link when anyone is left to ask; it shows once as QR code
   and share button (`InviteCode`), because sending it is the one thing only the host can do.
4. `GuestMenu.Suggest` plans starter, main and dessert for the table known so far, only into
   courses that are still empty. The occasion remembers how many guests are expected
   (`Occasion.Expected`, an additive field, older files read unchanged); guests who have not
   answered yet count for the amounts (`Evening.Waiting`).
5. The menu's lines go onto the shopping list for the expected table, under the week's batch key
   (`week:<start>`), so "add the week" later replaces them and never doubles them.
6. Back to `/week` on that day: the occasion block holds everything else that already exists,
   timeline ("Ablauf") and menu card.

The history gains rows for the plan, the occasions and the invitations (`IHistoryRows`), so the
undo is the generic one.

### The menu stays right (stage 2)
Guests' verdicts come only from what they entered themselves on the form, rated by the same
`VerdictRule` as everyone. When a guest answers, changes the answer, withdraws or is removed, the
evening is looked at again (`EveningRefit`, with the pure `EveningMenu.Refit` over the evaluated
list). For that the occasion remembers which dishes the app chose itself (`Occasion.Chosen`,
planned-meal ids, an additive field):
- A dish the app chose that is now Red for the table is exchanged for the best dish of the same
  course (`GuestMenu.Suggest` with that dish taken out), and its lines of the week's batch with
  it, only where the menu was on the list. One history entry per exchange ("Menu adjusted"), so
  one undo brings the dish and its lines back. The planned meal keeps its id and its party.
- **Never behind the host's back once it costs something:** a dish the host planned is never
  exchanged, and neither is a chosen dish as soon as one of its lines is bought or the meal is
  today. The dish then shows its verdict for the table as every dish does, and the dish's own
  "exchange" in its menu is the one tap.
- A course without any other fitting dish stays as it is: nothing is taken away without something
  to put there, and nothing unfitting is planned.
- Portions follow the people who answered, but never drop below the expected number
  (`Evening.Waiting`).
- The guest strip shows the answers as a ring with "1/3" (`FillRing`), no sentence; it closes
  with the last expected answer.

### Stage 3
- One block for an evening: occasion and guest strip merge when both belong to the same slot.
- The Today card on the day and the day before lead with the evening.
- Wishes in the sentence ("etwas Vegetarisches", "ohne Fisch", "schnell") narrow the menu through
  the search field's `RecipeWish`, not a second reader.
- Native app.

## Stages
| Stage | What | State |
|---|---|---|
| 1 | `SentenceDates`, `EveningSentence`, word file, `EveningCard`, `POST /evening`, history rows, own entry on the week | built |
| 2 | Menu refits on every answer, exchange rules, ring of answers, portions | built |
| 3 | One block, Today card, wishes through `RecipeWish`, native app | open |

## Tests
- `EveningSentenceTests`: per language a table of sentences with day, slot, time, guests, name;
  the neighbours that must stay null (recipe searches, questions, past days); the systematic
  probe of the diary sentence (every guest and occasion word in recipe-search shapes).
- Days ahead are covered in the same table (weekdays, "nächsten", dates, month names); a table of
  their own for month ends and 29 February comes with the search field, the second caller.
- Web tests for `POST /evening` (everything planned, undo restores every store, second post of
  the same sentence changes nothing twice), isolation between households.
- One Playwright spec (`evening.fresh.spec.ts`): sentence on the week, card, block appears, link
  sheet opens, undo.

## Risks
- **A misread date plans the wrong day.** The card shows the date before anything happens, and
  the undo takes everything back.
- **"Nächsten Samstag"** means this or the following Saturday depending on the speaker. Read as
  the coming one; the card shows the date.
- **History rows for the plan** make every plan write comparable; only writes wrapped in
  `Record` are noted, so ordinary planning stays out of the history.

## Out of scope
- A model reading the sentence (rejected for the diary sentence for the same reasons).
- Guests seeing the menu or voting on it (rejected `share-recipe-link`; voting is wish 31).
- Oven and hob planning in the timeline (rejected in occasions.md).
- Drinks, table plan, invitations by mail.
