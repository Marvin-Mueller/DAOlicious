# Diary in one sentence

## What it does
Under "How are you today?" (Today and `/diary`) a person types or dictates one sentence, such as
"Bauchweh nach dem Abendessen". A sheet opens with the complaints, strength, time, food and day
marks filled in. "Eintragen" stores them as ordinary diary entries; before that nothing is kept.
"Good", "With complaints" and the meal sheet stay as they are.

## How the sentence is understood
- **Fixed words, no model.** `DiarySentence` (Runtime, pure) compares the sentence with
  `data/diary-words.json` in German (with Swiss German), English and Spanish. Same sentence, same
  result, no network ([ADR 0001](../adr/0001-ingest-and-runtime.md)). It is health data, so it goes to nobody.
- **It is no judge** ([ADR 0025](../adr/0025-food-diary.md)): the sheet says what was felt and eaten and
  when, never that one caused the other.
- **A complaint never becomes a good day.** That entry makes the day's meals count as tolerated, so
  "Ohne Beschwerden" is only ticked for a clear sentence (`SentenceGoodDay`). It asks the other way
  round: **every** word must be one a good day may hold: the good word itself, a denied complaint, a whole
  day, what was eaten, or a small word of the list `plain`. Everything else leaves it open, known or
  not: "aber", "noch", "mehr" ("kein Bauchweh mehr" had some), "am Morgen", "um 8", "nach dem Abendessen",
  "seit zwei Stunden", two days, a painkiller, a question, an emoji that is not a happy one. "Seit gestern alles gut" is about today, and
  a time may stand beside what was eaten ("Pizza um 12 gegessen, alles gut"). One unknown word passes as
  the name of a dish, but only beside "gegessen". When it is left open, the sheet offers "Ohne
  Beschwerden" unticked with its time, so asking once too often costs one tap; "Eintragen" stays off until
  something is chosen. Never add a limiting word to `plain`.
- **Two negations** say that it was there: "nicht ohne Bauchweh" and "kein Tag ohne Kopfweh" are read as
  felt. Any other negation nothing needs ("nie kein Bauchweh") leaves it open, and so does "ohne Alkohol
  kein Kopfweh", which may be a rule, and "nie Wein und Bier ohne Kopfweh", with or without "und". Spanish repeats its negation ("no tengo ningún dolor", list `agreeing`).
- **A negation** ends at a comma ("kein Bauchweh, müde") unless a plain list goes on to an "oder" ("kein
  Bauchweh, Kopfweh oder Schwindel"). Any other word, a full stop, or a change from a name to a state ("kein
  Kopfweh, müde oder schlapp", list `states`) starts a new statement. "Noch" means "still" ("kein Bauchweh, noch
  müde"); it only denies behind "weder". Marks of a list are denied together ("weder Wein noch Bier"), but "kein
  Sport und Wein getrunken" had wine.
  "Kein starkes Bauchweh" denies the strength, not the complaint: it is a mild one. "Nicht wenig" and "kein
  leichtes Bauchweh" are felt, at medium strength; only "kein bisschen" denies it (list `least`). "Nicht weg" is
  still there, and "Bauchweh ist weg" is neither felt nor good. The sheet of a good day keeps the
  complaints and the note one tap away.
- **Times** go to what follows them in the sentence. "After dinner" is one hour after the logged
  dinner, else after the usual time. Nothing lies in the future, and in the morning "after dinner"
  means last night. With two times, each side keeps its own; the day of a clause about something else
  is left out ("gestern Bauchweh, heute alles gut"). The time of the meal shows as soon as there is a
  dish to tick or a food to type, because the hints count complaints *after* a meal.
- **Food** is the person's own words, found beside "gegessen", after "nach", or because they hold
  an ingredient of the collection. An exact recipe title logs the recipe with its foods.
  An ingredient is known in German and in the language of the app (from the stored translations).
  What the sentence says was not eaten is left out. A complaint about a meal that is in the diary
  already ("Bauchweh nach dem Käsebrot") takes that meal's time and logs no second one.
- **Dates:** "am 5.12.", "5. Dezember" and "am 5." mean the last such day; "um 5.12" is a clock time.
- **Planned is not eaten.** A dish from the week plan that fits the meal is asked about, unticked,
  and only if the diary does not have it yet. It is ticked only when the sentence names it or says
  the meal was eaten; named in part ("Pizza mit Tomatensauce" for spaghetti), the words stay as well.
- **Wine with the meal** marks the day of the meal, every other mark the day of the complaint.
- **"Something was wrong"** without a kind ticks "Other". Nothing understood: the sheet says so and
  shows both the complaints and the food field.

The sentence is posted to the page itself, so it stands in no address or log line, and is stored
only as the complaint's note, which the sheet shows.

## Speaking
The microphone of the phone's keyboard fills the field; the app itself records nothing. What the
keyboard transmits is up to the phone, and the help says so.

Rejected: a model reading the sentence, and storing at once ([rejected.md](../product/rejected.md)).

New words go into `diary-words.json` with a line in `DiarySentenceTests`.
