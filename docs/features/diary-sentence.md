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
- **Negation** counts: "kein Bauchweh, aber müde" is tiredness only.
- **Times** go to what follows them in the sentence. "After dinner" is one hour after the logged
  dinner, else after the usual time. Nothing lies in the future, and in the morning "after dinner"
  means last night. Guessed times stand in the sheet to be corrected.
- **Food** is the person's own words, found beside "gegessen", after "nach", or because they hold
  an ingredient of the collection. An exact recipe title logs the recipe with its foods.
- **Planned is not eaten.** A dish from the week plan that fits the meal is asked about, unticked,
  and only if the diary does not have it yet. It is ticked only when the sentence names it or says
  the meal was eaten.
- **"Something was wrong"** without a kind ticks "Other". Nothing understood: the sheet says so and
  shows both the complaints and the food field.

The sentence is posted to the page itself, so it stands in no address or log line, and is stored
only as the complaint's note, which the sheet shows.

## Speaking
The microphone of the phone's keyboard fills the field; the app itself records nothing. What the
keyboard transmits is up to the phone, and the help says so.

## Rejected
- **A model reads the sentence:** cost, a wait, and complaints would leave the household for
  something words can do.
- **Storing at once with an undo:** a misread complaint would count in the hints unnoticed.

New words go into `diary-words.json` with a line in `DiarySentenceTests`.
